# The Kristal Magara hooks in the shared spleef files, as exact text edits. Every edit must find its text exactly once or
# the script stops without writing anything.
#   python ArtSource/Maps/_build/SpleefCrystal_integrate.py <project root>
# SpleefMode.Arenas.cs (the arena list, CellArt, BuildScenery...) is not touched: all four new arenas change those same
# lines, so whoever merges them edits it by hand.
import os, sys

HOOKS = {
    "Assets/_Game/Scripts/Runtime/Modes/Party/SpleefMode.cs": [
        # Text and hint
        ('public override string Instructions => ArenaName + ": Geçtiğin',
         'public override string Instructions => TwoFloors ? CrystalInstructions : ArenaName + ": Geçtiğin'),
        ('player.IsInWorld ? "Hep hareket et:',
         'CrystalAtLowerFloor(player.transform.position) && player.IsInWorld ? CrystalLowerHint : player.IsInWorld ? "Hep hareket et:'),
        # Both floors' cells in one array, one view
        ('cellObjects = new GameObject[CellCount];', 'cellObjects = new GameObject[TotalCells];'),
        ('floorView = new SpleefFloorView(cellObjects);',
         'floorView = new SpleefFloorView(cellObjects, CellCount, TwoFloors ? ArenaKit.Lit(CrystalA) : null);'),
        # Index <-> place, per floor
        ('''        public Vector3 CellCenter(int index)
        {
''', '''        public Vector3 CellCenter(int index)
        {
            if (TwoFloors && index >= CellCount) return CrystalLowerCellCenter(index);
'''),
        ('''        public int CellAt(Vector3 position)
        {
''', '''        public int CellAt(Vector3 position)
        {
            if (CrystalAtLowerFloor(position)) return CrystalLowerCellAt(position);
'''),
        # Clients: the floor's width from the replicated count
        ('''            if (current && net.CellCount > 0 && net.CellCount != CellCount)
            {
                int side = Mathf.RoundToInt(Mathf.Sqrt(net.CellCount));
                if (side >= 9 && side * side == net.CellCount) SetArenaSide(side);
            }
            bool mine = current && net.CellCount == CellCount;
''', '''            if (current && net.CellCount > 0 && net.CellCount != TotalCells)
            {
                int side = SideForCells(net.CellCount);
                if (side >= 9) SetArenaSide(side);
            }
            bool mine = current && net.CellCount == TotalCells;
'''),
        # Host: a round
        ('''            net.ResetCells(CellCount);
''', '''            CrystalBeginRound();
            net.ResetCells(TotalCells);
'''),
        ('if (Fell(p, center.y - fallDepth))', 'if (Fell(p, KillPlaneY))'),
        ('else if (cell >= 0 && now - standingSince[p] > campTime)', 'else if (cell >= 0 && now - standingSince[p] > CampTimeAt(cell))'),
        ('''            expiredCells.Clear();
''', '''            CrystalCloseLowerRings(now);

            expiredCells.Clear();
'''),
        ('double deadline = now + (warning > 0f ? warning : CrumbleTimeNow);', 'double deadline = now + (warning > 0f ? warning : CrumbleTimeAt(index));'),
        # Bots
        ('''            if (here < 0) return BotGoal.DriveTo(center, 8f);
''', '''            if (CrystalAtLowerFloor(bot.transform.position)) return CrystalLowerBotGoal(bot, here, net);
            if (here < 0) return BotGoal.DriveTo(center, 8f);
'''),
    ],
    "Assets/_Game/Scripts/Runtime/Modes/Party/SpleefFloorView.cs": [
        ('''        public SpleefFloorView(GameObject[] floor)
        {
            cells = floor;
''', '''        // upperCells: how many of the cells are the (square) upper floor the closing rings are counted on; the others
        // (Kristal Magara's lower floor) only show what the replicated list says. pieces: the broken pieces' and the
        // launcher hole's material, when the cell's own (the palette) would not do on a plain cube.
        public SpleefFloorView(GameObject[] floor, int upperCells = -1, Material pieces = null)
        {
            cells = floor;
            ringCells = upperCells >= 0 ? upperCells : floor.Length;
            pieceMaterial = pieces;
'''),
        ('''        double nextCrack, nextFall;
''', '''        double nextCrack, nextFall;
        readonly int ringCells;
        readonly Material pieceMaterial;
'''),
        ('materials[i] = look ? look.sharedMaterial : null;', 'materials[i] = pieceMaterial ? pieceMaterial : look ? look.sharedMaterial : null;'),
        ('int side = Mathf.RoundToInt(Mathf.Sqrt(cells.Length));', 'int side = Mathf.RoundToInt(Mathf.Sqrt(ringCells));'),
        ('bool preview = previewRing >= 0 && Mathf.Min(', 'bool preview = previewRing >= 0 && i < ringCells && Mathf.Min('),
    ],
    "Assets/_Game/Tests/PlayMode/SpleefModeTests.cs": [
        # Every other arena carves cells away (these tests expect a whole square): the crystal cave's upper floor is whole.
        ('''            gm.SelectMode(gm.Modes.ToList().FindIndex(m => m is SpleefMode));
''', '''            gm.SelectMode(gm.Modes.ToList().FindIndex(m => m is SpleefMode));
            SetField(gm.Modes.First(m => m is SpleefMode), "onlyArena", 0);
'''),
        ('Assert.AreEqual(169, Net.CellCount);', 'Assert.AreEqual(169 + 81, Net.CellCount, "the upper floor, then the lower floor");'),
    ],
}

ROOT = sys.argv[1] if len(sys.argv) > 1 else os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
out = {}
for rel, edits in HOOKS.items():
    path = os.path.join(ROOT, rel)
    with open(path, encoding="utf-8", newline="") as f:
        text = f.read()
    eol = "\r\n" if "\r\n" in text else "\n"
    for old, new in edits:
        old, new = old.replace("\n", eol), new.replace("\n", eol)
        n = text.count(old)
        if n != 1:
            sys.exit("%s: %d matches for: %s" % (rel, n, old[:70]))
        text = text.replace(old, new)
    out[path] = text
for path, text in out.items():
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(text)
print("hooks in:", len(out), "files")
