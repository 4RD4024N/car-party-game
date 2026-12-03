using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using CarParty.Localization;

namespace CarParty.Modes
{
    /// <summary>
    /// The paint war: a floor of cells (see the arenas in PaintMode.PaintStudio.cs), every car painting the cells it drives over in its own colour (each
    /// player a different one for the round, the car painted to match). Paint goes over anyone's paint. Paint bombs turn
    /// up now and then, mostly in the leader's paint, and twice as often in the last seconds; the car that drives through
    /// one splashes a big round patch in its colour. When the time is up the most floor in your colour wins.
    /// With the host's team paint (<see cref="MatchRules.PaintTeams"/>) it is Kırmızı against Mavi: two paints, the
    /// team with more floor wins, every player of it.
    /// <para>
    /// The floor is <see cref="PartyModeNet"/> cells, the host's (0 bare, 1-8 a paint, <see cref="BombBit"/> for a bomb
    /// lying there); every machine draws it as one texture.
    /// </para>
    /// </summary>
    public partial class PaintMode : GameMode
    {
        [Header("Floor")]
        [Tooltip("The middle of every arena but the Çini Avlusu, which has its own place.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("center")] Vector3 floorCenter = new(-1400f, 300f, -1400f);
        [Tooltip("Cells a side for the biggest rooms; smaller rooms paint a smaller floor.")]
        [SerializeField, Min(16)] int cellsPerSide = 48;
        [SerializeField] float cellSize = 3f;

        [Header("Rules")]
        [Tooltip("The cells painted round a car: those with their middles this close to it (m).")]
        [SerializeField] float brush = 2.6f;
        [SerializeField] float bombEvery = 7f;
        [SerializeField] int maxBombs = 3;
        [Tooltip("A bomb's splash, in cells round it.")]
        [SerializeField] int bombRadius = 5;
        [Tooltip("The last seconds of a round: bombs come twice as often, one more of them at a time.")]
        [SerializeField] float finaleSeconds = 20f;
        [SerializeField] float fallDepth = 8f;

        /// <summary>Cell byte: a paint bomb lies on it (the low four bits are the paint, 0 bare).</summary>
        public const byte BombBit = 0x80;
        const byte PaintMask = 0x0F;
        const int TexelsPerCell = 4;

        // The floor's cells along X and Z: a square but for the Holi festival's long street.
        int activeX, activeZ;
        int SideX => activeX > 0 ? activeX : cellsPerSide;
        int SideZ => activeZ > 0 ? activeZ : cellsPerSide;
        int CellCount => SideX * SideZ;
        float HalfX => SideX * cellSize * 0.5f;
        float HalfZ => SideZ * cellSize * 0.5f;
        Vector3 center => Arena == TileArena ? PaintTileArena.Centre : floorCenter;

        // Host
        readonly Dictionary<NetworkPlayer, int> paintOf = new();
        readonly int[] counts = new int[9];
        readonly List<int> bombs = new();
        float nextBombAt, countRefreshAt;
        bool playing;
        // Host, in team paint: this round's Kırmızı (paint 1) and everyone in it; the rest are Mavi (paint 2). Null:
        // everyone for themselves.
        HashSet<NetworkPlayer> red;
        const int RedPaint = 1, BluePaint = 2;

        bool TeamPlay => red != null;
        public override bool PlaysInTeams => TeamPlay;

        // Each one's floor (in team paint the floor is the team's, so nobody's own).
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            if (paintOf.Values.Distinct().Count() <= 2 && paintOf.Count > 2) yield break;
            foreach (var (p, paint) in paintOf)
                if (p) yield return ("feat.paint.area", "featunit.paint.area", p, Percent(counts[paint]));
        }

        // Every machine: the floor as drawn.
        Transform root;
        Texture2D texture;
        Material floorMaterial;
        Color32[] texels;
        float[] grain;
        byte[] shown;
        // A bomb on its way down and then waiting on the floor: the bomb, its parachute (gone on landing), the target
        // ring on the floor under it, and when it came into view.
        sealed class BombView
        {
            public GameObject root, bomb, chute, target;
            public Material material, targetMaterial, shell;
            public float shownAt, landedAt = -1f;
        }

        readonly Dictionary<int, BombView> bombViews = new();
        // Host: when each bomb is down on the floor (no taking it before).
        readonly Dictionary<int, float> bombLandsAt = new();

        /// <summary>A bomb's drop: from this high above its spot, under a parachute, over this many seconds.</summary>
        const float BombFallHeight = 24f, BombFallTime = 3.2f, BombHover = 1.6f;
        readonly int[] shownCounts = new int[9];

        public Vector3 Center => center;

        public override string DisplayName => Loc.T("mode.paint.name");
        public override string Instructions => GameManager.Instance && GameManager.Instance.Rules.PaintTeams && !GameManager.Instance.IsFinalRound
            ? Loc.T("mode.paint.rules.teams")
            : Loc.T("mode.paint.rules");
        public override bool IsRoundOver => TimeRemaining <= 0f;

        int Percent(int cells) => PaintableCells > 0 ? Mathf.RoundToInt(cells * 100f / PaintableCells) : 0;

        public override ScreenGrade Grade => MapShown && Holi ? PaintHoliArena.Grade : base.Grade;

        // The bots' map of the arena: the long street reaches past the start spots.
        public override Bounds BotArea => Holi
            ? new Bounds(center, new Vector3(HalfX * 2f + 4f, 24f, HalfZ * 2f + 4f))
            : base.BotArea;

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildFloor();

        // The floor's cells for this many players.
        void FloorCellsFor(int players, out int cellsX, out int cellsZ)
        {
            if (Holi)
            {
                PaintHoliArena.SizeFor(players, out cellsX, out cellsZ);
                return;
            }
            cellsX = cellsZ = Mathf.Min(players <= 2 ? 32 : players <= 4 ? 40 : cellsPerSide, cellsPerSide);
        }

        public override void PrepareRound()
        {
            int count = NetworkPlayer.All.Count(p => p);
            FloorCellsFor(count, out int cellsX, out int cellsZ);
            SetCells(cellsX, cellsZ);
            // The arenas share a centre and a size: the bots' grid of the last one would pass for this one's.
            if (botGridArena != Arena) BotGrid.Clear();
            botGridArena = Arena;
            var gm = GameManager.Instance;
            red = gm && gm.Rules.PaintTeams && !gm.IsFinalRound && count >= 2
                ? Teams.FirstTeam(NetworkPlayer.All, gm.Rules.PaintRedCount(count)) : null;
        }

        void SetCells(int cellsX, int cellsZ)
        {
            if (SideX == cellsX && SideZ == cellsZ) return;
            bool rebuild = MapShown;
            if (rebuild) ClearMap();
            activeX = cellsX;
            activeZ = cellsZ;
            if (rebuild) BuildFloor();
        }

        // ================= The floor (every machine) =================

        public Vector3 CellCenter(int index)
        {
            int x = index % SideX, z = index / SideX;
            return center + new Vector3((x + 0.5f) * cellSize - HalfX, 0f, (z + 0.5f) * cellSize - HalfZ);
        }

        public int CellAt(Vector3 position)
        {
            Vector3 local = position - center;
            int x = Mathf.FloorToInt((local.x + HalfX) / cellSize), z = Mathf.FloorToInt((local.z + HalfZ) / cellSize);
            if (x < 0 || z < 0 || x >= SideX || z >= SideZ) return -1;
            return z * SideX + x;
        }

        /// <summary>The colour of paint <paramref name="paint"/> (1-8).</summary>
        public static Color PaintColor(int paint) => NetworkPlayer.SlotColors[(Mathf.Max(1, paint) - 1) % NetworkPlayer.SlotColors.Length];

        void BuildFloor()
        {
            // Coming from an arena of another shape (or a client without the host's cell count yet): this one's own.
            bool fits = Holi ? PaintHoliArena.IsSize(SideX, SideZ) : SideX == SideZ;
            if (!fits) FloorCellsFor(NetworkPlayer.All.Count(p => p), out activeX, out activeZ);
            root = ArenaKit.Root("PaintArena");
            // The courtyard's octagon is the paint layer's mesh, so it goes up first.
            var courtyard = Tile;
            if (courtyard != null) courtyard.Build(root);

            // The painted floor: one mesh, one texture, a few texels a cell.
            int sizeX = SideX * TexelsPerCell, sizeZ = SideZ * TexelsPerCell;
            texture = new Texture2D(sizeX, sizeZ, TextureFormat.RGBA32, false) { name = "PaintFloor", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texels = new Color32[sizeX * sizeZ];
            grain = new float[sizeX * sizeZ];
            var random = new System.Random(4021);
            for (int i = 0; i < grain.Length; i++) grain[i] = 0.9f + (float)random.NextDouble() * 0.1f;
            shown = new byte[CellCount];
            for (int i = 0; i < CellCount; i++) DrawCell(i, 0);
            texture.SetPixels32(texels);
            texture.Apply(false);
            floorMaterial = new Material(ArenaKit.Lit(Color.white)) { name = "PaintFloor" };
            floorMaterial.SetTexture("_BaseMap", texture);
            floorMaterial.SetTexture("_MainTex", texture);
            floorMaterial.SetFloat("_Smoothness", Arena == StudioArena ? 0.2f : 0.45f);
            var quad = new GameObject("PaintLayer");
            quad.transform.SetParent(root, false);
            quad.transform.position = center + Vector3.up * 0.02f;
            quad.AddComponent<MeshFilter>().sharedMesh = courtyard != null ? courtyard.FloorMesh : FloorQuad(HalfX, HalfZ);
            var renderer = quad.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = floorMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            switch (Arena)
            {
                case HoliArena:
                    PaintHoliArena.Build(root, center, SideX, SideZ, cellSize);
                    break;
                case ComicArena:
                    float span = HalfX * 2f;
                    ArenaKit.Box(root, "Floor", center - Vector3.up * 0.5f, new Vector3(span + 2f, 1f, span + 2f), new Color(0.78f, 0.8f, 0.84f));
                    Comic.Build(root);
                    break;
                case TileArena:
                    break; // built above
                default:
                    PaintStudioArena.Build(root, center, HalfX);
                    break;
            }
        }

        static Mesh FloorQuad(float halfX, float halfZ)
        {
            var mesh = new Mesh { name = "PaintQuad" };
            mesh.SetVertices(new[] { new Vector3(-halfX, 0f, -halfZ), new Vector3(-halfX, 0f, halfZ), new Vector3(halfX, 0f, halfZ), new Vector3(halfX, 0f, -halfZ) });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.RecalculateBounds();
            return mesh;
        }

        void DrawCell(int index, byte value)
        {
            int paint = value & PaintMask;
            int x = index % SideX, z = index / SideX, size = SideX * TexelsPerCell;
            Color32 color = paint > 0 ? (Color32)PaintColor(paint) : BareColor(x, z);
            var tiled = paint == 0 ? Tile : null; // the courtyard's bare floor is drawn texel by texel
            for (int ty = 0; ty < TexelsPerCell; ty++)
            for (int tx = 0; tx < TexelsPerCell; tx++)
            {
                int t = (z * TexelsPerCell + ty) * size + x * TexelsPerCell + tx;
                float g = paint > 0 ? grain[t] : 1f;
                Color32 texel = tiled != null ? tiled.BareTexel(x, z, tx, ty) : color;
                texels[t] = new Color32((byte)(texel.r * g), (byte)(texel.g * g), (byte)(texel.b * g), 255);
            }
        }

        protected override void ClearMap()
        {
            foreach (var view in bombViews.Values) DestroyView(view);
            bombViews.Clear();
            if (root)
            {
                root.gameObject.SetActive(false); // a map's light goes back now, before a rebuild for another floor size takes it
                Destroy(root.gameObject);
            }
            comic = null;
            tile = null;
            if (texture) Destroy(texture);
            if (floorMaterial) Destroy(floorMaterial);
            root = null;
            texture = null;
            floorMaterial = null;
            shown = null;
        }

        void Update()
        {
            if (shown == null) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool current = net && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            // The host sizes the floor before the round; clients follow its cell count.
            if (current && net.CellCount > 0 && net.CellCount != CellCount)
            {
                if (Holi)
                {
                    if (PaintHoliArena.SizeFromCount(net.CellCount, out int cellsX, out int cellsZ)) SetCells(cellsX, cellsZ);
                    return;
                }
                int side = Mathf.RoundToInt(Mathf.Sqrt(net.CellCount));
                if (side >= 16 && side * side == net.CellCount) SetCells(side, side);
                return;
            }
            bool mine = current && net.CellCount == CellCount;
            bool dirty = false;
            System.Array.Clear(shownCounts, 0, shownCounts.Length);
            for (int i = 0; i < CellCount; i++)
            {
                byte value = mine ? net.Cell(i) : (byte)0;
                shownCounts[value & PaintMask]++;
                byte old = shown[i];
                if (value == old) continue;
                shown[i] = value;
                if ((value & PaintMask) != (old & PaintMask))
                {
                    DrawCell(i, value);
                    dirty = true;
                }
                if ((value & BombBit) != 0 && (old & BombBit) == 0) ShowBomb(i);
                else if ((value & BombBit) == 0 && (old & BombBit) != 0) HideBomb(i);
            }
            if (dirty)
            {
                texture.SetPixels32(texels);
                texture.Apply(false);
            }
            // The bombs drift down under their parachutes, then bob and shimmer through every paint.
            float time = Time.time;
            foreach (var (index, view) in bombViews) AnimateBomb(index, view, time);
        }

        void AnimateBomb(int index, BombView view, float time)
        {
            if (!view.root) return;
            // Whose paint it will be is anyone's: its band steps through the paints - each held a moment, a quick blend to
            // the next (eased) - rather than a rainbow sliding round without rest.
            float step = time * 1.4f + index * 0.37f;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 1f, step % 1f));
            var colour = Color.Lerp(PaintColor(1 + (int)step % 8), PaintColor(1 + ((int)step + 1) % 8), blend);
            ArenaKit.SetColor(view.material, colour);
            view.bomb.transform.Rotate(0f, 120f * Time.deltaTime, 0f, Space.World);
            Vector3 spot = CellCenter(index);
            float t = (time - view.shownAt) / BombFallTime;
            if (t < 1f)
            {
                // Falling: steady, slowing a touch near the floor, swaying under the canopy.
                float height = BombHover + (BombFallHeight - BombHover) * Mathf.Pow(1f - t, 1.15f);
                view.root.transform.SetPositionAndRotation(spot + Vector3.up * height,
                    Quaternion.Euler(Mathf.Sin(time * 1.7f + index) * 9f, 0f, Mathf.Cos(time * 1.3f + index) * 9f));
                // The target on the floor: tightening and firming up as the bomb comes down.
                if (view.target)
                {
                    view.target.transform.localScale = Vector3.one * Mathf.Lerp(7f, 3.2f, t) * (1f + 0.06f * Mathf.Sin(time * 8f));
                    ArenaKit.SetColor(view.targetMaterial, new Color(colour.r, colour.g, colour.b, Mathf.Lerp(0.25f, 0.85f, t)));
                }
                return;
            }
            if (view.landedAt < 0f)
            {
                view.landedAt = time;
                if (view.target) Destroy(view.target);
                if (view.targetMaterial) Destroy(view.targetMaterial);
                view.target = null;
                view.targetMaterial = null;
                CarParty.Fx.FxBursts.Dust(spot + Vector3.up * 0.2f, 4f, new Color(0.95f, 0.95f, 0.95f, 0.5f));
                CarParty.Audio.SoundBank.PlayAt(CarParty.Audio.SoundBank.MineDrop, spot, 0.6f);
            }
            // Landed: the parachute sags down and away, the bob grows in from still.
            float since = time - view.landedAt;
            if (view.chute)
            {
                float k = Mathf.Clamp01(since / 0.7f);
                view.chute.transform.localScale = new Vector3(1f + k * 0.4f, Mathf.Max(0.02f, 1f - k), 1f + k * 0.4f);
                view.chute.transform.localPosition = new Vector3(k * 1.2f, -k * 1.4f, 0f);
                if (k >= 1f)
                {
                    Destroy(view.chute);
                    view.chute = null;
                }
            }
            float bob = Mathf.Sin(time * 3f + index) * 0.35f * Mathf.Clamp01(since / 0.6f);
            view.root.transform.SetPositionAndRotation(spot + Vector3.up * (BombHover + bob),
                Quaternion.Slerp(view.root.transform.rotation, Quaternion.identity, Time.deltaTime * 6f));
        }

