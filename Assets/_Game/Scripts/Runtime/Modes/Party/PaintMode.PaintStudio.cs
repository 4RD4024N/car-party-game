using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The paint war's arenas: this round's comes from the map choice, the same on every machine; each masks cells out of the paint.</summary>
    public partial class PaintMode
    {
        const int Arenas = 4;
        const int StudioArena = 0, HoliArena = 1, ComicArena = 2, TileArena = 3;
        static readonly string[] ArenaNames = { "Ressam Atölyesi", "Holi Festivali", PaintComicArena.DisplayName, PaintTileArena.MapName };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        bool Holi => Arena == HoliArena;
        int lastArena = -1;
        int botGridArena = -1;
        [Tooltip("Always this arena (0 Ressam Atölyesi, 1 Holi Festivali, 2 Çizgi Roman, 3 Çini Avlusu), to try one out; -1: another each time.")]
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
