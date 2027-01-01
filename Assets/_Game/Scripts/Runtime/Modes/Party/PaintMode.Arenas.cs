using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The paint war's arenas: each comes from its recipe (ArtSource/Maps/_build/PartyPaint.py), built to the mask of its floor</summary>
    public partial class PaintMode
    {
        static readonly (string mask, string map)[] Places = { ("Factory", "paint_works"), ("IceLake", "paint_lake"), ("Tulip", "paint_garden"), ("Graffiti", "paint_yard") };
        int Arenas => Places.Length;
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.paint." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => Places[Arena].mask;
        /// <summary>An arena's floor is always this many cells a side (3 m cells, 120 m)</summary>
        public const int ModelledCells = 40;
        /// <summary>
        /// An arena's cells under something solid, Resources/PaintMaps/Paint&lt;Name&gt;Mask.txt; what stands on the floor is built to it:
        /// one line per row (z), '.' paint, '#' solid, 'b' paint but no bomb or bot target.
        /// </summary>
        public static string MaskResourceFor(string arena) => "PaintMaps/Paint" + arena + "Mask";

        // the sheet the paint is drawn on, just over the floor
        Renderer layer;
        Mesh sheet;
        const float LayerHeight = 0.035f;

        void LoadPlace()
        {
            PartyMap.Load(Places[Arena].map, root, center);
            var go = new GameObject("PaintLayer");
            go.transform.SetParent(root, false);
            go.transform.position = center + Vector3.up * LayerHeight;
            sheet = new Mesh
            {
                name = "PaintLayer",
                vertices = new[] { new Vector3(-Half, 0f, -Half), new Vector3(-Half, 0f, Half), new Vector3(Half, 0f, Half), new Vector3(Half, 0f, -Half) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            go.AddComponent<MeshFilter>().sharedMesh = sheet;
            layer = go.AddComponent<MeshRenderer>();
            layer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>The paint layer's look, one for every arena (Resources/PaintMaps/PaintLayer.mat, shader CarParty/Map Paint Floor: splattered edges)</summary>
        const string LayerMaterialResource = "PaintMaps/PaintLayer";
        static readonly int FloorSizeId = Shader.PropertyToID("_FloorSize"), MaskMapId = Shader.PropertyToID("_MaskMap");

        void BindLayer()
        {
            floorMaterial = new Material(Resources.Load<Material>(LayerMaterialResource)) { name = "PaintFloor" };
            floorMaterial.SetTexture("_BaseMap", texture);
            floorMaterial.SetTexture(MaskMapId, maskTexture);
            floorMaterial.SetFloat(FloorSizeId, Side * cellSize);
            layer.sharedMaterial = floorMaterial;
        }

        static byte[] ModelledMask(string arena, int side)
        {
            var mask = new byte[side * side];
            var asset = Resources.Load<TextAsset>(MaskResourceFor(arena));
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
        int lastArena = -1;
        int botGridArena = -1;
        [Tooltip("Always this arena (0 Boya Fabrikası, 1 Buz Gölü, 2 Lale Bahçesi, 3 Grafiti Parkı), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        /// <summary>Host, before a round: another arena than last time</summary>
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
        string maskArena;
        int paintableCells;

        byte[] Mask
        {
            get
            {
                string arena = ArenaName;
                if (cellMask != null && maskArena == arena) return cellMask;
                maskArena = arena;
                cellMask = ModelledMask(arena, Side);
                paintableCells = 0;
                for (int i = 0; i < CellCount; i++)
                    if ((cellMask[i] & MaskSolid) == 0) paintableCells++;
                return cellMask;
            }
        }

        bool CellBlocked(int index) => (Mask[index] & MaskSolid) != 0;

        bool NoBombAt(int index) => (Mask[index] & MaskNoBomb) != 0;

        bool NoTargetAt(int index) => (Mask[index] & MaskNoTarget) != 0;

        int PaintableCells
        {
            get
            {
                _ = Mask;
                return paintableCells;
            }
        }

        /// <summary>The starts: a ring at 0.62 of the half side (each map is built with it clear), turned on past any solid cell</summary>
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
