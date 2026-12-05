using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The paint war's arenas: this round's comes from the map choice, the same on every machine; each masks cells out of the paint.</summary>
    public partial class PaintMode
    {
        const int CodeArenas = 4;
        const int StudioArena = 0, HoliArena = 1, ComicArena = 2, TileArena = 3;
        static readonly string[] ArenaNames = { "Ressam Atölyesi", "Holi Festivali", PaintComicArena.DisplayName, PaintTileArena.MapName };
        /// <summary>Modelled arenas: each of mapScenes is one more arena after the coded ones, its floor built onto the scene. Name by scene.</summary>
        static readonly System.Collections.Generic.Dictionary<string, string> SceneArenaNames = new()
        {
            ["Map_Paint_Factory"] = "Boya Fabrikası",
            ["Map_Paint_IceLake"] = "Buz Gölü",
        };
        int Arenas => CodeArenas + MapSceneCount;
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        /// <summary>This round's arena is a modelled scene (one of mapScenes) rather than one built in code.</summary>
        bool Modelled => Arena >= CodeArenas;
        string ModelledScene => MapSceneAt(Arena - CodeArenas);
        protected override bool BuildsOverSceneFor(int choice) => Mathf.Abs(choice) % Arenas >= CodeArenas;
        protected override int SceneIndexFor(int choice) => Mathf.Max(0, Mathf.Abs(choice) % Arenas - CodeArenas);
        /// <summary>A modelled arena's floor is always this many cells a side: its scene is modelled to fit (3 m cells, 120 m).</summary>
        public const int ModelledCells = 40;
        public const int FactoryCells = ModelledCells;
        /// <summary>
        /// A modelled arena's cells under something solid, written by its Blender script to Resources/PaintMaps/Paint&lt;Name&gt;Mask.txt for scene Map_Paint_&lt;Name&gt;:
        /// one line per row (z), '.' paint, '#' solid, 'b' paint but no bomb or bot target.
        /// </summary>
        public static string MaskResourceFor(string scene) => "PaintMaps/Paint" + scene.Replace("Map_Paint_", "") + "Mask";

        [Tooltip("A modelled arena's paint layer (PAINT_ mesh, UVs across the 120 m floor), set by the loaded scene's map links.")]
        [SerializeField] Renderer factoryLayer;
        Renderer factoryBound;

        // the layer's own material (see-through lit, made with the scene) carries this round's paint texture
        void BindFactoryLayer()
        {
            if (!factoryLayer || !texture) return;
            if (floorMaterial) Destroy(floorMaterial);
            floorMaterial = new Material(factoryLayer.sharedMaterial) { name = "PaintFloor" };
            floorMaterial.SetTexture("_BaseMap", texture);
            floorMaterial.SetTexture("_MainTex", texture);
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
        string ArenaName => !Modelled ? ArenaNames[Arena] : SceneArenaNames.TryGetValue(ModelledScene, out var name) ? name : ModelledScene;
        bool Holi => Arena == HoliArena;
        int lastArena = -1;
        int botGridArena = -1;
        [Tooltip("Always this arena (0 Ressam Atölyesi, 1 Holi Festivali, 2 Çizgi Roman, 3 Çini Avlusu, 4+ the modelled scenes in mapScenes order), to try one out; -1: another each time.")]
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

        PaintComicArena comic;
        PaintTileArena tile;
        int comicSide;

        PaintComicArena Comic
        {
            get
            {
                if (Arena != ComicArena) return null;
                if (comic == null || comicSide != SideX)
                {
                    comic = new PaintComicArena(center, SideX, cellSize);
                    comicSide = SideX;
                }
                return comic;
            }
        }

        PaintTileArena Tile
        {
            get
            {
                if (Arena != TileArena) return null;
                if (tile == null || tile.Side != SideX) tile = new PaintTileArena(center, SideX, cellSize);
                return tile;
            }
        }

        // cell mask bits: solid (no paint, not counted), no bomb lands, no bot target
        const byte MaskSolid = PaintStudioArena.Solid, MaskNoBomb = PaintStudioArena.NoBomb, MaskNoTarget = PaintStudioArena.NoTarget;

        byte[] cellMask;
        int maskArena = -1, maskX = -1, maskZ = -1, paintableCells;

        byte[] Mask
        {
            get
            {
                if (maskArena == Arena && maskX == SideX && maskZ == SideZ) return cellMask;
                maskArena = Arena;
                maskX = SideX;
                maskZ = SideZ;
                cellMask = MakeMask();
                paintableCells = 0;
                for (int i = 0; i < CellCount; i++)
                    if ((cellMask[i] & MaskSolid) == 0) paintableCells++;
                return cellMask;
            }
        }

        byte[] MakeMask()
        {
            if (Arena == StudioArena)
            {
                var studio = PaintStudioArena.Mask(SideX, cellSize);
                for (int i = 0; i < studio.Length; i++)
                    if ((studio[i] & MaskSolid) != 0) studio[i] |= MaskNoTarget;
                return studio;
            }
            if (Modelled) return ModelledMask(ModelledScene, SideX);
            var mask = new byte[CellCount];
            for (int z = 0; z < SideZ; z++)
            for (int x = 0; x < SideX; x++)
            {
                int i = z * SideX + x;
                switch (Arena)
                {
                    case HoliArena:
                        if (PaintHoliArena.Blocked(x, z, SideX, SideZ)) mask[i] = MaskSolid | MaskNoBomb | MaskNoTarget;
                        break;
                    case ComicArena:
                        if (Comic.IsGutter(i)) mask[i] = MaskSolid | MaskNoTarget;
                        if (!Comic.IsBombSpot(i)) mask[i] |= MaskNoBomb;
                        break;
                    default:
                        if (!Tile.Paintable(i)) mask[i] = MaskSolid;
                        if (!Tile.GoodSpot(i)) mask[i] |= MaskNoBomb | MaskNoTarget;
                        break;
                }
            }
            return mask;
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

        // the courtyard draws its own texels (see DrawCell)
        Color32 BareColor(int x, int z) => Arena switch
        {
            StudioArena => PaintStudioArena.BareCell(x, z, SideX),
            HoliArena => PaintHoliArena.Bare(x, z, SideX, SideZ),
            ComicArena => Comic.BareColor(x, z),
            _ => default,
        };
    }
}
