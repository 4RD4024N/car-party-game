using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Four collapsing-floor arenas built in code on every machine; the host carves each floor's shape at round start (<see cref="CarveFloor"/>)</summary>
    public partial class SpleefMode
    {
        const int Arenas = 4;
        const int GreenhouseArena = 1;
        static readonly string[] ArenaNames = { "Kristal Mağara", GreenhouseName, OperaArenaName, "Dev Yapboz" };
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.spleef." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this arena (0 Kristal Mağara, 1 Cam Sera, 2 Opera Sahnesi, 3 Dev Yapboz), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        static readonly Color Iron = new(0.23f, 0.235f, 0.255f);

        readonly List<Material> sceneryMaterials = new();

        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        string CellArt => Arena switch
        {
            SpleefCrystalArena => "SpleefCrystalCell",
            GreenhouseArena => GreenhouseCellArt,
            OperaArena => "SpleefOperaCell",
            _ => null,
        };

        // quarter turns so the floor is no wallpaper; opera planks all run one way
        Quaternion CellTurn(int x, int z)
        {
            if (Arena == OperaArena) return OperaCellTurn(x, z);
            if (Arena == PuzzleArena) return Quaternion.identity;
            return Quaternion.Euler(0f, 90f * (int)(Hash(z, x) * 4f), 0f);
        }

        Color CellColor(int x, int z)
        {
            bool even = (x + z) % 2 == 0;
            return Arena switch
            {
                SpleefCrystalArena => even ? CrystalA : CrystalB,
                GreenhouseArena => GreenhouseCellColor(x, z),
                OperaArena => OperaCellColor(x, z),
                _ => PuzzlePaintColor(PuzzlePaint(x, z)),
            };
        }

        void CarveFloor(PartyModeNet net)
        {
            if (!net.IsServer || TwoFloors) return;
            for (int i = 0; i < CellCount; i++)
                if (Carved(i)) net.SetCell(i, PartyModeNet.MakeCell(PartyModeNet.Gone, 0));
        }

        bool Carved(int index)
        {
            if (IsGreenhouse) return GreenhouseCarved(index);
            if (Arena == OperaArena) return OperaCarved(index);
            if (Arena == PuzzleArena) return PuzzleCarved(index % ArenaSide, index / ArenaSide);
            return false;
        }

        float Hash(int x, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (uint)(ArenaSide * 83492791);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xffff) / 65536f;
            }
        }

        void BuildScenery()
        {
            switch (Arena)
            {
                case SpleefCrystalArena: CrystalCave(); break;
                case GreenhouseArena: Greenhouse(); break;
                case OperaArena: OperaHouse(); break;
                case PuzzleArena: PuzzleTable(); break;
            }
        }

        void DisposeScenery()
        {
            foreach (var m in sceneryMaterials) if (m) Destroy(m);
            sceneryMaterials.Clear();
        }

        Transform Scenery(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        GameObject Prop(Transform parent, string name, Vector3 position, Vector3 size, Color color, Quaternion? rotation = null, string art = null,
            bool shadows = true)
        {
            var go = ArenaKit.Box(parent, name, position, size, color, rotation, collider: false, art: art);
            var c = go.GetComponent<Collider>();
            if (c) c.enabled = false;
            if (!shadows)
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        void Sheet(Transform parent, string name, float depth, float size, Color color, float brightness)
        {
            var go = Prop(parent, name, center - Vector3.up * depth, new Vector3(size, 0.5f, size), color, shadows: false);
            var material = ArenaKit.Glow(color, brightness);
            material.SetFloat("_ZWrite", 1f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.GeometryLast;
            sceneryMaterials.Add(material);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.receiveShadows = false;
        }

        void Air(Vector3 sunAngles, Color sun, float strength, Color fog, float density, Color sky, Color ambientSky, Color ambientEquator,
            Color ambientGround, float ambient)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>()
                .Configure(sunAngles, sun, strength, fog, density, sky, ambientSky, ambientEquator, ambientGround, ambient);
            at.GetComponent<DriftAtmosphere>().ClearToSky();
        }
    }
}