        void ShowBomb(int index)
        {
            HideBomb(index);
            var view = new BombView { shownAt = Time.time };
            view.root = new GameObject("PaintBomb");
            view.root.transform.SetParent(root, false);
            view.root.transform.position = CellCenter(index) + Vector3.up * BombFallHeight;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Bomb";
            go.transform.SetParent(view.root.transform, false);
            go.transform.localScale = Vector3.one * 2f;
            view.bomb = go;
            // A glossy cream shell (a paint grenade, not a ball of flat colour), a wide band round its middle in the
            // paint it will burst into, a dark neck and a lipped cap on top, and a short collar under it: layered from a
            // few shapes so it has a silhouette and edges that catch the light.
            var material = new Material(ArenaKit.Lit(Color.white)) { name = "PaintBomb" };
            material.SetFloat("_Smoothness", 0.7f);
            var shell = new Material(ArenaKit.Lit(new Color(0.9f, 0.88f, 0.83f))) { name = "PaintBombShell" };
            shell.SetFloat("_Smoothness", 0.62f);
            go.GetComponent<Renderer>().sharedMaterial = shell;
            view.shell = shell;
            var dark = ArenaKit.Lit(new Color(0.13f, 0.13f, 0.15f));
            BombPart(go.transform, PrimitiveType.Cylinder, "Band", new Vector3(0f, 0.02f, 0f), new Vector3(1.03f, 0.13f, 1.03f), material);
            BombPart(go.transform, PrimitiveType.Cylinder, "BandEdgeTop", new Vector3(0f, 0.155f, 0f), new Vector3(1.05f, 0.015f, 1.05f), dark);
            BombPart(go.transform, PrimitiveType.Cylinder, "BandEdgeLow", new Vector3(0f, -0.115f, 0f), new Vector3(1.05f, 0.015f, 1.05f), dark);
            BombPart(go.transform, PrimitiveType.Cylinder, "Neck", new Vector3(0f, 0.5f, 0f), new Vector3(0.24f, 0.07f, 0.24f), dark);
            BombPart(go.transform, PrimitiveType.Cylinder, "Cap", new Vector3(0f, 0.585f, 0f), new Vector3(0.32f, 0.035f, 0.32f), dark);
            BombPart(go.transform, PrimitiveType.Cube, "Lever", new Vector3(0.12f, 0.5f, 0f), new Vector3(0.05f, 0.13f, 0.09f), dark,
                Quaternion.Euler(0f, 0f, -18f));
            BombPart(go.transform, PrimitiveType.Cylinder, "Foot", new Vector3(0f, -0.49f, 0f), new Vector3(0.3f, 0.03f, 0.3f), dark);
            view.material = material;
            // On the Holi street it comes down as a cloud of powder, no parachute.
            if (Holi) PaintHoliArena.DressBomb(go.transform, material);
            else view.chute = Parachute(view.root.transform);
            view.target = Target(CellCenter(index), out view.targetMaterial);
            bombViews[index] = view;
        }

