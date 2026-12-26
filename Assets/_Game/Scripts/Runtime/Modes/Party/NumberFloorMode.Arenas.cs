using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>The number floor's three settings: same ten by ten logic, different cell placement.</summary>
    public partial class NumberFloorMode
    {
        const int Arenas = 3;
        const int DiscoArena = 0, LakeArena = 1;
        static readonly string[] ArenaNames = { "Disko", "Bataklık Nilüferleri", "Buz Gölü" };
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.number." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this setting (0 disco, 1 bayou, 2 frozen lake), to try one out; -1: another each time.")]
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

        string CellArt(int index) => Arena switch
        {
            DiscoArena => "NumberDiscoCell",
            LakeArena => "NumberRaftCell",
            _ => "NumberIceCell",
        };

        CellFloor floor;
        (int arena, int across, float size) floorFor = (-1, 0, 0f);

        /// <summary>The arena's cells: the same ten by ten game on another shape</summary>
        CellFloor Floor
        {
            get
            {
                var wanted = (Arena, cellsPerSide, cellSize);
                if (floor != null && floorFor == wanted) return floor;
                floorFor = wanted;
                return floor = Arena switch
                {
                    // wide neon seams between the disco's squares, the whole floor on its corner
                    DiscoArena => new SquareFloor(cellsPerSide, cellSize - CellFloor.Seam + DiamondGap, DiamondGap, DiamondYaw),
                    LakeArena => new RaftFloor(cellsPerSide, cellSize),
                    // 109 slabs: the lake itself, round
                    IceArena => new HexDiscFloor(5.3f, HexCellWide),
                    _ => new SquareFloor(cellsPerSide, cellSize),
                };
            }
        }

        // flat side to flat side, on the frozen lake
        const float HexCellWide = 5.4f;

        /// <summary>The middle of a cell's top in the world</summary>
        Vector3 CellCenter(int index) =>
            center + Floor.Middle(index);

        int CellAt(Vector3 position) => Floor.Nearest(position - center);

        /// <summary>Within the floor's outline (the holes in it too), not past its edge.</summary>
        bool OverFloor(Vector3 position) => Floor.Contains(position - center);

        // cells and their digits
        Quaternion CellTurn => Arena == DiscoArena ? DiamondTurn : Quaternion.identity;

        float FallLine => center.y - (Arena == IceArena ? IceKillDepth : fallDepth);

        Color FadeColor => Arena == IceArena ? IceFadeColor : CellColor;

        void BuildScenery()
        {
            switch (Arena)
            {
                case DiscoArena: DiamondDisco(); break;
                case LakeArena: BayouScenery(); break;
                case IceArena: FrozenLake(); break;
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

        // a model at its own size, its origin at the offset; no shadow: what hangs round the floor must not darken it
        GameObject Hang(string key, Vector3 offset, float yaw, Material look, Vector3? scale = null)
        {
            var go = ArenaKit.Place(root, key, center + offset, Quaternion.Euler(0f, yaw, 0f));
            if (!go) return null;
            go.transform.localScale = scale ?? Vector3.one;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (look) r.sharedMaterial = look;
            }
            return go;
        }

        // all cells in one look
        void WearCells(Material look)
        {
            if (!look) return;
            for (int i = 0; i < cellObjects.Length; i++) cellRenderers[i].sharedMaterial = cellMaterials[i] = look;
        }

        void LampLight(Vector3 offset, Color colour, float range, float intensity)
        {
            var light = new GameObject("LampLight").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.position = center + offset;
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = colour;
            light.shadows = LightShadows.None;
        }

        Material Glow(Color colour, float brightness)
        {
            var m = ArenaKit.Glow(colour, brightness);
            sceneryMaterials.Add(m);
            return m;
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
