using System;
using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Tron's "Aurora Tas Cemberi": a dark moor under a green aurora round a ring of twelve standing stones at 40 m. Stones are walls (HitsStone tells the host) and their gaps cut the inner and outer field; a stone sinks into the moor once the closing edge has passed it (TronAuroraRig).
    /// Built alike on every machine; Vector2 coordinates are (x, z) from the arena's centre.
    /// </summary>
    public static class TronAuroraArena
    {
        public const string ArenaName = "Aurora Taş Çemberi";

        /// <summary>A green edge fits the moor better than the grid's blue</summary>
        public static readonly Color EdgeColor = new(0.35f, 1f, 0.62f);

        const int StoneCount = 12;
        const float RingRadius = 40f;
        const float StoneWidth = 3f, StoneDepth = 2f, StoneHeight = 7f;
        const float BotClearance = 3.1f; // a stone's half diagonal (1.8) and a car's half width, with a little to spare
        const float SpawnGapLead = 18f; // degrees: about where a car aiming in at its start would cross the ring

        // models' boxes (ArtSource/Maps/_build/TronAurora_report.json): the moor's flat floor at its z = 0
        const string StoneKey = "TronAuroraStone", RuneKey = "TronAuroraRune", MoorKey = "TronAuroraMoor", SkyKey = "TronAuroraSky";
        static readonly Vector3 MoorSize = new(640f, 40f, 640f);
        const float MoorMiddle = 14f;      // the box's middle above the floor (z -6 .. 34)
        static readonly Vector3 SkySize = new(1180f, 450f, 1180f);
        const float SkyMiddle = 175f;      // z -50 .. 400
        static readonly Vector3 RuneSize = new(1.072f, 4f, 1.946f);
        const float RuneMiddle = 3.6f;     // the runes' middle on a 7 m stone

        static readonly Color MoorColor = new(0.184f, 0.227f, 0.153f);
        static readonly Color StoneColor = new(0.345f, 0.361f, 0.329f);

        // each stone's own height: a little taller or shorter round the ring
        static readonly float[] Heights = { 1f, 0.92f, 1.06f, 0.96f, 1.1f, 0.94f, 1.03f, 0.9f, 1.08f, 0.97f, 1.05f, 0.93f };

        static readonly Vector2[] Stones = MakeStones();

        static Vector2[] MakeStones()
        {
            var stones = new Vector2[StoneCount];
            for (int i = 0; i < StoneCount; i++)
            {
                float a = i * 360f / StoneCount * Mathf.Deg2Rad;
                stones[i] = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * RingRadius;
            }
            return stones;
        }

        /// <summary>The floor, solid edge (invisible wall round the moor's dry-stone one), ring, sky and air; the mode adds its own glowing edge. edgeHalf reads the deadly edge now, for the stones</summary>
        public static void Build(Transform root, Vector3 center, float half, Func<float> edgeHalf)
        {
            // moor's floor is modelled for half = 90 (wall at 92, floor to 93.2)
            if (!Mathf.Approximately(half, 90f))
                Debug.LogWarning($"[CarParty] Tron: {ArenaName} is modelled for half 90, not {half}.");

            bool moor = ArenaKit.HasModel(MoorKey);
            var floor = ArenaKit.Box(root, "Floor", center - Vector3.up * 0.5f, new Vector3(half * 2f + 6f, 1f, half * 2f + 6f), MoorColor);
            if (moor)
            {
                floor.GetComponent<Renderer>().enabled = false;
                var land = ArenaKit.Box(root, "Moor", center + Vector3.up * MoorMiddle, MoorSize, MoorColor, collider: false, art: MoorKey);
                foreach (var r in land.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // the hills are far off, the moon high
            }

            // solid edge with the shell's height where the mode has it; the wall that shows is the moor's
            for (int s = 0; s < 4; s++)
            {
                bool alongX = s % 2 == 0;
                float sign = s < 2 ? 1f : -1f;
                Vector3 offset = alongX ? new Vector3(0f, 0f, sign * (half + 2.5f)) : new Vector3(sign * (half + 2.5f), 0f, 0f);
                Vector3 size = alongX ? new Vector3(half * 2f + 6f, 12f, 1f) : new Vector3(1f, 12f, half * 2f + 6f);
                var wall = ArenaKit.Box(root, "EdgeWall", center + offset + Vector3.up * 6f, size, StoneColor);
                if (moor) wall.GetComponent<Renderer>().enabled = false;
            }

            var ringRoots = new Transform[StoneCount];
            var reach = new float[StoneCount];
            var runes = new List<Renderer>();
            for (int i = 0; i < StoneCount; i++)
            {
                ringRoots[i] = Stone(root, center, i, runes);
                reach[i] = Mathf.Max(Mathf.Abs(Stones[i].x), Mathf.Abs(Stones[i].y));
            }

            var rigObject = new GameObject("AuroraRig");
            rigObject.transform.SetParent(root, false);
            rigObject.transform.position = center;
            var rig = rigObject.AddComponent<TronAuroraRig>();
            rig.Setup(edgeHalf, ringRoots, reach, Heights, StoneHeight, runes);

            Sky(root, center);
            Air(root, center);
        }

        // a stone on its own root, runes with it: the root is what sinks; every second one turned half round so runes show on both faces
        static Transform Stone(Transform root, Vector3 center, int index, List<Renderer> runes)
        {
            Vector2 at = Stones[index];
            Vector3 radial = new Vector3(at.x, 0f, at.y).normalized;
            float height = Heights[index];
            var holder = new GameObject($"RingStone{index}").transform;
            holder.SetParent(root, false);
            holder.SetPositionAndRotation(center + new Vector3(at.x, 0f, at.y), Quaternion.LookRotation(index % 2 == 0 ? radial : -radial));

            ArenaKit.Box(holder, "Stone", holder.position + Vector3.up * StoneHeight * height * 0.5f,
                new Vector3(StoneWidth, StoneHeight * height, StoneDepth), StoneColor, holder.rotation, art: StoneKey);
            if (ArenaKit.HasModel(RuneKey))
            {
                var rune = ArenaKit.Box(holder, "Runes", holder.position + Vector3.up * RuneMiddle * height,
                    new Vector3(RuneSize.x, RuneSize.y * height, RuneSize.z), StoneColor, holder.rotation, collider: false, art: RuneKey);
                foreach (var r in rune.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue; // the plain box the model replaced
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    runes.Add(r);
                }
            }
            return holder;
        }

        // the sky is its own light: palette colours drawn past the moon's reach
        static void Sky(Transform root, Vector3 center)
        {
            if (!ArenaKit.HasModel(SkyKey)) return;
            var sky = ArenaKit.Box(root, "AuroraSky", center + Vector3.up * SkyMiddle, SkySize, Color.black, collider: false, art: SkyKey);
            Material own = null;
            foreach (var r in sky.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (r.enabled && r.sharedMaterial) own = r.sharedMaterial;
            }
            Texture palette = own ? own.mainTexture : null;
            if (!palette) return; // keeps the lit palette: dimmer, not wrong
            var material = ArenaKit.Glow(Color.white, 0.85f);
            material.SetFloat("_ZWrite", 1f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.GeometryLast;
            material.SetTexture("_BaseMap", palette);
            foreach (var r in sky.GetComponentsInChildren<Renderer>())
                if (r.enabled) r.sharedMaterial = material;
            sky.AddComponent<TronAuroraOwnedMaterial>().Own(material);
        }

        // moonlit night: cold moon, aurora's green in the ambient, thin ground fog leaving the sky alone
        static void Air(Transform root, Vector3 center)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>().Within(900f).ClearToSky()
                .Configure(new Vector3(52f, -28f, 0f), new Color(0.62f, 0.78f, 0.92f), 0.55f, new Color(0.03f, 0.065f, 0.075f), 0.0013f,
                    new Color(0.012f, 0.022f, 0.045f), new Color(0.26f, 0.5f, 0.42f), new Color(0.24f, 0.32f, 0.34f), new Color(0.1f, 0.12f, 0.12f), 1.05f);
        }

        /// <summary>Starts spread as the mode spreads them, each aiming through a gap in the ring: no car meets a stone in its first 1.5 s (gaps 30 degrees apart, so up to 12 cars never share one)</summary>
        public static Pose SpawnPose(Vector3 center, float half, int rank, int count)
        {
            float degrees = rank / (float)Mathf.Max(1, count) * 360f;
            float angle = degrees * Mathf.Deg2Rad;
            Vector3 out_ = new(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            if (count <= 1) return new Pose(center + Vector3.up * 0.6f, ArenaKit.Flat(Quaternion.Euler(0f, 35f, 0f) * -out_));
            Vector3 position = out_ * (half * 0.62f);
            float gap = (Mathf.Round((degrees + SpawnGapLead - 15f) / 30f) * 30f + 15f) * Mathf.Deg2Rad;
            Vector3 target = new Vector3(Mathf.Sin(gap), 0f, Mathf.Cos(gap)) * RingRadius;
            return new Pose(center + position + Vector3.up * 0.6f, ArenaKit.Flat(target - position));
        }

        /// <summary>Is this point (the car's nose) on a stone, pad included; the collider stops the car with its nose a little short of the face</summary>
        public static bool HitsStone(Vector2 point, float pad = 0.6f)
        {
            foreach (Vector2 stone in Stones)
            {
                Vector2 rel = point - stone;
                Vector2 radial = stone / RingRadius;
                float across = Mathf.Abs(rel.x * radial.y - rel.y * radial.x);
                float along = Mathf.Abs(Vector2.Dot(rel, radial));
                if (along < StoneDepth * 0.5f + pad && across < StoneWidth * 0.5f + pad) return true;
            }
            return false;
        }

        /// <summary>For the bots: how far along a ray (d normalised) from p to a stone, up to reach; each stone counts as a circle wide enough for the car to pass; one behind the car does not count</summary>
        public static float StoneDistance(Vector2 p, Vector2 d, float reach)
        {
            float best = reach;
            foreach (Vector2 stone in Stones)
            {
                Vector2 to = stone - p;
                float ahead = Vector2.Dot(to, d);
                if (ahead <= 0f) continue;
                float off = to.sqrMagnitude - ahead * ahead;
                float room = BotClearance * BotClearance - off;
                if (room < 0f) continue;
                float t = Mathf.Max(0f, ahead - Mathf.Sqrt(room));
                if (t < best) best = t;
            }
            return best;
        }
    }

    /// <summary>Destroys a material made at run time along with its object.</summary>
    public sealed class TronAuroraOwnedMaterial : MonoBehaviour
    {
        Material material;

        public void Own(Material owned) => material = owned;

        void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