        static void BombPart(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material,
            Quaternion? rotation = null)
        {
            var part = GameObject.CreatePrimitive(type);
            DestroyImmediate(part.GetComponent<Collider>());
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.SetLocalPositionAndRotation(position, rotation ?? Quaternion.identity);
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        // A parachute over the bomb: a canopy of alternating white and red gores (flattened balls, the coloured panels
        // set a hair proud), a vent at its crown, a band round its skirt, and eight cords down to the bomb's cap.
        static GameObject Parachute(Transform bomb)
        {
            var chute = new GameObject("Parachute");
            chute.transform.SetParent(bomb, false);
            const float top = 4.2f, radius = 2.4f;
            var cloth = ArenaKit.Lit(new Color(0.93f, 0.92f, 0.88f));
            var red = ArenaKit.Lit(new Color(0.82f, 0.24f, 0.2f));
            var canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(canopy.GetComponent<Collider>());
            canopy.name = "Canopy";
            canopy.transform.SetParent(chute.transform, false);
            canopy.transform.localPosition = Vector3.up * top;
            canopy.transform.localScale = new Vector3(radius * 2f, 1.5f, radius * 2f);
            canopy.GetComponent<Renderer>().sharedMaterial = cloth;
            // The red gores: four slices of a slightly bigger dome, each crossing it to show as two panels about 22
            // degrees wide (eight in all, alternating with the white).
            for (int i = 0; i < 4; i++)
            {
                var gore = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(gore.GetComponent<Collider>());
                gore.name = "Gore";
                gore.transform.SetParent(chute.transform, false);
                gore.transform.SetLocalPositionAndRotation(Vector3.up * (top + 0.02f), Quaternion.Euler(0f, i * 45f, 0f));
                gore.transform.localScale = new Vector3(radius * 2.03f, 1.53f, radius * 1.5f);
                gore.GetComponent<Renderer>().sharedMaterial = red;
            }
            var vent = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(vent.GetComponent<Collider>());
            vent.name = "Vent";
            vent.transform.SetParent(chute.transform, false);
            vent.transform.localPosition = Vector3.up * (top + 0.74f);
            vent.transform.localScale = new Vector3(0.5f, 0.03f, 0.5f);
            vent.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(new Color(0.2f, 0.2f, 0.22f));
            var skirt = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(skirt.GetComponent<Collider>());
            skirt.name = "Band";
            skirt.transform.SetParent(chute.transform, false);
            skirt.transform.localPosition = Vector3.up * (top - 0.25f);
            skirt.transform.localScale = new Vector3(radius * 2.02f, 0.45f, radius * 2.02f);
            skirt.GetComponent<Renderer>().sharedMaterial = red;
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 0.25f;
                Vector3 rim = new Vector3(Mathf.Cos(a) * radius * 0.9f, top - 0.3f, Mathf.Sin(a) * radius * 0.9f), knot = Vector3.up * 1.05f;
                var cord = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                DestroyImmediate(cord.GetComponent<Collider>());
                cord.name = "Cord";
                cord.transform.SetParent(chute.transform, false);
                cord.transform.localPosition = (rim + knot) * 0.5f;
                cord.transform.localRotation = Quaternion.FromToRotation(Vector3.up, rim - knot);
                cord.transform.localScale = new Vector3(0.05f, (rim - knot).magnitude * 0.5f, 0.05f);
                cord.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(new Color(0.2f, 0.2f, 0.22f));
            }
            return chute;
        }

