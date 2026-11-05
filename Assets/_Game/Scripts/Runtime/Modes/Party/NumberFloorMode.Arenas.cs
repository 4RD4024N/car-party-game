using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The number floor's three settings, the floor itself the same ten by ten cells in each: the sky (plain tiles over
    /// a dark abyss), the disco (dance-floor tiles on a dark stage, a mirror ball turning overhead, speaker stacks at the
    /// corners, coloured spotlights sweeping) and the forest lake (wooden rafts afloat on a pond: reeds, lily pads and
    /// frogs round the shore, pines beyond, a sunny afternoon).
    /// </summary>
    public partial class NumberFloorMode
    {
        const int Arenas = 3;
        const int SkyArena = 0, DiscoArena = 1, LakeArena = 2;
        static readonly string[] ArenaNames = { "Gök Karesi", "Disko", "Orman Gölü" };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this setting (0 sky, 1 disco, 2 lake), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        readonly List<Material> sceneryMaterials = new();
        Transform discoBall;
        readonly List<Transform> spotlights = new();

        /// <summary>Host, before a round: another setting than last time.</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        protected override void BuildMap() => BuildFloor();

        string CellArt => Arena switch { DiscoArena => "NumberDiscoCell", LakeArena => "NumberRaftCell", _ => "NumberCell" };

        void BuildScenery()
        {
            switch (Arena)
            {
                case DiscoArena: Disco(); break;
                case LakeArena: Lake(); break;
                default:
                    ArenaKit.Box(root, "Abyss", center - Vector3.up * 50f, new Vector3(Half * 4f, 1f, Half * 4f), new Color(0.1f, 0.06f, 0.16f), collider: false);
                    break;
            }
        }

        void DisposeScenery()
        {
            foreach (var m in sceneryMaterials) if (m) Destroy(m);
            sceneryMaterials.Clear();
            spotlights.Clear();
            discoBall = null;
        }

        GameObject Prop(string name, Vector3 at, Vector3 size, Color colour, float yaw, string art)
        {
            var go = ArenaKit.Box(root, name, at + Vector3.up * size.y * 0.5f, size, colour, Quaternion.Euler(0f, yaw, 0f), collider: false, art: art);
            if (!ArenaKit.HasModel(art)) go.SetActive(false);
            return go;
        }

        Material Glow(Color colour, float brightness)
        {
            var m = ArenaKit.Glow(colour, brightness);
            sceneryMaterials.Add(m);
            return m;
        }

        // ---------------- The disco ----------------

        void Disco()
        {
            // The stage round the floor, a little below it, and the dark beneath.
            float stage = Half + 14f;
            foreach (var (x, z, w, d) in new[]
                     {
                         (0f, Half + 7f, stage * 2f, 14f), (0f, -Half - 7f, stage * 2f, 14f),
                         (Half + 7f, 0f, 14f, Half * 2f), (-Half - 7f, 0f, 14f, Half * 2f),
                     })
                ArenaKit.Box(root, "Stage", center + new Vector3(x, -1.6f, z), new Vector3(w, 1f, d), new Color(0.15f, 0.15f, 0.18f), collider: false);
            ArenaKit.Box(root, "Abyss", center - Vector3.up * 40f, new Vector3(Half * 6f, 1f, Half * 6f), new Color(0.06f, 0.03f, 0.1f), collider: false);
            // A neon edge round the stage.
            var neonPink = Glow(new Color(1f, 0.17f, 0.84f), 3f);
            var neonCyan = Glow(new Color(0.13f, 0.9f, 1f), 3f);
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                var strip = ArenaKit.Box(root, "Neon", center + turn * new Vector3(0f, -1.05f, Half + 0.8f), new Vector3(Half * 2f + 1.6f, 0.12f, 0.25f),
                    Color.white, turn, collider: false);
                strip.GetComponent<Renderer>().sharedMaterial = side % 2 == 0 ? neonPink : neonCyan;
                strip.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Speakers at the corners, facing the floor.
            foreach (var (sx, sz) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
            {
                Vector3 at = center + new Vector3(sx * (Half + 6f), -1.1f, sz * (Half + 6f));
                Prop("Speaker", at, new Vector3(3f, 5f, 3f), new Color(0.12f, 0.12f, 0.14f), Mathf.Atan2(-sx, -sz) * Mathf.Rad2Deg, "NumberDiscoSpeaker");
                Prop("Speaker", at + new Vector3(-sx * 3.4f, 0f, 0f), new Vector3(3f, 5f, 3f), new Color(0.12f, 0.12f, 0.14f), Mathf.Atan2(-sx, -sz) * Mathf.Rad2Deg,
                    "NumberDiscoSpeaker");
            }
            // The mirror ball high over the middle, turning (see Update), and spotlights sweeping.
            var ball = Prop("DiscoBall", center + Vector3.up * 22f, new Vector3(4f, 4f, 4f), new Color(0.8f, 0.8f, 0.85f), 0f, "NumberDiscoBall");
            discoBall = ball.transform;
            var colours = new[] { new Color(1f, 0.2f, 0.8f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.85f, 0.2f), new Color(0.5f, 0.3f, 1f) };
            for (int k = 0; k < 4; k++)
            {
                var spot = new GameObject("Spotlight").AddComponent<Light>();
                spot.transform.SetParent(root, false);
                spot.transform.position = center + Quaternion.Euler(0f, 45f + k * 90f, 0f) * Vector3.forward * (Half + 4f) + Vector3.up * 18f;
                spot.type = LightType.Spot;
                spot.spotAngle = 30f;
                spot.innerSpotAngle = 12f;
                spot.range = 60f;
                spot.intensity = 600f;
                spot.color = colours[k];
                spot.shadows = LightShadows.None;
                spotlights.Add(spot.transform);
            }
            // Night: a dark purple sky, a weak moon, the floor lit by the show.
            Air(new Vector3(60f, 30f, 0f), new Color(0.6f, 0.55f, 0.9f), 0.45f, new Color(0.08f, 0.04f, 0.14f), 0.006f,
                new Color(0.06f, 0.03f, 0.12f), new Color(0.35f, 0.25f, 0.55f), new Color(0.4f, 0.25f, 0.45f), new Color(0.15f, 0.1f, 0.2f), 1f);
        }

        // ---------------- The lake ----------------

        void Lake()
        {
            var random = new System.Random(23);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            // The pond under the rafts (deep enough that a car through it is gone), and its shore round about.
            var water = ArenaKit.Box(root, "Water", center - Vector3.up * 3.5f, new Vector3(Half * 2f + 40f, 0.2f, Half * 2f + 40f), Color.white, collider: false);
            var waterMaterial = Glow(new Color(0.2f, 0.5f, 0.55f, 0.88f), 0.9f);
            water.GetComponent<Renderer>().sharedMaterial = waterMaterial;
            water.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ArenaKit.Box(root, "PondBed", center - Vector3.up * 14f, new Vector3(Half * 2f + 40f, 1f, Half * 2f + 40f), new Color(0.24f, 0.2f, 0.12f), collider: false);
            float shore = Half + 20f;
            foreach (var (x, z, w, d) in new[]
                     {
                         (0f, shore + 30f, shore * 2f + 120f, 60f), (0f, -shore - 30f, shore * 2f + 120f, 60f),
                         (shore + 30f, 0f, 60f, shore * 2f), (-shore - 30f, 0f, 60f, shore * 2f),
                     })
                ArenaKit.Box(root, "Shore", center + new Vector3(x, -3.2f, z), new Vector3(w, 1f, d), new Color(0.31f, 0.48f, 0.27f), collider: false);
            // At the water's edge: rocks, reeds; on the water: lily pads; frogs here and there.
            for (int i = 0; i < 28; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                Vector3 dir = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                // On the square shore line, round the pond.
                float reach = shore / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z));
                Vector3 at = center + dir * (reach - R(1f, 4f)) + Vector3.down * 3.4f;
                if (i % 3 == 0) Prop("Rock", at, new Vector3(6f, 2f, 6f) * R(0.7f, 1.3f), new Color(0.5f, 0.45f, 0.4f), R(0f, 360f), "NumberPondRock");
                else Prop("Reeds", at, new Vector3(4f, 3f, 4f) * R(0.8f, 1.2f), new Color(0.3f, 0.5f, 0.25f), R(0f, 360f), "NumberPondReeds");
            }
            for (int i = 0; i < 24; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(Half * 1.1f, shore - 3f);
                Vector3 dir = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Prop("Lily", center + dir * d + Vector3.down * 3.45f, new Vector3(3f, 0.6f, 3f), new Color(0.3f, 0.55f, 0.25f), R(0f, 360f), "NumberPondLily");
                if (i % 4 == 0)
                    Prop("Frog", center + dir * d + Vector3.down * 3.2f, new Vector3(1f, 0.8f, 1f), new Color(0.35f, 0.6f, 0.25f), R(0f, 360f), "NumberPondFrog");
            }
            // Pines on the banks.
            for (int i = 0; i < 46; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                Vector3 dir = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float reach = shore / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z));
                float k = R(0.8f, 1.5f);
                Prop("Pine", center + dir * (reach + R(6f, 40f)) + Vector3.down * 2.7f, new Vector3(6f, 11f, 6f) * k, new Color(0.2f, 0.36f, 0.16f), R(0f, 360f),
                    "CtfForestTree");
            }
            Air(new Vector3(40f, -50f, 0f), new Color(1f, 0.93f, 0.8f), 1.5f, new Color(0.7f, 0.82f, 0.8f), 0.003f,
                new Color(0.55f, 0.75f, 0.92f), new Color(0.55f, 0.72f, 0.95f), new Color(0.82f, 0.9f, 0.8f), new Color(0.35f, 0.42f, 0.3f), 1.05f);
        }

        void Air(Vector3 sunAngles, Color sun, float strength, Color fog, float density, Color sky, Color ambientSky, Color ambientEquator,
            Color ambientGround, float ambient)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>().Within(400f).ClearToSky()
                .Configure(sunAngles, sun, strength, fog, density, sky, ambientSky, ambientEquator, ambientGround, ambient);
        }

        // The disco's motion: the ball turning, the spotlights sweeping the floor.
        void LateUpdate()
        {
            if (discoBall) discoBall.rotation = Quaternion.Euler(0f, Time.time * 25f, 0f);
            for (int k = 0; k < spotlights.Count; k++)
            {
                var spot = spotlights[k];
                if (!spot) continue;
                float t = Time.time * (0.6f + 0.15f * k) + k * 1.7f;
                Vector3 aim = center + new Vector3(Mathf.Sin(t) * Half * 0.8f, 0f, Mathf.Cos(t * 1.3f) * Half * 0.8f);
                spot.rotation = Quaternion.LookRotation(aim - spot.position);
            }
        }
    }
}
