using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Buz Gölü: a round mountain lake at night, frozen over: the whole of it is the floor, cracked into slabs, everything at a real car's size. Models: ArtSource/Maps/_build/NumberIceModels.py, moving parts: <see cref="NumberIceRig"/></summary>
    public partial class NumberFloorMode
    {
        const int IceArena = 4;
        const float IceWater = -1.7f;
        const float IceKillDepth = 4.5f;
        const int IcePosts = 16;
        const float IcePostRound = 56.5f;
        // the shore's models drawn in to the floor; distances here are the models' own
        const float IceNear = 0.72f;

        static readonly Color IceFadeColor = new(0.72f, 0.92f, 1f);

        // the land's height by distance from the middle (printed by the build script; it hardly changes going round)
        static readonly Vector2[] IceLand = { new(54f, -0.8f), new(58f, -0.35f), new(62f, 0.02f), new(66f, 0.5f), new(70f, 0.9f), new(76f, 1.1f) };

        static float IceLandAt(float away)
        {
            for (int i = 1; i < IceLand.Length; i++)
                if (away < IceLand[i].x) return Mathf.Lerp(IceLand[i - 1].y, IceLand[i].y, Mathf.InverseLerp(IceLand[i - 1].x, IceLand[i].x, away));
            return IceLand[^1].y;
        }

        void FrozenLake()
        {
            var land = IceLook("IceLand");
            var slab = IceLook("IceSlab");
            var water = IceLook("IceWater");
            if (slab) slab.SetFloat("_Floor", 1f);
            if (slab) slab.SetFloat("_Half", Floor.Flat * 0.5f);
            if (water) water.SetFloat("_Water", 1f);
            WearCells(slab);

            Hang("NumberIceShore", Vector3.zero, 0f, land);
            Hang("NumberIceForest", Vector3.zero, 0f, land);
            // the snowy shore begins right at the outermost slabs: its edge is their own outline
            Hang("NumberIceShelf", Vector3.zero, 0f, land);
            Floor.Fence(root, center, 6f, 30f);
            var lake = ArenaKit.Box(root, "LakeWater", center + Vector3.up * (IceWater - 0.25f), new Vector3(116f, 0.5f, 116f), new Color(0.02f, 0.05f, 0.09f), collider: false);
            if (water) lake.GetComponent<Renderer>().sharedMaterial = water;
            lake.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            IceShore(land);
            IceSky();

            var rig = root.gameObject.AddComponent<NumberIceRig>();
            rig.Begin(center, center.y + IceWater, cellObjects);

            // moonlight from over the north ridge, the aurora's green in what falls from the sky
            Air(new Vector3(38f, 152f, 0f), new Color(0.66f, 0.8f, 1f), 1.15f, new Color(0.075f, 0.14f, 0.22f), 0.0016f,
                new Color(0.02f, 0.05f, 0.12f), new Color(0.27f, 0.42f, 0.54f), new Color(0.25f, 0.33f, 0.45f), new Color(0.16f, 0.2f, 0.28f), 1f);
            root.GetComponentInChildren<DriftAtmosphere>().Sky(SkyStyle.Night).Glow(0.35f);
        }

        Material IceLook(string name)
        {
            var shader = Shader.Find("CarParty/Frozen Lake");
            if (!shader)
            {
                Debug.LogError("[CarParty] Frozen lake: its shader is missing, the plain palette stays.");
                return null;
            }
            var look = new Material(shader) { name = name };
            var palette = PartyArt.Instance ? PartyArt.Instance.Palette : null;
            if (palette) look.SetTexture("_BaseMap", palette.HasProperty("_BaseMap") ? palette.GetTexture("_BaseMap") : palette.mainTexture);
            sceneryMaterials.Add(look);
            return look;
        }

        // a point of the shore: degrees round the lake (0: north), metres from its middle
        static Vector3 OnShore(float turn, float away, float sunk = 0f) =>
            Quaternion.Euler(0f, turn, 0f) * Vector3.forward * (away * IceNear) + Vector3.up * (IceLandAt(away) - sunk);

        void IceShore(Material land)
        {
            // lanterns round the lake, bulbs strung between them
            float gap = 2f * IcePostRound * IceNear * Mathf.Sin(Mathf.PI / IcePosts) / 19.6f;
            for (int k = 0; k < IcePosts; k++)
            {
                float turn = k * 360f / IcePosts;
                Hang("NumberIcePost", OnShore(turn, IcePostRound), turn + 180f, land);
                float between = turn + 180f / IcePosts;
                Vector3 way = Quaternion.Euler(0f, between, 0f) * Vector3.forward * (IcePostRound * IceNear * Mathf.Cos(Mathf.PI / IcePosts));
                Hang("NumberIceBulbs", way + Vector3.up * IceLandAt(IcePostRound), between, land, new Vector3(gap, 1f, 1f));
            }
            // the cabin by the north shore with its landing, a second one across the lake
            IceHouse(land, 24f, 72f);
            IceHouse(land, 214f, 74f);
            Hang("NumberIceJetty", Quaternion.Euler(0f, 11f, 0f) * Vector3.forward * (57f * IceNear) + Vector3.down * 0.75f, 191f, land, new Vector3(1f, 1f, 0.5f));
            Hang("NumberIceJetty", Quaternion.Euler(0f, 236f, 0f) * Vector3.forward * (57f * IceNear) + Vector3.down * 0.75f, 56f, land, new Vector3(1f, 1f, 0.5f));

            var random = new System.Random(19);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int k = 0; k < 40; k++)
            {
                float turn = k * 9f + R(-3f, 3f), away = R(64f, 82f);
                if (Mathf.Abs(Mathf.DeltaAngle(turn, 24f)) < 13f || Mathf.Abs(Mathf.DeltaAngle(turn, 214f)) < 13f) continue;
                Hang(k % 3 == 0 ? "NumberIcePineB" : "NumberIcePineA", OnShore(turn, away, 0.2f), R(0f, 360f), land, Vector3.one * R(0.85f, 1.35f));
            }
            for (int k = 0; k < 9; k++)
                Hang("NumberIceRocks", OnShore(k * 40f + R(-9f, 9f), R(54.5f, 60f), 0.3f), R(0f, 360f), land, Vector3.one * R(0.6f, 1.1f));
        }

        void IceHouse(Material land, float turn, float away)
        {
            Vector3 at = OnShore(turn, away, 0.35f);
            Hang("NumberIceCabin", at, turn + 180f, land);
            HiveLight(at + Quaternion.Euler(0f, turn + 180f, 0f) * Vector3.forward * 6f + Vector3.up * 2.6f, new Color(1f, 0.66f, 0.3f), 26f, 90f);
        }

        void IceSky()
        {
            var shader = Shader.Find("CarParty/Aurora");
            if (!shader) return;
            var look = new Material(shader) { name = "Aurora" };
            sceneryMaterials.Add(look);
            Hang("NumberIceAurora", Vector3.zero, 0f, look);
            var second = new Material(look) { name = "Aurora 2" };
            second.SetFloat("_Strength", 0.4f);
            sceneryMaterials.Add(second);
            Hang("NumberIceAurora", Vector3.down * 25f, 34f, second, new Vector3(0.86f, 1.15f, 0.86f));
        }
    }
}
