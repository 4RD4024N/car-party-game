using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The labyrinth's four looks, each with its own kind of maze (grown from the round's seed): the hedge garden in grey
    /// fog (the classic generator), the giant corn field at golden hour (long corridors, crop-circle clearings,
    /// LabyrinthMode.MazeCornField.cs), the sandstone temple underground (rooms and sliding stone doors,
    /// LabyrinthMode.MazeTempleDoor.cs) and the grand library at night (one-way pivot bookcases, low walls,
    /// LabyrinthMode.MazeLibrary.cs). Props stand in the same template cells of all eight regions, so the race stays fair.
    /// </summary>
    public partial class LabyrinthMode
    {
        const int Arenas = 4;
        const int GardenArena = 0, CornArena = 1, TempleArena = 2;
        static readonly string[] ArenaNames = { "Çit Labirenti", "Mısır Tarlası", "Antik Tapınak", "Dev Kütüphane" };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this look (0 garden, 1 corn field, 2 temple, 3 library), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        /// <summary>Host, before a round: another look than last time.</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        string WallArt => Arena switch { CornArena => "MazeCornWall", TempleArena => "MazeTempleWall", LibraryArena => "MazeLibraryWall", _ => "MazeWall" };
        string BlockArt => Arena switch { CornArena => "MazeCornBlock", TempleArena => "MazeTempleBlock", LibraryArena => "MazeLibraryBlock", _ => "MazeBlock" };
        string FloorArt => Arena switch { CornArena => "MazeCornFloor", TempleArena => "MazeTempleFloor", LibraryArena => "MazeLibraryFloor", _ => "MazeFloor" };

        Color ThemeWallColor => Arena switch
        {
            CornArena => new Color(0.31f, 0.48f, 0.27f),
            TempleArena => new Color(0.85f, 0.82f, 0.75f),
            LibraryArena => MazeLibraryWallColor,
            _ => WallColor,
        };

        Color ThemeFloorColor => Arena switch
        {
            CornArena => new Color(0.55f, 0.5f, 0.42f),
            TempleArena => new Color(0.71f, 0.68f, 0.6f),
            LibraryArena => MazeLibraryFloorColor,
            _ => FloorColor,
        };

        (Color colour, float start, float end) ThemeFog => Arena switch
        {
            CornArena => (new Color(0.86f, 0.74f, 0.52f), fogStart + 2f, fogEnd + 4f),
            TempleArena => (new Color(0.16f, 0.11f, 0.07f), fogStart - 1f, fogEnd - 2f),
            LibraryArena => MazeLibraryFog,
            _ => (fogColor, fogStart, fogEnd),
        };

        // Props in some of the template's dead ends (not on the way out), the same cells in every region; and the
        // look's light.
        void ThemeDecor()
        {
            if (Arena == LibraryArena && templateLinks != null) { BuildMazeLibrary(); return; }
            if (Arena == CornArena && templateLinks != null) { CornFieldDecor(); return; }
            if (Arena == GardenArena || templateLinks == null) return;
            if (MazeTempleDoorDecor()) return;
            // The old temple's dressing: only for a maze size the chambers do not fit.
            var onPath = new HashSet<Vector2Int>(templatePath ?? new List<Vector2Int>());
            var deadEnds = templateLinks.Where(kv => kv.Value.Count == 1 && !onPath.Contains(kv.Key) && kv.Key.x >= 2)
                .Select(kv => kv.Key).OrderBy(c => c.x * 97 + c.y).ToList();
            for (int k = 0; k < deadEnds.Count; k += 2)
            {
                var cell = deadEnds[k];
                // Pushed toward the closed end, away from the cell it opens to.
                var open = templateLinks[cell][0] - cell;
                for (int region = 0; region < Regions; region++)
                {
                    var g = MapCell(cell, region);
                    Vector3 world = CellWorld(g);
                    var openWorld = CellWorld(MapCell(cell + open, region)) - world;
                    Vector3 back = -openWorld.normalized * (cellSize * 0.22f);
                    var facing = Quaternion.LookRotation(openWorld.sqrMagnitude > 0.01f ? openWorld.normalized : Vector3.forward);
                    if (k % 4 == 0)
                        ArenaKit.Box(wallRoot, "Statue", world + back + Vector3.up * 2f, new Vector3(2f, 4f, 2f), new Color(0.27f, 0.27f, 0.29f),
                            facing, art: "MazeTempleStatue");
                    else
                        ArenaKit.Box(wallRoot, "Urn", world + back + Vector3.up * 0.8f, new Vector3(1.2f, 1.6f, 1.2f), new Color(0.77f, 0.42f, 0.27f),
                            facing, art: "MazeTempleUrn");
                }
            }

            var air = new GameObject("Atmosphere");
            air.transform.SetParent(wallRoot, false);
            air.transform.position = center;
            var fog = ThemeFog.colour;
            air.AddComponent<DriftAtmosphere>().Within(HalfSpan * 2.5f).ClearToSky()
                .Configure(new Vector3(70f, 20f, 0f), new Color(1f, 0.72f, 0.45f), 0.55f, fog, 0.002f, fog,
                    new Color(0.3f, 0.22f, 0.16f), new Color(0.55f, 0.36f, 0.2f), new Color(0.2f, 0.14f, 0.1f), 1f);
        }
    }
}
