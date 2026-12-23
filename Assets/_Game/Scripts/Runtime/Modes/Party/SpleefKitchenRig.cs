using CarParty.Audio;
using CarParty.Core;
using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>The moving parts of a heat-line map (oven or furnace glow, heat line, drips, steam), read from replicated cells: a warning cell's deadline is when it melts. No colliders</summary>
    public sealed class SpleefKitchenRig : MonoBehaviour
    {
        const float TileLift = 0.06f;
        // the glow runs out from the oven door at this speed, each square coming up over WaveRise seconds
        const float WaveSpeed = 240f, WaveRise = 0.3f;
        const float GlowRate = 1.6f;
        const float LightReach = 40f;
        const float EmbersPerCell = 2.5f, HazePerCell = 1.2f;
        const int DropsPerCell = 7, PuffsPerCell = 2;
        static readonly Color HeatOrange = new(1f, 0.55f, 0.1f), HeatRed = new(1f, 0.2f, 0.05f);
        static readonly Color Ember = new(1f, 0.65f, 0.25f);
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int HeatId = Shader.PropertyToID("_Heat");

        SpleefMode mode;
        float cell, warning;
        int label;
        Vector3 door;
        Renderer[] tiles;
        Material tileLook, doorLook;
        MaterialPropertyBlock block;
        Light doorLight;
        ParticleSystem embers, drops, steam, haze;
        bool[] hot;
        int shown;
        float glow, emberDebt, hazeDebt, nextSplat;
        Material[] heated;
        Color melt = new(0.36f, 0.19f, 0.09f);
        FxKind meltKind = FxKind.Blob;
        Color plume = new(1f, 1f, 1f, 0.35f);

        /// <summary>Seconds until the heat line melts while one is glowing, else 0</summary>
        public float HeatLeft { get; private set; }

        /// <summary>Before <see cref="Build"/>: what runs off a melted cell and the colour of the smoke (else chocolate and white steam)</summary>
        public void Melts(Color drops, FxKind kind, Color smoke)
        {
            melt = drops;
            meltKind = kind;
            plume = smoke;
        }

        public void Build(SpleefMode owner, float cellSize, int heatLabel, float heatWarning, Vector3 ovenWindow, Vector2 glass, Vector3 potTop)
        {
            mode = owner;
            cell = cellSize;
            label = heatLabel;
            warning = heatWarning;
            door = ovenWindow;
            block = new MaterialPropertyBlock();

            var pane = ArenaKit.Box(transform, "OvenGlow", door, new Vector3(glass.x, glass.y, 0.3f), HeatOrange, collider: false);
            doorLook = ArenaKit.Glow(new Color(HeatOrange.r, HeatOrange.g, HeatOrange.b, 0.07f), 1f);
            Quiet(pane.GetComponent<Renderer>(), doorLook);
            doorLight = new GameObject("OvenLight").AddComponent<Light>();
            doorLight.transform.SetParent(transform, false);
            doorLight.transform.position = door + Vector3.back * 18f;
            doorLight.type = LightType.Point;
            doorLight.color = HeatOrange;
            doorLight.range = LightReach + cell * owner.ArenaSide * 0.5f;
            doorLight.shadows = LightShadows.None;

            tileLook = ArenaKit.Glow(new Color(HeatOrange.r, HeatOrange.g, HeatOrange.b, 0f), 1f);
            tiles = new Renderer[owner.ArenaSide];
            for (int i = 0; i < tiles.Length; i++)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(quad.GetComponent<Collider>());
                quad.name = "HeatGlow";
                quad.transform.SetParent(transform, false);
                quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                quad.transform.localScale = new Vector3(cell * 0.98f, cell * 0.98f, 1f);
                tiles[i] = quad.GetComponent<Renderer>();
                Quiet(tiles[i], tileLook);
                quad.SetActive(false);
            }

            embers = Particles("HeatEmbers", FxKind.Spark, 300);
            if (embers) Fade(embers, (0f, 1f), (0.6f, 1f), (1f, 0f));
            drops = Particles("MeltDrops", meltKind, 400);
            if (drops)
            {
                var main = drops.main;
                main.gravityModifier = 1.6f;
            }
            steam = Particles("MeltSteam", FxKind.Smoke, 200);
            if (steam)
            {
                Swell(steam, 0.5f, 1.8f);
                Fade(steam, (0f, 0f), (0.15f, 1f), (0.6f, 0.5f), (1f, 0f));
            }
            haze = Shimmer();
            PotSteam(potTop);
        }

        static void Quiet(Renderer look, Material material)
        {
            look.sharedMaterial = material;
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;
        }

        // emitted by hand, in world space; null without the effects library
        ParticleSystem Particles(string name, FxKind kind, int max)
        {
            var system = Bare(name, max);
            if (FxLibrary.Dress(system, kind))
            {
                system.Play();
                return system;
            }
            Destroy(system.gameObject);
            return null;
        }

        ParticleSystem Bare(string name, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            return system;
        }

        // bent air over the hot squares; nothing with the effect off
        ParticleSystem Shimmer()
        {
            var system = Bare("HeatHaze", 80);
            if (!FxHeat.Dress(system, flatRing: false))
            {
                Destroy(system.gameObject);
                return null;
            }
            system.Play();
            return system;
        }

        void PotSteam(Vector3 at)
        {
            var system = Particles("PotSteam", FxKind.Smoke, 60);
            if (!system) return;
            system.transform.position = at;
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(14f, 20f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = plume;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 14f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 2.5f;
            Swell(system, 0.5f, 2f);
            Fade(system, (0f, 0f), (0.15f, 1f), (0.6f, 0.5f), (1f, 0f));
        }

        static void Swell(ParticleSystem system, float from, float to)
        {
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, to));
        }

        static void Fade(ParticleSystem system, params (float t, float a)[] alpha)
        {
            var keys = new GradientAlphaKey[alpha.Length];
            for (int i = 0; i < alpha.Length; i++) keys[i] = new GradientAlphaKey(alpha[i].a, alpha[i].t);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, keys);
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = g;
        }

        /// <summary>The map's looks that follow the oven's heat (their _Heat, 0..1)</summary>
        public void Heats(params Material[] looks) => heated = looks;

        void Update()
        {
            if (!mode) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            int count = mode.ArenaSide * mode.ArenaSide;
            bool live = net && gm && gm.IsSpawned && gm.Mode == mode && net.CellCount == count
                && (gm.State == GameState.Countdown || gm.State == GameState.Playing || gm.State == GameState.RoundEnd || gm.State == GameState.MatchEnd);
            if (hot == null || hot.Length != count) hot = new bool[count];

            int found = 0;
            float left = 0f;
            if (live)
            {
                double now = net.ServerNow;
                for (int i = 0; i < count; i++)
                {
                    byte c = net.Cell(i);
                    int state = PartyModeNet.StateOf(c);
                    bool heated = state == PartyModeNet.Warning && PartyModeNet.LabelOf(c) == label;
                    if (heated)
                    {
                        float cellLeft = (float)(net.CellDeadline(i) - now);
                        left = Mathf.Max(left, cellLeft);
                        if (cellLeft > 0f && found < tiles.Length) DrawTile(found++, i, cellLeft);
                    }
                    else if (hot[i] && state == PartyModeNet.Gone) Melt(i);
                    hot[i] = heated;
                }
            }
            else System.Array.Clear(hot, 0, hot.Length);

            for (int k = found; k < shown; k++) tiles[k].gameObject.SetActive(false);
            if (found > 0 && shown == 0)
            {
                SoundBank.PlayBig(SoundBank.Ding, door, 0.9f, 60f, 600f);
                SoundBank.PlayBig(SoundBank.Launch, door, 0.55f, 60f, 600f);
            }
            shown = found;
            HeatLeft = Mathf.Max(0f, left);

            Rise(found);
            DrawOven(found > 0);
        }

        void DrawTile(int k, int index, float left)
        {
            Vector3 at = mode.CellCenter(index);
            float since = warning - left;
            float reach = new Vector2(at.x - door.x, at.z - door.z).magnitude;
            float lit = Mathf.Clamp01((since - reach / WaveSpeed) / WaveRise);
            float progress = 1f - Mathf.Clamp01(left / warning);
            // the floor's own warning sinks the square over its last two seconds: the glow rides down with it
            float sunk = 1f - Mathf.Clamp01(left / 2f);
            var tile = tiles[k];
            if (!tile.gameObject.activeSelf) tile.gameObject.SetActive(true);
            tile.transform.position = at + Vector3.up * (TileLift - 0.25f * sunk * sunk);

            float flicker = 0.82f + 0.18f * Mathf.Sin(Time.time * 17f + index * 1.7f);
            float bright = Mathf.Lerp(1.4f, 3.2f, progress);
            Color c = Color.Lerp(HeatOrange, HeatRed, progress);
            c = new Color(c.r * bright, c.g * bright, c.b * bright, lit * Mathf.Lerp(0.3f, 0.75f, progress) * flicker);
            block.Clear();
            block.SetColor(BaseColorId, c);
            block.SetColor(ColorId, c);
            tile.SetPropertyBlock(block);
        }

        // embers and bent air off the glowing squares
        void Rise(int found)
        {
            if (found == 0)
            {
                emberDebt = hazeDebt = 0f;
                return;
            }
            emberDebt += found * EmbersPerCell * Time.deltaTime;
            hazeDebt += found * HazePerCell * Time.deltaTime;
            for (; emberDebt >= 1f; emberDebt--)
            {
                if (!embers) continue;
                var p = new ParticleSystem.EmitParams
                {
                    position = Over(tiles[Random.Range(0, found)].transform.position, 0.2f),
                    velocity = new Vector3(Random.Range(-1f, 1f), Random.Range(3f, 7f), Random.Range(-1f, 1f)),
                    startSize = Random.Range(0.3f, 0.6f),
                    startLifetime = Random.Range(0.6f, 1.1f),
                    startColor = Ember,
                };
                embers.Emit(p, 1);
            }
            for (; hazeDebt >= 1f; hazeDebt--)
            {
                if (!haze) continue;
                var p = new ParticleSystem.EmitParams
                {
                    position = Over(tiles[Random.Range(0, found)].transform.position, 2.5f),
                    velocity = Vector3.up * 2f,
                    startSize = cell * 1.1f,
                    startLifetime = 0.9f,
                    startColor = Color.white,
                };
                haze.Emit(p, 1);
            }
        }

        Vector3 Over(Vector3 tile, float height) =>
            tile + new Vector3(Random.Range(-0.45f, 0.45f) * cell, height, Random.Range(-0.45f, 0.45f) * cell);

        // a square gone soft: chocolate drips down through the hole, steam comes up
        void Melt(int index)
        {
            Vector3 at = mode.CellCenter(index);
            if (drops)
                for (int n = 0; n < DropsPerCell; n++)
                {
                    var p = new ParticleSystem.EmitParams
                    {
                        position = Over(at, -0.4f),
                        velocity = new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(-1f, 1f), Random.Range(-1.5f, 1.5f)),
                        startSize = Random.Range(0.5f, 1.2f),
                        startLifetime = Random.Range(1.4f, 2f),
                        startColor = melt,
                    };
                    drops.Emit(p, 1);
                }
            if (steam)
                for (int n = 0; n < PuffsPerCell; n++)
                {
                    var p = new ParticleSystem.EmitParams
                    {
                        position = Over(at, 0.5f),
                        velocity = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(3f, 5f), Random.Range(-0.6f, 0.6f)),
                        startSize = Random.Range(3f, 5f),
                        startLifetime = Random.Range(1.2f, 1.8f),
                        startColor = new Color(1f, 0.96f, 0.9f, 0.45f),
                    };
                    steam.Emit(p, 1);
                }
            if (Time.time < nextSplat) return;
            nextSplat = Time.time + 0.6f;
            SoundBank.PlayBig(SoundBank.Splat, at, 0.8f, 40f, 400f);
        }

        void DrawOven(bool heating)
        {
            glow = Mathf.MoveTowards(glow, heating ? 1f : 0f, GlowRate * Time.deltaTime);
            float t = Time.time;
            float flicker = 1f + 0.08f * Mathf.Sin(t * 2.3f) + glow * 0.15f * Mathf.Sin(t * 21f);
            Color c = Color.Lerp(HeatOrange, HeatRed, glow * 0.6f);
            c.a = Mathf.Lerp(0.07f, 0.45f, glow);
            ArenaKit.SetGlow(doorLook, c, Mathf.Lerp(1f, 3f, glow) * flicker);
            doorLight.color = c;
            doorLight.intensity = Mathf.Lerp(0.35f, 1.8f, glow) * flicker * LightReach * LightReach;
            SetHeat(glow);
        }

        void SetHeat(float heat)
        {
            if (heated == null) return;
            foreach (var look in heated)
                if (look) look.SetFloat(HeatId, heat);
        }

        void OnDestroy()
        {
            // the looks are kept for the next round
            SetHeat(0f);
            if (tileLook) Destroy(tileLook);
            if (doorLook) Destroy(doorLook);
        }
    }
}
