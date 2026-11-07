using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The paint war's <b>Ressam Atölyesi</b>, built in code on every machine alike: an artist's loft on a bright morning,
    /// the floor a canvas stretched on a work table, its size following the round's paint floor.
    /// <list type="bullet">
    /// <item>Two paint-tube ramps, turned as a pinwheel (their lips run along X, half a floor off the middle, so no lip
    /// is ever within 15 m of a wall), and an easel bridge across one diagonal, its deck high enough to drive under.</item>
    /// <item>Set piece: a giant easel straddling the bridge, its picture over the deck and a giant brush swaying in front
    /// of it; a ceiling fan turns far overhead (<see cref="PaintStudioRig"/>).</item>
    /// <item>The cells under the tubes and the bridge's slopes are solid: they cannot be painted and do not count
    /// (<see cref="Mask"/>). A bomb lands under neither the deck nor the easel's feet.</item>
    /// <item>The rim: low stretcher bars to look at, a 2.4 m collider, above it the 14 m shell flush with the rim's inner
    /// face (so nothing can land on top of a rim), an invisible ceiling at +25 m. That wall is well over the 3.5 m asked
    /// for next to a ramp, all the way round.</item>
    /// </list>
    /// Everything but the paint layer: the mode draws that, and asks here for the rest
    /// (see <see cref="PaintMode"/>'s PaintStudio partial).
    /// </summary>
    public static class PaintStudioArena
    {
        /// <summary>A cell's <see cref="Mask"/> bits: under something solid (no paint, not counted) / no bomb lands here.</summary>
        public const byte Solid = 1, NoBomb = 2, NoTarget = 4;

        const float RimThick = 1.2f, RimArtHeight = 1.4f, RimCollider = 2.4f, ShellTop = 14f, CeilingAt = 25f;
        const float BoardBelow = 0.2f, RoomFloor = -8f;
        const float TubeWidth = 3f, TubeLength = 10f, TubeHeight = 2f;
        // The bridge in its own terms (see PaintStudio.py): slopes |along| 6..15 rising to the deck's top at 2.85, the
        // deck's underside 2.55 (the bots' map asks 2.4 m of room for a car).
        const float BridgeWidth = 6f, BridgeLength = 30f, BridgeModelHeight = 3f, DeckTop = 2.85f, DeckUnder = 2.55f, DeckHalf = 6f, SlopeRun = 9f;
        const float EaselFootSide = 9f, EaselWidth = 19.2f, EaselDepth = 6f, EaselHeight = 26f;

        static readonly Color Table = new(0.6f, 0.44f, 0.25f);
        static readonly Color Wood = new(0.77f, 0.55f, 0.33f);
        static readonly Color Under = new(0.29f, 0.21f, 0.14f);
        static readonly Color BareA = new(0.95f, 0.91f, 0.82f), BareB = new(0.92f, 0.87f, 0.75f);
        static readonly Color RuleLine = new(0.83f, 0.78f, 0.67f);
        static readonly Color SketchLine = new(0.72f, 0.68f, 0.6f);

        // The bridge's way, one diagonal; the easel's feet out sideways from it.
        static readonly Quaternion BridgeTurn = Quaternion.LookRotation(new Vector3(1f, 0f, 1f).normalized);

        // Half way out, on a cell's middle (the mode's 3 m cells): a tube then lies along exactly one row of the paint.
        static Vector3 TubeSpot(float half, int k)
        {
            float out_ = Mathf.Floor(half * 0.5f / 3f) * 3f + 1.5f;
            return new Vector3(k == 0 ? -out_ : out_, 0f, k == 0 ? out_ : -out_);
        }

        // Each tube's up-slope way (toward its lip): along X, one each way, into the open floor.
        static Quaternion TubeTurn(int k) => Quaternion.Euler(0f, k == 0 ? 90f : -90f, 0f);

        // ================= The arena (every machine) =================

        /// <summary>Every machine: all of the arena but the paint layer, under <paramref name="root"/>.</summary>
        public static void Build(Transform root, Vector3 center, float half)
        {
            var rig = root.gameObject.AddComponent<PaintStudioRig>();
            float span = half * 2f;

            ArenaKit.Box(root, "Floor", center - Vector3.up * 0.5f, new Vector3(span + 2f, 1f, span + 2f), Wood);
            Rim(root, center, half);
            for (int k = 0; k < 2; k++) Tube(root, center, half, k);
            Bridge(root, center);
            Easel(root, center, rig);
            Dressing(root, center, half, rig);
            Atmosphere(root, center);

            foreach (var r in root.GetComponentsInChildren<Renderer>())
                if (r.bounds.size.y < 0.2f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Rim(Transform root, Vector3 center, float half)
        {
            float span = half * 2f;
            int pieces = Mathf.Max(1, Mathf.RoundToInt(span / 12f));
            float each = span / pieces;
            for (int side = 0; side < 4; side++)
            {
                Quaternion turn = Quaternion.Euler(0f, side * 90f, 0f);
                Vector3 normal = turn * Vector3.forward, along = turn * Vector3.right;
                // The bars run along their own Z (the models do), laid end to end at exactly their length.
                for (int i = 0; i < pieces; i++)
                {
                    Vector3 mid = center + normal * (half + RimThick * 0.5f) + along * (-half + each * (i + 0.5f)) + Vector3.up * (RimArtHeight * 0.5f - 0.01f);
                    ArenaKit.Box(root, "RimBar", mid, new Vector3(RimThick, RimArtHeight, each), Wood, turn * Quaternion.Euler(0f, 90f, 0f), collider: false, art: "PaintStudioRim");
                }
                // A corner post closes the ends, a touch wider and taller than the bars.
                Vector3 corner = center + (normal + along) * (half + RimThick * 0.5f) + Vector3.up * 0.8f;
                ArenaKit.Box(root, "RimPost", corner, new Vector3(RimThick + 0.06f, 1.6f, RimThick + 0.06f), Wood, collider: false);
            }
            RaiseRim(root, center, half);
        }

        /// <summary>
        /// The rim the rulebook asks for: invisible, 2.4 m high on the
        /// floor's edge, the shell above it to +14 m flush with its inner face, and a ceiling at +25 m.
        /// </summary>
        public static void RaiseRim(Transform root, Vector3 center, float half)
        {
            float outer = half * 2f + RimThick * 2f;
            for (int side = 0; side < 4; side++)
            {
                Quaternion turn = Quaternion.Euler(0f, side * 90f, 0f);
                Vector3 normal = turn * Vector3.forward;
                Vector3 mid = center + normal * (half + RimThick * 0.5f);
                Solid_(root, "RimCollider", mid + Vector3.up * (RimCollider * 0.5f), new Vector3(outer, RimCollider, RimThick), turn);
                Solid_(root, "Shell", mid + Vector3.up * ((RimCollider + ShellTop) * 0.5f), new Vector3(outer, ShellTop - RimCollider, RimThick), turn);
            }
            Solid_(root, "Ceiling", center + Vector3.up * (CeilingAt + 0.5f), new Vector3(outer, 1f, outer), Quaternion.identity);
        }

        static void Solid_(Transform root, string name, Vector3 at, Vector3 size, Quaternion turn)
        {
            var go = ArenaKit.Box(root, name, at, size, Color.black, turn);
            go.GetComponent<Renderer>().enabled = false;
        }

        static void Tube(Transform root, Vector3 center, float half, int k)
        {
            Vector3 at = center + TubeSpot(half, k);
            Quaternion turn = TubeTurn(k);
            Wedge(root, "TubeRamp", at, turn, TubeWidth, TubeLength, TubeHeight, Wood, !ArenaKit.HasModel("PaintStudioTube"));
            ArenaKit.Box(root, "Tube", at + Vector3.up * (TubeHeight * 0.5f - 0.01f), new Vector3(TubeWidth, TubeHeight, TubeLength), Wood, turn, false,
                k == 0 ? "PaintStudioTube" : "PaintStudioTubeBlue").GetComponent<Renderer>().enabled = false;
        }

        static void Bridge(Transform root, Vector3 center)
        {
            bool plain = !ArenaKit.HasModel("PaintStudioEasel");
            Vector3 along = BridgeTurn * Vector3.forward, side = BridgeTurn * Vector3.right;
            // The slopes: solid wedges up to the deck, high ends facing each other across the way under it.
            foreach (int s in new[] { -1, 1 })
                Wedge(root, "BridgeSlope", center + along * (s * (DeckHalf + SlopeRun * 0.5f)), BridgeTurn * Quaternion.Euler(0f, s > 0 ? 180f : 0f, 0f),
                    BridgeWidth, SlopeRun, DeckTop, Wood, plain);
            Vector3 deck = center + Vector3.up * ((DeckTop + DeckUnder) * 0.5f);
            var slab = ArenaKit.Box(root, "BridgeDeck", deck, new Vector3(BridgeWidth, DeckTop - DeckUnder, DeckHalf * 2f), Wood, BridgeTurn);
            slab.GetComponent<Renderer>().enabled = plain;
            // The trestles' feet, the only solid thing in the way under the deck.
            foreach (int sa in new[] { -1, 1 })
                foreach (int ss in new[] { -1, 1 })
                {
                    var leg = ArenaKit.Box(root, "BridgeLeg", center + along * (sa * 5.1f) + side * (ss * 2.75f) + Vector3.up * (DeckUnder * 0.5f),
                        new Vector3(0.4f, DeckUnder, 1f), Under, BridgeTurn);
                    leg.GetComponent<Renderer>().enabled = plain;
                }
            // Low kerbs, to hold a wheel on the deck; a fall off it is only onto the floor.
            foreach (int ss in new[] { -1, 1 })
            {
                var kerb = ArenaKit.Box(root, "BridgeKerb", center + side * (ss * 2.85f) + Vector3.up * (DeckTop + 0.075f),
                    new Vector3(0.3f, 0.15f, DeckHalf * 2f), Wood, BridgeTurn);
                kerb.GetComponent<Renderer>().enabled = plain;
            }
            var art = ArenaKit.Box(root, "Easel", center + Vector3.up * (BridgeModelHeight * 0.5f - 0.01f), new Vector3(BridgeWidth, BridgeModelHeight, BridgeLength),
                Wood, BridgeTurn, false, "PaintStudioEasel");
            if (plain) art.GetComponent<Renderer>().enabled = false;
        }

        static void Easel(Transform root, Vector3 center, PaintStudioRig rig)
        {
            Vector3 along = BridgeTurn * Vector3.forward, side = BridgeTurn * Vector3.right;
            if (ArenaKit.HasModel("PaintStudioCanvas"))
            {
                ArenaKit.Box(root, "BigEasel", center + Vector3.up * (EaselHeight * 0.5f - 0.01f), new Vector3(EaselWidth, EaselHeight, EaselDepth),
                    Wood, BridgeTurn, false, "PaintStudioCanvas");
            }
            // Its feet, solid on the floor either side of the bridge.
            foreach (int ss in new[] { -1, 1 })
            {
                var foot = ArenaKit.Box(root, "EaselFoot", center + side * (ss * EaselFootSide) + Vector3.up * 1.2f, new Vector3(1.2f, 2.4f, 6f), Under, BridgeTurn);
                foot.GetComponent<Renderer>().enabled = !ArenaKit.HasModel("PaintStudioCanvas");
            }
            // The giant brush, hung from the pin in front of the picture, one way along the bridge.
            var pivot = new GameObject("BrushPivot").transform;
            pivot.SetParent(root, false);
            pivot.SetPositionAndRotation(center + Vector3.up * 25.2f + along * 1.1f, BridgeTurn);
            var brush = ArenaKit.Box(pivot, "Brush", pivot.position - Vector3.up * 6.5f, new Vector3(1.6f, 13f, 1.2f), Wood, BridgeTurn, false, "PaintStudioBrush");
            brush.GetComponent<Renderer>().enabled = !ArenaKit.HasModel("PaintStudioBrush");
            rig.Brush(pivot);
        }

        static void Dressing(Transform root, Vector3 center, float half, PaintStudioRig rig)
        {
            // The work table the canvas lies on, and its legs.
            float table = half * 2f + 40f;
            ArenaKit.Box(root, "Table", center + Vector3.up * (-BoardBelow - 1f), new Vector3(table, 2f, table), Table, collider: false);
            for (int k = 0; k < 4; k++)
            {
                Vector3 corner = center + Quaternion.Euler(0f, 45f + k * 90f, 0f) * Vector3.forward * ((table * 0.5f - 6f) * 1.414f);
                ArenaKit.Box(root, "TableLeg", new Vector3(corner.x, center.y + (RoomFloor - BoardBelow - 2f) * 0.5f, corner.z),
                    new Vector3(6f, -RoomFloor - BoardBelow - 2f, 6f), Under, collider: false);
            }
            // Jars of brushes on the table's corners.
            for (int k = 0; k < 4; k++)
            {
                Vector3 spot = center + Quaternion.Euler(0f, 45f + k * 90f, 0f) * Vector3.forward * ((half + 9f) * 1.414f);
                ArenaKit.Box(root, "Jar", new Vector3(spot.x, center.y - BoardBelow - 0.01f + 5f, spot.z), new Vector3(6f, 10f, 6f), Color.white,
                    Quaternion.Euler(0f, k * 67f, 0f), false, "PaintStudioJar");
            }
            // The room round it all, and the fan. Neither casts a shadow: the morning comes in through the roof.
            var loft = ArenaKit.Box(root, "Loft", center + Vector3.up * (RoomFloor + 52f), new Vector3(260f, 104f, 260f), new Color(0.94f, 0.92f, 0.86f), collider: false, art: "PaintStudioLoft");
            if (!ArenaKit.HasModel("PaintStudioLoft")) loft.SetActive(false);
            foreach (var r in loft.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var hub = new GameObject("FanHub").transform;
            hub.SetParent(root, false);
            hub.position = center + Vector3.up * 52f;
            var fan = ArenaKit.Box(hub, "Fan", hub.position + Vector3.up * 23f, new Vector3(40f, 46f, 40f), Under, collider: false, art: "PaintStudioFan");
            if (!ArenaKit.HasModel("PaintStudioFan")) fan.SetActive(false);
            foreach (var r in fan.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rig.Fan(hub);

            // Shafts of the sun from the windows of the wall on its side (+X; a window's middle every 50.4 m), onto the table's edge: along the sun's own way (see
            // Atmosphere), see-through, no collider.
            Vector3 down = Quaternion.Euler(SunAngles) * Vector3.forward;
            foreach (float windowAt in new[] { -100.8f, -50.4f, 0f, 50.4f })
            {
                Vector3 start = center + new Vector3(126f, 50f, windowAt);
                Vector3 mid = start + down * 45f;
                var material = ArenaKit.Fade(new Color(1f, 0.95f, 0.78f, 0.05f));
                rig.Own(material);
                var beam = ArenaKit.Box(root, "SunShaft", mid, new Vector3(22f, 90f, 12f), Color.white, Quaternion.FromToRotation(Vector3.up, -down), false);
                var renderer = beam.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static readonly Vector3 SunAngles = new(42f, -60f, 0f);

        static void Atmosphere(Transform root, Vector3 center)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            // A bright morning through tall windows: a low warm sun, pale fog the colour of the plaster, a high ambient.
            at.AddComponent<Fx.DriftAtmosphere>().Within(500f).ClearToSky()
                .Configure(SunAngles, new Color(1f, 0.93f, 0.8f), 1.55f, new Color(0.95f, 0.92f, 0.85f), 0.0009f, new Color(0.82f, 0.9f, 0.98f),
                    new Color(0.72f, 0.78f, 0.86f), new Color(0.9f, 0.84f, 0.74f), new Color(0.5f, 0.42f, 0.33f), 1.1f);
        }

        // A solid wedge with a mesh collider: its toe at -Z on the floor, rising to its high end at +Z, its underside
        // sunk into the floor so nothing catches under it.
        static void Wedge(Transform root, string name, Vector3 at, Quaternion turn, float width, float length, float height, Color color, bool shown)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(at, turn);
            var mesh = WedgeMesh(width, length, height);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.GetComponent<MeshCollider>().convex = true;
            if (!shown) return;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = ArenaKit.Lit(color);
        }

        static readonly Dictionary<(float, float, float), Mesh> Wedges = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => Wedges.Clear();

        static Mesh WedgeMesh(float width, float length, float height)
        {
            var key = (width, length, height);
            if (Wedges.TryGetValue(key, out var mesh) && mesh) return mesh;
            float w = width * 0.5f, l = length * 0.5f;
            const float sunk = -0.3f;
            var corners = new[]
            {
                new Vector3(-w, 0f, -l), new Vector3(w, 0f, -l), new Vector3(w, height, l), new Vector3(-w, height, l),
                new Vector3(-w, sunk, -l), new Vector3(w, sunk, -l), new Vector3(w, sunk, l), new Vector3(-w, sunk, l),
            };
            int[][] quads = { new[] { 0, 3, 2, 1 }, new[] { 4, 5, 6, 7 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 1, 2, 6, 5 }, new[] { 3, 0, 4, 7 } };
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (var q in quads)
            {
                int start = vertices.Count;
                foreach (int i in q) vertices.Add(corners[i]);
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            mesh = new Mesh { name = "PaintStudioWedge" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Wedges[key] = mesh;
            return mesh;
        }

        // ================= The floor's data (any machine, the same for a side) =================

        /// <summary>An offset from the arena's centre: inside a footprint (at, turned, half sizes), grown by a margin?</summary>
        static bool In(Vector3 offset, Vector3 at, Quaternion turn, float halfX, float halfZ, float margin = 0f)
        {
            Vector3 local = Quaternion.Inverse(turn) * (offset - at);
            return Mathf.Abs(local.x) <= halfX + margin && Mathf.Abs(local.z) <= halfZ + margin;
        }

        /// <summary>
        /// The cells of a <paramref name="side"/> × <paramref name="side"/> floor of <paramref name="cellSize"/> m cells:
        /// <see cref="Solid"/> under the tubes and the bridge's slopes, <see cref="NoBomb"/> there as well as under the
        /// deck and at the easel's feet.
        /// </summary>
        public static byte[] Mask(int side, float cellSize)
        {
            var mask = new byte[side * side];
            float half = side * cellSize * 0.5f;
            Vector3 along = BridgeTurn * Vector3.forward, across = BridgeTurn * Vector3.right;
            for (int z = 0; z < side; z++)
            for (int x = 0; x < side; x++)
            {
                Vector3 offset = new((x + 0.5f) * cellSize - half, 0f, (z + 0.5f) * cellSize - half);
                byte value = 0;
                for (int k = 0; k < 2; k++)
                    if (In(offset, TubeSpot(half, k), TubeTurn(k), TubeWidth * 0.5f, TubeLength * 0.5f, -0.6f)) value |= Solid;
                foreach (int s in new[] { -1, 1 })
                    if (In(offset, along * (s * (DeckHalf + SlopeRun * 0.5f)), BridgeTurn, BridgeWidth * 0.5f, SlopeRun * 0.5f)) value |= Solid;
                if (value != 0) value |= NoBomb;
                // A bomb hangs at 1.6 m: never under the deck, nor where a car reaching for it meets a leg or a slope.
                if (In(offset, Vector3.zero, BridgeTurn, BridgeWidth * 0.5f, BridgeLength * 0.5f, 2f)) value |= NoBomb;
                if (In(offset, Vector3.zero, BridgeTurn, EaselWidth * 0.5f, EaselDepth * 0.5f, 2f)) value |= NoBomb;
                // The easel's feet: the brush reaches past them, but no bot plans a drive into one.
                foreach (int s in new[] { -1, 1 })
                    if (In(offset, across * (s * EaselFootSide), BridgeTurn, 0.6f, 3f)) value |= NoTarget;
                for (int k = 0; k < 2; k++)
                    if (In(offset, TubeSpot(half, k), TubeTurn(k), TubeWidth * 0.5f, TubeLength * 0.5f, 2.5f)) value |= NoBomb;
                mask[z * side + x] = value;
            }
            return mask;
        }

        /// <summary>The bare canvas at a cell: a warm weave, a painter's squaring-up grid, a charcoal sketch of a sun over a line of hills.</summary>
        public static Color32 BareCell(int x, int z, int side)
        {
            if (x % 8 == 0 || z % 8 == 0) return RuleLine;
            float u = (x + 0.5f) / side - 0.5f, v = (z + 0.5f) / side - 0.5f;
            float ring = Mathf.Abs(Mathf.Sqrt(u * u + (v - 0.12f) * (v - 0.12f)) - 0.17f);
            float hills = Mathf.Abs(v + 0.2f - 0.05f * Mathf.Sin(u * 22f));
            if (ring < 0.5f / side || hills < 0.5f / side) return SketchLine;
            return (x + z) % 2 == 0 ? BareA : BareB;
        }

        /// <summary>
        /// A start on a ring round the middle, between the two diagonals; turned on along the ring until clear of the
        /// tubes, the bridge and the easel, each car facing the middle.
        /// </summary>
        public static Pose SpawnPose(Vector3 center, float half, int rank, int count)
        {
            float radius = half * 0.62f;
            float angle = 22.5f + rank * 360f / Mathf.Max(1, count);
            Vector3 offset = Vector3.zero;
            for (int step = 0; step < 36; step++, angle += 10f)
            {
                offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
                if (ClearOf(offset, half)) break;
            }
            return new Pose(center + offset + Vector3.up * 0.6f, ArenaKit.Flat(-offset));
        }

        static bool ClearOf(Vector3 offset, float half)
        {
            const float room = 4f;
            for (int k = 0; k < 2; k++)
                if (In(offset, TubeSpot(half, k), TubeTurn(k), TubeWidth * 0.5f, TubeLength * 0.5f, room)) return false;
            if (In(offset, Vector3.zero, BridgeTurn, BridgeWidth * 0.5f, BridgeLength * 0.5f, room)) return false;
            Vector3 across = BridgeTurn * Vector3.right;
            foreach (int s in new[] { -1, 1 })
                if (In(offset, across * (s * EaselFootSide), BridgeTurn, 0.6f, 3f, room)) return false;
            return true;
        }
    }
}
