using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The number floor's five settings: same ten by ten logic, different cell placement.</summary>
    public partial class NumberFloorMode
    {
        const int Arenas = 5;
        const int StudioArena = 0, DiscoArena = 1, LakeArena = 2;
        static readonly string[] ArenaNames = { "Yarışma Stüdyosu", "Disko", "Bataklık Nilüferleri", "Arı Kovanı", "Buz Gölü" };
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.number." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this setting (0 studio, 1 disco, 2 bayou, 3 hive, 4 frozen lake), to try one out; -1: another each time.")]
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
            StudioArena => NumberStudio.CellArt(index, cellsPerSide),
            DiscoArena => "NumberDiscoCell",
            LakeArena => "NumberRaftCell",
            IceArena => "NumberIceCell",
            _ => "NumberHiveCell",
        };

        /// <summary>The middle of the top of cell (x, z) of the logical grid, in the world, on this arena's layout.</summary>
        Vector3 CellPosition(int x, int z)
        {
            switch (Arena)
            {
                case DiscoArena: return DiamondCellPosition(x, z);
                case LakeArena: return BayouCellPosition(x, z);
                case HiveArena:
                case IceArena: return HiveCellPosition(x, z);
                default:
                    return center + new Vector3((x + 0.5f) * cellSize - Half, NumberStudio.CellHeight(z * cellsPerSide + x, cellsPerSide), (z + 0.5f) * cellSize - Half);
            }
        }

        int CellAt(Vector3 position)
        {
            switch (Arena)
            {
                case DiscoArena: return DiamondCellAt(position);
                case LakeArena: return BayouCellAt(position);
                case HiveArena:
                case IceArena: return HiveCellAt(position);
            }
            Vector3 local = position - center;
            int x = Mathf.Clamp(Mathf.FloorToInt((local.x + Half) / cellSize), 0, cellsPerSide - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt((local.z + Half) / cellSize), 0, cellsPerSide - 1);
            return z * cellsPerSide + x;
        }

        /// <summary>Within the floor's outline (the holes in it too), not past its edge.</summary>
        bool OverFloor(Vector3 position)
        {
            if (Arena == DiscoArena) return DiamondOnFloor(position);
            Vector3 local = position - center;
            return Mathf.Abs(local.x) < Half && Mathf.Abs(local.z) < Half;
        }

        Quaternion CellTilt(int index) => Arena == StudioArena ? NumberStudio.CellTilt(index, cellsPerSide, cellSize) : Quaternion.identity;

        Quaternion CellTurn(int index) => Arena switch
        {
            StudioArena => NumberStudio.CellRotation(index, cellsPerSide, cellSize),
            DiscoArena => DiamondTurn,
            _ => Quaternion.identity,
        };

        // digits keep the diamond turn, or the slope on studio ramps (no yaw)
        Quaternion DigitTurn(int index) => Arena == DiscoArena ? DiamondTurn : CellTilt(index);

        float FallLine => center.y - (IsHive ? HiveKillDepth : Arena == IceArena ? IceKillDepth : fallDepth);

        Color FadeColor => IsHive ? HiveFadeColor : Arena == IceArena ? IceFadeColor : CellColor;

        void BuildScenery()
        {
            switch (Arena)
            {
                case StudioArena: NumberStudio.Build(root, center, this, CellCount); break;
                case DiscoArena: DiamondDisco(); break;
                case LakeArena: BayouScenery(); break;
                case HiveArena: Hive(); break;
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
