using CarParty.Audio;
using CarParty.Core;
using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>
    /// The opera house's moving parts on every machine, read only from the replicated cells: the follow spots and the
    /// chandelier. The host marks a trapdoor cell or the chandelier's patch by a label on a warning cell
    /// (<see cref="SpleefMode.OperaTrapLabel"/>, <see cref="SpleefMode.OperaFallLabel"/>,
    /// <see cref="SpleefMode.OperaFallCentreLabel"/>); the cell's own deadline is when it goes. Nothing here has a collider.
    /// <list type="bullet">
    /// <item>Idle, one spot wanders over the stage. When cells are marked, the spots swing onto them and redden until they drop.</item>
    /// <item>The chandelier sways over the stage. When a patch is marked it is hauled over the patch, its shadow gathering
    /// on the floor, then its chain is cut: it hits as the cells go, carries on through the hole and lies wrecked in the stalls.
    /// The next round's fresh cells bring it back.</item>
    /// </list>
    /// </summary>
    public sealed class SpleefOperaRig : MonoBehaviour
    {
        const int Beams = 3;
        const float Gravity = 30f;
        const float AimRate = 7f;
        const float BeamAlpha = 0.13f, PoolAlpha = 0.42f;
        const float PoolLift = 0.045f, ShadowLift = 0.075f, DecalHeight = 0.02f;
        const float ChainWidth = 0.32f;
        const float ChandelierHalfHeight = 3f;
        const float WreckRest = 3f;
        const float ChandelierBrightness = 1.2f, SpotBrightness = 2.2f, IdleSpotBrightness = 1.3f;
        const int ShardCount = 22;
        const float ShardLife = 1.5f;
        static readonly Color SpotWhite = new(1f, 0.95f, 0.82f);
        static readonly Color SpotHot = new(1f, 0.28f, 0.1f);
        static readonly Color CandleLight = new(1f, 0.78f, 0.48f);

        sealed class Beam
        {
            public Transform lamp, cone, pool;
            public Light light;
            public Material coneLook, poolLook;
            public Vector3 aim;
            public bool on;
        }

        enum Fall { Hanging, Coming, Wrecked }

        SpleefMode mode;
        Vector3 floor;
        float cell, ceiling, hang, pit, stageHalf, stageFront;
        Vector3 home;
        readonly Beam[] beams = new Beam[Beams];
        Mesh coneMesh;
        Transform body, chain, shadow;
        Light candle;
        Material shadowLook;
        Fall fall;
        int fallCell = -1;
        double fallAt, fallFrom;
        float wreckedAt;
        Vector3 fallTarget;
        readonly int[] marked = new int[Beams];
        int markedLast;

        readonly Transform[] shards = new Transform[ShardCount];
        readonly Vector3[] shardVelocity = new Vector3[ShardCount];
        readonly Vector3[] shardSpin = new Vector3[ShardCount];
        readonly System.Collections.Generic.List<Material> materials = new();
        float burstAge = float.PositiveInfinity;

        /// <summary>Seconds until the chandelier hits, while it is coming; 0 otherwise. For the screen's warning.</summary>
        public float ChandelierLeft { get; private set; }

        /// <param name="owner">The mode whose floor this is.</param>
        /// <param name="floorCentre">The floor's middle, its top.</param>
        /// <param name="cellSize">One cell's width.</param>
        /// <param name="ceilingY">The ceiling, from the floor.</param>
        /// <param name="hangY">The chandelier's middle while it hangs, from the floor.</param>
        /// <param name="pitY">The stalls' floor, from the floor (negative).</param>
        /// <param name="halfWidth">The floor's half width.</param>
        /// <param name="frontZ">The stage's front edge (local z from the floor's middle).</param>
        /// <param name="homeOffset">Where the chandelier hangs (local x, z from the floor's middle; y ignored).</param>
        /// <param name="lamps">The follow spots, world positions.</param>
        public void Build(SpleefMode owner, Vector3 floorCentre, float cellSize, float ceilingY, float hangY, float pitY, float halfWidth,
            float frontZ, Vector3 homeOffset, Vector3[] lamps)
        {
            mode = owner;
            floor = floorCentre;
            cell = cellSize;
            ceiling = ceilingY;
            hang = hangY;
            pit = pitY;
            stageHalf = halfWidth;
            stageFront = frontZ;
            home = floor + new Vector3(homeOffset.x, hang, homeOffset.z);

            BuildChandelier();
            coneMesh = ConeMesh(14);
            coneMesh.hideFlags = HideFlags.DontSave;
            for (int i = 0; i < Beams; i++) beams[i] = BuildBeam(i, lamps[i % lamps.Length]);
            beams[0].aim = IdleAim(0f);
            BuildShards();
        }

        // ================= Parts =================

        void BuildChandelier()
        {
            body = new GameObject("Chandelier").transform;
            body.SetParent(transform, false);
            body.position = home;
            var model = ArenaKit.Box(body, "Fitting", home, new Vector3(8f, 6f, 8f), new Color(0.88f, 0.69f, 0.19f), collider: false,
                art: "SpleefOperaChandelier");
            Quiet(model);
            candle = new GameObject("Candles").AddComponent<Light>();
            candle.transform.SetParent(body, false);
            candle.transform.localPosition = Vector3.down * 1f;
            candle.type = LightType.Point;
            candle.color = CandleLight;
            candle.range = 90f;
            candle.intensity = ChandelierBrightness * hang * hang;
            candle.shadows = LightShadows.None;
            FxEmitters.Sparkle(body, 3.6f, CandleLight);

            var chainBox = ArenaKit.Box(transform, "Chain", home + Vector3.up * 8f, new Vector3(ChainWidth, 1f, ChainWidth), new Color(0.45f, 0.35f, 0.12f),
                collider: false);
            Quiet(chainBox);
            chain = chainBox.transform;

            var disc = ArenaKit.Cylinder(transform, "ChandelierShadow", floor + Vector3.up * ShadowLift, cell, DecalHeight, Color.black);
            shadowLook = Own(ArenaKit.Fade(new Color(0f, 0f, 0f, 0f)));
            var look = disc.GetComponent<Renderer>();
            look.sharedMaterial = shadowLook;
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;
            shadow = disc.transform;
            shadow.gameObject.SetActive(false);
        }

        Beam BuildBeam(int index, Vector3 at)
        {
            var b = new Beam();
            var lamp = ArenaKit.Box(transform, $"Spot_{index}", at, new Vector3(2f, 2.04f, 4f), new Color(0.15f, 0.15f, 0.18f), collider: false,
                art: "SpleefOperaLamp");
            Quiet(lamp);
            b.lamp = lamp.transform;

            var cone = new GameObject($"SpotBeam_{index}");
            cone.transform.SetParent(transform, false);
            cone.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            b.coneLook = Own(ArenaKit.Glow(new Color(SpotWhite.r, SpotWhite.g, SpotWhite.b, BeamAlpha), 1.4f));
            var coneRenderer = cone.AddComponent<MeshRenderer>();
            coneRenderer.sharedMaterial = b.coneLook;
            coneRenderer.shadowCastingMode = ShadowCastingMode.Off;
            coneRenderer.receiveShadows = false;
            b.cone = cone.transform;

            var pool = ArenaKit.Cylinder(transform, $"SpotPool_{index}", floor + Vector3.up * PoolLift, cell, DecalHeight, SpotWhite);
            b.poolLook = Own(ArenaKit.Glow(new Color(SpotWhite.r, SpotWhite.g, SpotWhite.b, PoolAlpha), 1.5f));
            var poolRenderer = pool.GetComponent<Renderer>();
            poolRenderer.sharedMaterial = b.poolLook;
            poolRenderer.shadowCastingMode = ShadowCastingMode.Off;
            poolRenderer.receiveShadows = false;
            b.pool = pool.transform;

            b.light = new GameObject($"SpotLight_{index}").AddComponent<Light>();
            b.light.transform.SetParent(transform, false);
            b.light.type = LightType.Spot;
            b.light.color = SpotWhite;
            b.light.shadows = LightShadows.None;
            Show(b, false);
            return b;
        }

        void BuildShards()
        {
            var gold = Own(ArenaKit.Glow(new Color(1f, 0.8f, 0.3f, 1f), 1.6f));
            var glass = Own(ArenaKit.Glow(new Color(0.75f, 0.95f, 1f, 0.9f), 1.5f));
            for (int i = 0; i < ShardCount; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "ChandelierShard";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = i % 3 == 0 ? gold : glass;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                shards[i] = go.transform;
            }
        }

        Material Own(Material m)
        {
            materials.Add(m);
            return m;
        }

        static void Quiet(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c) c.enabled = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // A cone, its point at the origin, opening along +z to radius 1 at z = 1; seen from inside and out, no end.
        static Mesh ConeMesh(int sides)
        {
            var verts = new Vector3[sides + 1];
            var tris = new int[sides * 6];
            verts[0] = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                verts[i + 1] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 1f);
                int p = i + 1, q = (i + 1) % sides + 1;
                tris[i * 6] = 0;
                tris[i * 6 + 1] = p;
                tris[i * 6 + 2] = q;
                tris[i * 6 + 3] = 0;
                tris[i * 6 + 4] = q;
                tris[i * 6 + 5] = p;
            }
            var mesh = new Mesh { name = "Spot cone", vertices = verts, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ================= Every frame =================

        void Update()
        {
            if (!mode) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            int count = mode.ArenaSide * mode.ArenaSide;
            bool live = net && gm && gm.IsSpawned && gm.Mode == mode && net.CellCount == count
                && (gm.State == GameState.Countdown || gm.State == GameState.Playing || gm.State == GameState.RoundEnd || gm.State == GameState.MatchEnd);
            double now = live ? net.ServerNow : Time.timeAsDouble;

            int found = 0, centre = -1;
            if (live)
                for (int i = 0; i < count; i++)
                {
                    byte c = net.Cell(i);
                    if (PartyModeNet.StateOf(c) != PartyModeNet.Warning || net.CellDeadline(i) <= now) continue;
                    int label = PartyModeNet.LabelOf(c);
                    if (label == SpleefMode.OperaTrapLabel && found < Beams) marked[found++] = i;
                    else if (label == SpleefMode.OperaFallCentreLabel) centre = i;
                }

            DrawBeams(live ? net : null, found, now);
            DrawChandelier(live ? net : null, centre, now);
            DrawShards();
        }

        // ---------------- The spots ----------------

        Vector3 IdleAim(float t) => floor + new Vector3(Mathf.Sin(t * 0.21f) * stageHalf * 0.75f, 0f,
            stageFront + (stageHalf - stageFront) * (0.5f + 0.4f * Mathf.Sin(t * 0.34f + 1f)));

        void DrawBeams(PartyModeNet net, int found, double now)
        {
            if (found > 0 && markedLast == 0)
                SoundBank.PlayBig(SoundBank.Clank, CellTop(marked[0]), 0.8f, 40f, 300f);
            markedLast = found;
            float dt = Time.deltaTime;
            for (int i = 0; i < Beams; i++)
            {
                var b = beams[i];
                Vector3 target;
                float progress = 0f;
                float brightness = SpotBrightness;
                float radius = cell * 0.5f;
                if (i < found)
                {
                    target = CellTop(marked[i]);
                    progress = 1f - Mathf.Clamp01((float)(net.CellDeadline(marked[i]) - now) / SpleefMode.OperaTrapWarning);
                    if (!b.on) b.aim = beams[0].aim; // the others split off the wandering beam
                }
                else if (i == 0 && found == 0)
                {
                    target = IdleAim(Time.time);
                    brightness = IdleSpotBrightness;
                    radius = cell * 0.62f;
                }
                else
                {
                    if (b.on) Show(b, false);
                    b.on = false;
                    continue;
                }
                if (!b.on) Show(b, true);
                b.on = true;
                b.aim = Vector3.Lerp(b.aim, target, 1f - Mathf.Exp(-AimRate * dt));

                Vector3 from = b.lamp.position;
                Vector3 line = b.aim - from;
                float length = line.magnitude;
                var turn = Quaternion.LookRotation(line / Mathf.Max(0.01f, length), Vector3.up);
                b.lamp.rotation = turn;
                b.cone.SetPositionAndRotation(from + turn * Vector3.forward * 2f, turn);
                b.cone.localScale = new Vector3(radius, radius, Mathf.Max(0.1f, length - 2f));
                b.pool.position = b.aim + Vector3.up * PoolLift;
                b.pool.localScale = new Vector3(radius * 2f, DecalHeight * 0.5f, radius * 2f);

                Color colour = Color.Lerp(SpotWhite, SpotHot, progress * progress);
                float flicker = progress > 0f ? 1f + 0.2f * Mathf.Sin(Time.time * (10f + 22f * progress) + i * 2f) : 1f;
                ArenaKit.SetGlow(b.coneLook, new Color(colour.r, colour.g, colour.b, BeamAlpha), 1.4f);
                ArenaKit.SetGlow(b.poolLook, new Color(colour.r, colour.g, colour.b, PoolAlpha), 1.5f * flicker);
                b.light.transform.SetPositionAndRotation(from, turn);
                b.light.color = colour;
                b.light.spotAngle = Mathf.Clamp(2f * Mathf.Atan2(radius * 1.15f, length) * Mathf.Rad2Deg, 2f, 90f);
                b.light.range = length + 25f;
                b.light.intensity = brightness * length * length * flicker;
            }
        }

        static void Show(Beam b, bool on)
        {
            b.cone.gameObject.SetActive(on);
            b.pool.gameObject.SetActive(on);
            b.light.enabled = on;
        }

        Vector3 CellTop(int index) => mode.CellCenter(index);

        // ---------------- The chandelier ----------------

        void DrawChandelier(PartyModeNet net, int centre, double now)
        {
            ChandelierLeft = 0f;
            if (!net && fall != Fall.Hanging) Restore(); // the map is showing outside a round: no clock to fall by
            switch (fall)
            {
                case Fall.Hanging:
                    DrawHanging();
                    if (centre >= 0 && net) Begin(net, centre, now);
                    break;
                case Fall.Coming:
                    DrawComing(now);
                    break;
                case Fall.Wrecked:
                    DrawWreck();
                    // A new round has fresh cells: the cell it took stands again.
                    if (net && fallCell >= 0 && PartyModeNet.StateOf(net.Cell(fallCell)) == PartyModeNet.Solid) Restore();
                    break;
            }
        }

        void DrawHanging()
        {
            float t = Time.time;
            Vector3 at = home + new Vector3(Mathf.Sin(t * 0.55f) * 0.3f, 0f, Mathf.Cos(t * 0.41f) * 0.3f);
            body.SetPositionAndRotation(at, Quaternion.Euler(Mathf.Cos(t * 0.41f) * 1.1f, t * 5f, -Mathf.Sin(t * 0.55f) * 1.1f));
            SetChain(at + Vector3.up * ChandelierHalfHeight, floor.y + ceiling);
            candle.enabled = true;
        }

        void Begin(PartyModeNet net, int centre, double now)
        {
            fall = Fall.Coming;
            fallCell = centre;
            fallFrom = now;
            fallAt = net.CellDeadline(centre);
            fallTarget = CellTop(centre);
            shadow.gameObject.SetActive(true);
            shadow.position = fallTarget + Vector3.up * ShadowLift;
            SoundBank.PlayBig(SoundBank.Alarm, body.position, 0.55f, 40f, 400f);
            SoundBank.PlayBig(SoundBank.Clank, body.position, 1f, 40f, 400f);
        }

        void DrawComing(double now)
        {
            float left = (float)(fallAt - now);
            ChandelierLeft = Mathf.Max(0f, left);
            float dropTime = Mathf.Sqrt(2f * Mathf.Max(0.1f, hang - ChandelierHalfHeight) / Gravity);
            float total = Mathf.Max(0.01f, (float)(fallAt - fallFrom));
            float haulTime = Mathf.Max(0.01f, total - dropTime);
            float elapsed = total - left;
            float haul = Mathf.Clamp01(elapsed / haulTime);
            float eased = haul * haul * (3f - 2f * haul);

            Vector3 over = new(fallTarget.x, home.y, fallTarget.z);
            Vector3 route = over - home;
            Vector3 at = home + route * eased;
            float yaw = Time.time * 5f;
            // Swings back as it is hauled, forward as it stops.
            float swing = Mathf.Sin(haul * Mathf.PI * 2f) * Mathf.Min(16f, route.magnitude * 0.5f);
            Vector3 axis = route.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, route.normalized) : Vector3.right;
            var tilt = Quaternion.AngleAxis(swing, axis);

            float sinceCut = elapsed - haulTime;
            if (sinceCut > 0f)
            {
                at.y -= 0.5f * Gravity * sinceCut * sinceCut;
                tilt = Quaternion.AngleAxis(sinceCut * 10f, axis);
                // The cut chain runs back up.
                SetChain(new Vector3(at.x, Mathf.Min(floor.y + ceiling - 0.5f, home.y + ChandelierHalfHeight + sinceCut * 30f), at.z), floor.y + ceiling);
            }
            else
            {
                SetChain(at + Vector3.up * ChandelierHalfHeight, floor.y + ceiling);
            }
            body.SetPositionAndRotation(at, tilt * Quaternion.Euler(0f, yaw, 0f));
            candle.intensity = ChandelierBrightness * hang * hang * (0.55f + 0.45f * Mathf.PerlinNoise(Time.time * 14f, 3f));

            float p = Mathf.Clamp01(elapsed / total);
            float across = Mathf.Lerp(cell * 1.2f, cell * 3f, p);
            shadow.localScale = new Vector3(across, DecalHeight * 0.5f, across);
            ArenaKit.SetColor(shadowLook, new Color(0f, 0f, 0f, Mathf.Lerp(0.2f, 0.85f, p)));

            if (left <= 0f) Crash();
        }

        void Crash()
        {
            fall = Fall.Wrecked;
            wreckedAt = Time.time;
            shadow.gameObject.SetActive(false);
            candle.enabled = false;
            SoundBank.PlayBig(SoundBank.BombBlast, fallTarget, 0.8f, 50f, 500f);
            SoundBank.PlayBig(SoundBank.Glass, fallTarget, 1f, 50f, 500f);
            burstAge = 0f;
            for (int i = 0; i < ShardCount; i++)
            {
                float a = i * 2.4f;
                float spread = Random.Range(5f, 20f);
                shards[i].gameObject.SetActive(true);
                shards[i].position = fallTarget + new Vector3(Mathf.Cos(a) * 2.5f, 0.8f, Mathf.Sin(a) * 2.5f);
                float s = Random.Range(0.25f, 0.8f);
                shards[i].localScale = new Vector3(s, s * 0.4f, s * 0.7f);
                shardVelocity[i] = new Vector3(Mathf.Cos(a) * spread, Random.Range(6f, 15f), Mathf.Sin(a) * spread);
                shardSpin[i] = new Vector3(Random.Range(-500f, 500f), Random.Range(-300f, 300f), Random.Range(-500f, 500f));
            }
        }

        void DrawWreck()
        {
            float since = Time.time - wreckedAt;
            float dropTime = Mathf.Sqrt(2f * Mathf.Max(0.1f, hang - ChandelierHalfHeight) / Gravity);
            float t = dropTime + since;
            float y = Mathf.Max(floor.y + pit + WreckRest, floor.y + hang - 0.5f * Gravity * t * t);
            body.SetPositionAndRotation(new Vector3(fallTarget.x, y, fallTarget.z), Quaternion.Euler(Mathf.Min(24f, since * 14f), 40f, Mathf.Min(12f, since * 8f)));
            SetChain(new Vector3(fallTarget.x, floor.y + ceiling - 6f, fallTarget.z), floor.y + ceiling);
        }

        void Restore()
        {
            fall = Fall.Hanging;
            fallCell = -1;
            shadow.gameObject.SetActive(false);
            candle.enabled = true;
            candle.intensity = ChandelierBrightness * hang * hang;
        }

        void SetChain(Vector3 bottom, float topY)
        {
            float length = Mathf.Max(0.1f, topY - bottom.y);
            chain.position = new Vector3(bottom.x, bottom.y + length * 0.5f, bottom.z);
            chain.localScale = new Vector3(ChainWidth, length, ChainWidth);
        }

        void DrawShards()
        {
            if (float.IsPositiveInfinity(burstAge)) return;
            float dt = Time.deltaTime;
            burstAge += dt;
            bool over = burstAge > ShardLife;
            for (int i = 0; i < ShardCount; i++)
            {
                if (over)
                {
                    shards[i].gameObject.SetActive(false);
                    continue;
                }
                shardVelocity[i] += Vector3.down * (Gravity * dt);
                shards[i].position += shardVelocity[i] * dt;
                shards[i].Rotate(shardSpin[i] * dt);
            }
            if (over) burstAge = float.PositiveInfinity;
        }

        void OnDestroy()
        {
            foreach (var m in materials) if (m) Destroy(m);
            materials.Clear();
            if (coneMesh) Destroy(coneMesh);
        }
    }
}