        // The ring on the floor where a bomb will land (the effects' shockwave ring, see-through, in the bomb's colour).
        GameObject Target(Vector3 spot, out Material material)
        {
            material = null;
            var library = CarParty.Fx.FxLibrary.Instance;
            var ring = library ? library.Get(CarParty.Fx.FxKind.Ring) : null;
            if (!ring) return null;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = "BombTarget";
            quad.transform.SetParent(root, false);
            quad.transform.SetPositionAndRotation(spot + Vector3.up * 0.06f, Quaternion.Euler(90f, 0f, 0f));
            material = ArenaKit.Fade(Color.white);
            material.SetTexture("_BaseMap", ring.GetTexture("_BaseMap"));
            var renderer = quad.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return quad;
        }

        void HideBomb(int index)
        {
            if (!bombViews.TryGetValue(index, out var view)) return;
            DestroyView(view);
            bombViews.Remove(index);
        }

        static void DestroyView(BombView view)
        {
            if (view.root) Destroy(view.root);
            if (view.target) Destroy(view.target);
            if (view.material) Destroy(view.material);
            if (view.shell) Destroy(view.shell);
            if (view.targetMaterial) Destroy(view.targetMaterial);
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int count = Mathf.Max(1, players.Count);
            int rank = Mathf.Max(0, players.FindIndex(p => p.Slot == slot));
            return Arena switch
            {
                HoliArena => PaintHoliArena.SpawnPose(center, SideX, SideZ, cellSize, rank, count),
                ComicArena => Comic.SpawnPose(rank, count),
                TileArena => Tile.SpawnPose(rank, count),
                _ => PaintStudioArena.SpawnPose(center, HalfX, rank, count),
            };
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            paintOf.Clear();
            System.Array.Clear(counts, 0, counts.Length);
            bombs.Clear();
            bombLandsAt.Clear();
            playing = false;
            int rank = 0;
            foreach (var p in players.Where(p => p).OrderBy(p => p.Slot))
            {
                int paint = TeamPlay ? red.Contains(p) ? RedPaint : BluePaint : rank % 8 + 1;
                paintOf[p] = paint;
                p.SetTeamColor(PaintColor(paint));
                if (TeamPlay) p.SetBadge(paint == RedPaint ? SumoMode.RedTeam : SumoMode.BlueTeam);
                rank++;
            }
            var net = PartyModeNet.Instance;
            if (net) net.ResetCells(CellCount);
            counts[0] = PaintableCells;
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            nextBombAt = Time.time + bombEvery * 0.6f;
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!playing || !net || net.CellCount != CellCount) return;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || p.TeleportPending || !paintOf.TryGetValue(p, out int paint)) continue;
                if (Fell(p, center.y - fallDepth))
                {
                    PlaceAtSpawn(p);
                    continue;
                }
                if (!p.Car || p.Car.GroundedWheelCount == 0) continue; // in the air: no paint
                Vector3 position = p.transform.position;
                PaintDisc(net, position, brush, paint);
                CollectBombs(net, p, position, paint);
            }
            if (Time.time >= nextBombAt)
            {
                bool finale = TimeRemaining <= finaleSeconds;
                nextBombAt = Time.time + bombEvery * (finale ? 0.5f : 1f);
                if (bombs.Count < maxBombs + (finale ? 1 : 0)) DropBomb(net);
            }
            if (Time.time >= countRefreshAt)
            {
                countRefreshAt = Time.time + 0.25f;
                foreach (var (p, paint) in paintOf)
                    if (p) p.SetModeValue(counts[paint]);
            }
        }

        void PaintDisc(PartyModeNet net, Vector3 point, float radius, int paint)
        {
            Vector3 local = point - center;
            int x0 = Mathf.FloorToInt((local.x - radius + HalfX) / cellSize), x1 = Mathf.FloorToInt((local.x + radius + HalfX) / cellSize);
            int z0 = Mathf.FloorToInt((local.z - radius + HalfZ) / cellSize), z1 = Mathf.FloorToInt((local.z + radius + HalfZ) / cellSize);
            float r2 = radius * radius;
            for (int z = Mathf.Max(0, z0); z <= Mathf.Min(SideZ - 1, z1); z++)
            for (int x = Mathf.Max(0, x0); x <= Mathf.Min(SideX - 1, x1); x++)
            {
                int i = z * SideX + x;
                if (CellBlocked(i)) continue;
                Vector3 d = CellCenter(i) - point;
                if (d.x * d.x + d.z * d.z > r2) continue;
                byte value = net.Cell(i);
                int old = value & PaintMask;
                if (old == paint) continue;
                counts[old]--;
                counts[paint]++;
                net.SetCell(i, (byte)((value & BombBit) | paint));
            }
        }

        void CollectBombs(PartyModeNet net, NetworkPlayer player, Vector3 position, int paint)
        {
            for (int n = bombs.Count - 1; n >= 0; n--)
            {
                int i = bombs[n];
                if (bombLandsAt.TryGetValue(i, out float lands) && Time.time < lands) continue; // still coming down
                // Taken by the body driving through it (its nose, its flank), not only by its middle.
                Vector3 at = CellCenter(i) + Vector3.up * 1.6f;
                if (player ? Blasts.BodyDistance(player, at) > 1.4f : Flat(at - position).sqrMagnitude > 3.2f * 3.2f) continue;
                bombs.RemoveAt(n);
                bombLandsAt.Remove(i);
                net.SetCell(i, (byte)(net.Cell(i) & PaintMask));
                PaintDisc(net, CellCenter(i), bombRadius * cellSize, paint);
                net.Splash(PartyModeNet.SplashPaint, CellCenter(i) + Vector3.up * 0.3f, bombRadius * cellSize, paint - 1);
            }
        }

        // A bomb somewhere in the floor's inner part, away from every car - and, of a few such spots, the one deepest in
        // the leader's paint: whoever is behind has something worth racing for, and a big lead never sits safe.
        void DropBomb(PartyModeNet net)
        {
            int leader = 0, most = 0;
            for (int paint = 1; paint < counts.Length; paint++)
                if (counts[paint] > most)
                {
                    most = counts[paint];
                    leader = paint;
                }
            int best = -1;
            float bestScore = float.MinValue;
            for (int tries = 0, found = 0; tries < 40 && found < 6; tries++)
            {
                int x = Random.Range(3, SideX - 3), z = Random.Range(3, SideZ - 3), i = z * SideX + x;
                if ((net.Cell(i) & BombBit) != 0 || NoBombAt(i)) continue;
                Vector3 at = CellCenter(i);
                if (Players.Any(p => p && p.IsInWorld && (p.transform.position - at).sqrMagnitude < 15f * 15f)) continue;
                found++;
                float score = Random.value * 3f;
                if (leader > 0)
                    for (int dz = -3; dz <= 3; dz++)
                    for (int dx = -3; dx <= 3; dx++)
                        if ((net.Cell((z + dz) * SideX + x + dx) & PaintMask) == leader) score += 1f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            if (best < 0) return;
            bombs.Add(best);
            bombLandsAt[best] = Time.time + BombFallTime;
            net.SetCell(best, (byte)(net.Cell(best) | BombBit));
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (playing && player.IsInWorld) PlaceAtSpawn(player);
        }

        public override void OnPlayerLeft(NetworkPlayer player) => paintOf.Remove(player);

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            var scored = paintOf.Where(pair => pair.Key).ToList();
            int best = scored.Count > 0 ? scored.Max(pair => counts[pair.Value]) : 0;
            foreach (var (p, paint) in scored) p.SetModeValue(counts[paint]);
            if (TeamPlay)
            {
                // The team with more floor, every player of it (level: a draw).
                red = null;
                int redCells = counts[RedPaint], blueCells = counts[BluePaint];
                if (redCells == blueCells) return new List<NetworkPlayer>();
                int won = redCells > blueCells ? RedPaint : BluePaint;
                return scored.Where(pair => pair.Value == won).Select(pair => pair.Key).ToList();
            }
            // The floor stays painted through the results; the next round starts it bare.
            return best > 0 ? scored.Where(pair => counts[pair.Value] == best).Select(pair => pair.Key).ToList() : new List<NetworkPlayer>();
        }

        // The places behind the winner: the floor painted.
        public override float Placing(NetworkPlayer player) => player ? player.ModeValue : 0f;

        // ================= HUD (every machine) =================

        int PaintOfLocal(NetworkPlayer player)
        {
            for (int i = 0; i < NetworkPlayer.SlotColors.Length; i++)
                if (player.TeamColorIs(NetworkPlayer.SlotColors[i])) return i + 1;
            return 0;
        }

        // ================= The HUD as data (every machine, replicated state only; task M-08) =================
        // Each car's floor is its ModeValue (cells of its paint; in team paint, its team's); its paint is its car's
        // colour (PaintOfLocal); the floor every machine draws gives the shares (shownCounts) and the bombs lying there.

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1, hudMine = -1;
        bool hudFinale;

        public override HudArchetype HudLayout => HudArchetype.Points;
        public override string HudMetricKey => "hud.metric.area";

        /// <summary>A team round (as every machine knows from the room's rules).</summary>
        static bool TeamRound
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.Rules.PaintTeams && !gm.IsFinalRound && NetworkPlayer.All.Count(p => p) >= 2;
            }
        }

        int PercentOf(NetworkPlayer p) => p ? Percent(p.ModeValue) : 0;

        List<NetworkPlayer> HudOrder()
        {
            if (hudOrderFrame == Time.frameCount) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrder.Clear();
            hudOrder.AddRange(NetworkPlayer.All.Where(p => p).OrderByDescending(p => p.ModeValue));
            return hudOrder;
        }

        int PlaceOf(NetworkPlayer p)
        {
            var order = HudOrder();
            int i = order.IndexOf(p);
            while (i > 0 && order[i - 1].ModeValue == p.ModeValue) i--;
            return i + 1;
        }

        /// <summary>
        /// Any machine: the floor's shares for the stacked strip under the header, biggest first - each paint's colour
        /// and its share of the paintable floor (0..1); the bare floor is left out.
        /// </summary>
        public void HudShares(List<(Color color, float share)> into)
        {
            into.Clear();
            if (PaintableCells <= 0) return;
            for (int paint = 1; paint < shownCounts.Length; paint++)
                if (shownCounts[paint] > 0) into.Add((PaintColor(paint), shownCounts[paint] / (float)PaintableCells));
            into.Sort((a, b) => b.share.CompareTo(a.share));
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            var local = NetworkPlayer.Local;
            // A big jump in one look: a bomb taken (a disc of paint at once).
            int mine = PercentOf(local);
            if (!quiet && hudMine >= 0 && mine - hudMine >= 3) HudEvents.Raise(HudEvent.Popup(new HudText("hud.paint.bomb", mine - hudMine), HudTone.Gain));
            hudMine = local ? mine : -1;
            var gm = GameManager.Instance;
            bool finale = gm && gm.RoundTimeRemaining > 0f && gm.RoundTimeRemaining <= finaleSeconds;
            if (finale && !hudFinale && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.paint.rain"), new HudText("hud.paint.rain.sub")));
            hudFinale = finale;
            if (!TeamRound)
            {
                var order = HudOrder();
                var leader = order.Count > 0 && order[0].ModeValue > 0 && (order.Count == 1 || order[1].ModeValue < order[0].ModeValue) ? order[0] : null;
                if (hud.LeaderChanged(leader) && !quiet) HudEvents.Raise(HudEvent.Feed(HudIcon.Crown, leader));
            }
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            entry.Rank = PlaceOf(player);
            entry.Kind = HudValueKind.Percent;
            entry.Value = PercentOf(player);
            if (TeamRound)
            {
                int paint = PaintOfLocal(player);
                entry.Team = paint == RedPaint ? 0 : paint == BluePaint ? 1 : -1;
            }
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.paint." + Arena;
            if (TeamRound)
            {
                into.Counters.Add(new HudCounter { Icon = HudIcon.Paint, Key = "hud.team.share.red", Value = Percent(shownCounts[RedPaint]), Team = 0 });
                into.Counters.Add(new HudCounter { Icon = HudIcon.Paint, Key = "hud.team.share.blue", Value = Percent(shownCounts[BluePaint]), Team = 1 });
            }
            var gm = GameManager.Instance;
            if (gm && gm.RoundTimeRemaining > 0f && gm.RoundTimeRemaining <= finaleSeconds)
                into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.paint.rain.chip"));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            int paint = PaintOfLocal(local);
            into.Main = new HudText("hud.paint.mine", PercentOf(local));
            if (TeamRound && (paint == RedPaint || paint == BluePaint))
                into.Sub = new HudText("hud.paint.rival", Percent(shownCounts[paint == RedPaint ? BluePaint : RedPaint]));
            else
            {
                int place = PlaceOf(local);
                into.Sub = new HudText("hud.race.rank", place, HudOrder().Count);
                into.Trend = hud.Trend(place);
            }
        }

        // The bombs lying on the floor (or coming down), the nearest the one that matters.
        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            if (!local || !local.IsInWorld || bombViews.Count == 0) return;
            int nearest = -1;
            float best = float.MaxValue;
            foreach (int cell in bombViews.Keys)
            {
                float d = (CellCenter(cell) - local.transform.position).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = cell;
                }
            }
            foreach (int cell in bombViews.Keys)
                into.Add(new HudArrow { Icon = HudIcon.Paint, Position = CellCenter(cell), Team = -1, Primary = cell == nearest, OnScreen = true });
        }

        // ================= Bots (host) =================

        readonly Dictionary<NetworkPlayer, (Vector3 target, float until)> botPlans = new();

        // Bots: to a patch with the most floor not in their colour (the leader's counts a little more), a bomb when one
        // is near enough; a new plan every second or two, or on getting there.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var net = PartyModeNet.Instance;
            if (!playing || !net || net.CellCount != CellCount || !paintOf.TryGetValue(bot, out int paint)) return BotGoal.None;
            Vector3 position = bot.transform.position;
            // The closest bomb it can get to first (further afield in the finale, when they matter most).
            float reach = TimeRemaining <= finaleSeconds ? 80f : 55f;
            int bomb = -1;
            float bombDistance = reach;
            foreach (int i in bombs)
            {
                Vector3 at = CellCenter(i);
                float d = Vector3.Distance(at, position);
                if (d >= bombDistance) continue;
                bool nearest = Players.Where(p => p && p != bot && p.IsInWorld).All(p => Vector3.Distance(p.transform.position, at) > d * 0.8f);
                if (!nearest) continue;
                bomb = i;
                bombDistance = d;
            }
            var comicPage = Comic; // the page's walls: routed from gap to gap
            if (bomb >= 0)
            {
                Vector3 bombAt = CellCenter(bomb);
                if (comicPage != null) bombAt = comicPage.Route(position, bombAt);
                return BotGoal.DriveTo(bombAt, 26f, boost: bombDistance > 15f);
            }
            if (!botPlans.TryGetValue(bot, out var plan) || Time.time > plan.until || Flat(plan.target - position).magnitude < 6f)
            {
                Vector3 target = PickPatch(net, position, Flat(bot.transform.forward).normalized, paint);
                // A crossing to another panel is not replanned halfway.
                plan = (target, Time.time + (comicPage != null && !comicPage.SamePanel(position, target) ? 7f : Random.Range(1.2f, 2.4f)));
                botPlans[bot] = plan;
            }
            // The boost for the long hauls only (its tank waits after every use).
            Vector3 drive = comicPage != null ? comicPage.Route(position, plan.target) : plan.target;
            return BotGoal.DriveTo(drive, Mathf.Lerp(20f, 28f, Aggression(bot)), boost: Flat(drive - position).magnitude > 30f);
        }

        // A patch worth driving to: the most floor round it not in this bot's colour (the leader's counting more), not
        // too far, and ahead of it rather than behind - a car turning round on the spot paints nothing new.
        Vector3 PickPatch(PartyModeNet net, Vector3 from, Vector3 heading, int paint)
        {
            int leader = Enumerable.Range(1, 8).Where(p => p != paint).OrderByDescending(p => counts[p]).FirstOrDefault();
            // Nothing better found: a place that is never solid (the middle is, on the Holi street and the comic page).
            Vector3 best = Arena switch
            {
                HoliArena => from,
                ComicArena => Comic.PanelMiddle(from),
                TileArena => Tile.RingPoint(from),
                _ => center,
            };
            float bestScore = float.MinValue;
            for (int tries = 0; tries < 18; tries++)
            {
                int x = Random.Range(2, SideX - 2), z = Random.Range(2, SideZ - 2);
                if (NoTargetAt(z * SideX + x)) continue;
                Vector3 at = CellCenter(z * SideX + x);
                float distance = Flat(at - from).magnitude;
                if (distance < 8f || distance > 60f) continue;
                float score = 0f;
                for (int dz = -2; dz <= 2; dz++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int cx = x + dx, cz = z + dz;
                    if (cx < 0 || cz < 0 || cx >= SideX || cz >= SideZ) continue;
                    if (CellBlocked(cz * SideX + cx)) continue;
                    int there = net.Cell(cz * SideX + cx) & PaintMask;
                    if (there != paint) score += there == leader && there != 0 ? 1.5f : 1f;
                }
                score -= distance * 0.08f;
                if (Arena == ComicArena) score -= Comic.CrossPenalty(from, at);
                score += Vector3.Dot(heading, Flat(at - from) / distance) * 4f;
                score += Random.value * 2f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = at;
                }
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
