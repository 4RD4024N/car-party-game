using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The paint war's arenas: each is a modelled scene (one of mapScenes), its paint floor built onto it; this round's comes from the map choice, the same on every machine.</summary>
    public partial class PaintMode
    {
        /// <summary>Arena names by scene.</summary>
        static readonly System.Collections.Generic.Dictionary<string, string> SceneArenaNames = new()
        {
            ["Map_Paint_Factory"] = "Boya Fabrikası",
            ["Map_Paint_IceLake"] = "Buz Gölü",
            ["Map_Paint_Tulip"] = "Lale Bahçesi",
            ["Map_Paint_Graffiti"] = "Grafiti Parkı",
        };
        int Arenas => Mathf.Max(1, MapSceneCount);
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.paint." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaScene => MapSceneAt(Arena);
        protected override bool BuildsOverSceneFor(int choice) => true;
        protected override int SceneIndexFor(int choice) => Mathf.Abs(choice) % Arenas;
        /// <summary>An arena's floor is always this many cells a side: its scene is modelled to fit (3 m cells, 120 m).</summary>
        public const int ModelledCells = 40;
        public const int FactoryCells = ModelledCells;
        /// <summary>
        /// An arena's cells under something solid, written by its Blender script to Resources/PaintMaps/Paint&lt;Name&gt;Mask.txt for scene Map_Paint_&lt;Name&gt;:
        /// one line per row (z), '.' paint, '#' solid, 'b' paint but no bomb or bot target.
        /// </summary>
        public static string MaskResourceFor(string scene) => "PaintMaps/Paint" + scene.Replace("Map_Paint_", "") + "Mask";

        [Tooltip("The arena's paint layer (PAINT_ mesh, UVs across the 120 m floor), set by the loaded scene's map links.")]
        [SerializeField] Renderer factoryLayer;
        Renderer factoryBound;

        /// <summary>The paint layer's look, one for every arena (Resources/PaintMaps/PaintLayer.mat, shader CarParty/Map Paint Floor: splattered edges).</summary>
        const string LayerMaterialResource = "PaintMaps/PaintLayer";
        static readonly int FloorSizeId = Shader.PropertyToID("_FloorSize"), MaskMapId = Shader.PropertyToID("_MaskMap");

        // the layer gets this round's paint texture on the shared paint look; without that asset, on the scene's own see-through lit material as before
        void BindFactoryLayer()
        {
            if (!factoryLayer || !texture) return;
            if (floorMaterial) Destroy(floorMaterial);
            var look = Resources.Load<Material>(LayerMaterialResource);
            floorMaterial = new Material(look && look.shader && look.shader.isSupported ? look : factoryLayer.sharedMaterial) { name = "PaintFloor" };
            floorMaterial.SetTexture("_BaseMap", texture);
            floorMaterial.SetTexture("_MainTex", texture);
            floorMaterial.SetTexture(MaskMapId, maskTexture);
            floorMaterial.SetFloat(FloorSizeId, Side * cellSize);
            factoryLayer.sharedMaterial = floorMaterial;
            factoryBound = factoryLayer;
        }

        static byte[] ModelledMask(string scene, int side)
        {
            var mask = new byte[side * side];
            var asset = Resources.Load<TextAsset>(MaskResourceFor(scene));
            if (!asset) return mask;
            var rows = asset.text.Replace("\r", "").Split('\n');
            for (int z = 0; z < side && z < rows.Length; z++)
                for (int x = 0; x < side && x < rows[z].Length; x++)
                    mask[z * side + x] = rows[z][x] switch
                    {
                        '#' => (byte)(MaskSolid | MaskNoBomb | MaskNoTarget),
                        'b' => (byte)(MaskNoBomb | MaskNoTarget),
                        _ => 0,
                    };
            return mask;
        }
        string ArenaName => SceneArenaNames.TryGetValue(ArenaScene, out var name) ? name : ArenaScene;
        int lastArena = -1;
        int botGridArena = -1;
        [Tooltip("Always this arena (0 Boya Fabrikası, 1 Buz Gölü, 2 Lale Bahçesi, 3 Grafiti Parkı: the scenes in mapScenes order), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        /// <summary>Host, before a round: another arena than last time.</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        // cell mask bits: solid (no paint, not counted), no bomb lands, no bot target
        const byte MaskSolid = 1, MaskNoBomb = 2, MaskNoTarget = 4;

        byte[] cellMask;
        string maskScene;
        int paintableCells;

        byte[] Mask
        {
            get
            {
                string scene = ArenaScene;
                if (cellMask != null && maskScene == scene) return cellMask;
                maskScene = scene;
                cellMask = ModelledMask(scene, Side);
                paintableCells = 0;
                for (int i = 0; i < CellCount; i++)
                    if ((cellMask[i] & MaskSolid) == 0) paintableCells++;
                return cellMask;
            }
        }

        /// <summary>This cell is under something solid: it takes no paint and does not count.</summary>
        bool CellBlocked(int index) => (Mask[index] & MaskSolid) != 0;

        /// <summary>No bomb lands on this cell.</summary>
        bool NoBombAt(int index) => (Mask[index] & MaskNoBomb) != 0;

        /// <summary>No bot plans a drive to this cell.</summary>
        bool NoTargetAt(int index) => (Mask[index] & MaskNoTarget) != 0;

        int PaintableCells
        {
            get
            {
                _ = Mask;
                return paintableCells;
            }
        }

        /// <summary>The starts: a ring at 0.62 of the half side (each scene is modelled with it clear), turned on past any solid cell.</summary>
        Pose SpawnPose(int rank, int count)
        {
            float radius = Half * 0.62f;
            float angle = 22.5f + rank * 360f / Mathf.Max(1, count);
            Vector3 offset = Vector3.zero;
            for (int step = 0; step < 36; step++, angle += 10f)
            {
                offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
                int cell = CellAt(center + offset);
                if (cell >= 0 && !CellBlocked(cell)) break;
            }
            return new Pose(center + offset + Vector3.up * 0.6f, ArenaKit.Flat(-offset));
        }
    }
}
