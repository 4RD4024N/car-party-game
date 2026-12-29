using System.Collections.Generic;
using CarParty.Impact;
using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>What can come off a car, as the damage HUD draws it (new kinds go at the end).</summary>
    public enum CarPiece
    {
        BumperFront, BumperRear, Bonnet, DoorLeft, DoorRight, WheelFrontLeft, WheelFrontRight, WheelRearLeft, WheelRearRight,
        Boot, MirrorLeft, MirrorRight, Grille, HeadlampLeft, HeadlampRight, RearDoorLeft, RearDoorRight,
    }

    /// <summary>Panels that come off. A model split into body_panel_* nodes (ArtSource/RealCars/ARABA_MODELI_TEKNIK.md §3) loses
    /// those nodes whole: a copy of the node, dents and all, falls off and the node is hidden; the body already has the dark
    /// cavity behind it. A one-piece body has bumpers, bonnet and doors as regions instead; once one has taken enough dents
    /// its faces are copied into a loose piece that falls and tumbles, and the body under it is left bare metal, pushed in.
    /// Wheels go too, from hard hits only: the corner drops onto its hub and drags (SimWheel).
    /// Decided by the car's owner, the others follow (CarDamage.Sync), so a door comes off everywhere; the piece itself is looks only.</summary>
    public partial class CarDamage
    {
        const float PieceLife = 25f;     // s a piece lies about before it sinks away
        const int MaxPieces = 24;        // in the world at once, the oldest go first
        // m the body under a lost panel sinks: deep enough that the panel reads as gone, not repainted
        const float BareInset = 0.12f;
        const float BareSoot = 0.85f;    // and dark, like the bare cavity behind a panel
        // a wheel takes about four full-speed hits on its corner (one dent is 0.05-0.3 m); was 0.6, wheels went too soon
        const float WheelLimit = 1.2f;   // dent depth (m, summed) at a corner that takes its wheel off
        const float WheelHit = 0.2f;     // m (a hit at about 60 km/h): lighter dents never loosen a wheel
        const float GlassWear = 2.5f;    // "glass" rule: pieces come off this many times sooner
        const int MostWheelsLost = 2;    // past this the car could not move at all

        /// <summary>Whether panels, wheels and small parts (CarBreakaway) come off at all (back on with split models, owner 2026-12-19)</summary>
        public static bool PartsComeOff = true;

        /// <summary>Name start of a model node that comes off whole (body_panel_door_L, body_panel_door_L_glass, ...).</summary>
        public const string PanelPrefix = "body_panel_";
        /// <summary>Name start of a model node only seen once a panel in front of it is gone: body_inner_front (engine bay, radiator,
        /// crash beam) and body_inner_rear (boot, tail panel). Not drawn until then.</summary>
        public const string InnerPrefix = "body_inner_";
        const float PanelPad = 0.05f;    // m round a panel node's box: a hit on its edge still counts

        // node name start, piece, dent (m, summed) that takes it off; mirrors and lamps go easiest
        static readonly (string node, CarPiece piece, float limit)[] PanelNodes =
        {
            ("body_panel_bumper_front", CarPiece.BumperFront, 0.3f),
            ("body_panel_bumper_rear", CarPiece.BumperRear, 0.3f),
            ("body_panel_bonnet", CarPiece.Bonnet, 0.5f),
            ("body_panel_boot", CarPiece.Boot, 0.5f),
            ("body_panel_door_L", CarPiece.DoorLeft, 0.42f),
            ("body_panel_door_R", CarPiece.DoorRight, 0.42f),
            // a four-door car's back doors (not body_panel_door_L2: that would start like the front door's name)
            ("body_panel_rdoor_L", CarPiece.RearDoorLeft, 0.42f),
            ("body_panel_rdoor_R", CarPiece.RearDoorRight, 0.42f),
            ("body_panel_mirror_L", CarPiece.MirrorLeft, 0.12f),
            ("body_panel_mirror_R", CarPiece.MirrorRight, 0.12f),
            ("body_panel_grille", CarPiece.Grille, 0.35f),
            ("body_panel_headlamp_L", CarPiece.HeadlampLeft, 0.2f),
            ("body_panel_headlamp_R", CarPiece.HeadlampRight, 0.2f),
        };

        /// <summary>The piece a model node belongs to (body_panel_door_L_glass: DoorLeft); false for any other node.</summary>
        public static bool PanelPieceOf(string node, out CarPiece piece)
        {
            piece = default;
            if (string.IsNullOrEmpty(node) || !node.StartsWith(PanelPrefix, System.StringComparison.OrdinalIgnoreCase)) return false;
            foreach (var (name, p, _) in PanelNodes)
            {
                if (!node.StartsWith(name, System.StringComparison.OrdinalIgnoreCase)) continue;
                piece = p;
                return true;
            }
            return false;
        }

        /// <summary>Raised on every machine when a panel comes off, with its middle in car space from the body's middle
        /// (x below 0: the car's left). The lamps hide a lost headlamp's shells.</summary>
        public event System.Action<CarPiece, Vector3> PieceLost;

        sealed class Panel
        {
            public CarPiece piece;
            public Bounds region;        // car space
            public Vector3 facing;       // car space; zero: faces pointing away from the car's middle
            public float wear, limit, least;
            public bool off;
            public Transform wheel;      // a wheel's own root: the corner loses it
            public List<Transform> nodes; // the model's own body_panel_* nodes: they come off whole
        }

        readonly List<Panel> panels = new();
        readonly List<(Transform node, bool front)> inners = new();
        readonly List<(Transform visual, Vector3 scale)> hiddenWheels = new();
        Vector3 bodyCentre;
        static readonly Queue<GameObject> pieces = new();
        static MaterialPropertyBlock tint;

        /// <summary>How near a piece is to coming off (0..1), and whether it has; false if the car has no such piece.</summary>
        public bool PieceState(CarPiece piece, out float wear, out bool lost)
        {
            foreach (var panel in panels)
            {
                if (panel.piece != piece) continue;
                wear = Mathf.Clamp01(panel.wear / panel.limit);
                lost = panel.off;
                return true;
            }
            wear = 0f;
            lost = false;
            return false;
        }

        /// <summary>A split model's own nodes for that piece (body_panel_*); null for a region of a one-piece body.</summary>
        public IReadOnlyList<Transform> PieceNodes(CarPiece piece)
        {
            foreach (var panel in panels)
                if (panel.piece == piece) return panel.nodes;
            return null;
        }

        public bool AnyPieceOff
        {
            get
            {
                foreach (var panel in panels) if (panel.off) return true;
                return false;
            }
        }

        /// <summary>True once any piece has taken a dent.</summary>
        public bool AnyPieceWorn
        {
            get
            {
                foreach (var panel in panels) if (panel.wear > 0f || panel.off) return true;
                return false;
            }
        }

        // the body's box in car space from its own vertices, and the panels laid on it
        void FindPanels(List<Transform> wheels)
        {
            MendWheels();
            panels.Clear();
            if (parts.Count == 0) return;
            bool any = false;
            var box = new Bounds();
            foreach (var part in parts)
            {
                if (!part.space || part.bodyWeight != null) continue;
                var toCar = transform.worldToLocalMatrix * part.space.localToWorldMatrix;
                if (part.stock.Length == 0) continue;
                var own = part.source.BoxIn(toCar);
                if (!any) box = own;
                else box.Encapsulate(own);
                any = true;
            }
            if (!any || box.size.z < 1.5f) return;
            bodyCentre = box.center;
            Vector3 lo = box.min, s = box.size;
            float cx = box.center.x, cz = box.center.z;
            // a split model: only its own panels come off (the rest of the body has no cavity to show)
            bool split = FindNamedPanels();
            if (!split) AddRegionPanels(lo, s, box, cx, cz);
            FindInners(split);
            FindWheelPanels(wheels, lo, cx, cz);
        }

        static Bounds Box(float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var b = new Bounds();
            b.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
            return b;
        }

        void AddRegionPanels(Vector3 lo, Vector3 s, Bounds box, float cx, float cz)
        {
            panels.Add(new Panel { piece = CarPiece.BumperFront, limit = 0.3f, region = Box(lo.x - 1f, box.max.x + 1f, lo.y - 1f, lo.y + s.y * 0.45f, box.max.z - s.z * 0.15f, box.max.z + 1f) });
            panels.Add(new Panel { piece = CarPiece.BumperRear, limit = 0.3f, region = Box(lo.x - 1f, box.max.x + 1f, lo.y - 1f, lo.y + s.y * 0.45f, lo.z - 1f, lo.z + s.z * 0.15f) });
            panels.Add(new Panel { piece = CarPiece.Bonnet, limit = 0.5f, facing = Vector3.up, region = Box(cx - s.x * 0.42f, cx + s.x * 0.42f, lo.y + s.y * 0.4f, box.max.y, box.max.z - s.z * 0.34f, box.max.z - s.z * 0.05f) });
            float doorZ0 = cz - s.z * 0.18f, doorZ1 = cz + s.z * 0.14f, doorY0 = lo.y + s.y * 0.2f, doorY1 = lo.y + s.y * 0.62f;
            panels.Add(new Panel { piece = CarPiece.DoorLeft, limit = 0.42f, facing = Vector3.left, region = Box(lo.x - 1f, cx - s.x * 0.3f, doorY0, doorY1, doorZ0, doorZ1) });
            panels.Add(new Panel { piece = CarPiece.DoorRight, limit = 0.42f, facing = Vector3.right, region = Box(cx + s.x * 0.3f, box.max.x + 1f, doorY0, doorY1, doorZ0, doorZ1) });
        }

        // the model's body_panel_* nodes, each piece's region the box of its own vertices; false if it has none
        bool FindNamedPanels()
        {
            if (!body) return false;
            var found = new Dictionary<CarPiece, List<Transform>>();
            foreach (var node in body.GetComponentsInChildren<Transform>(true))
            {
                if (!PanelPieceOf(node.name, out var piece)) continue;
                // a child of the same panel (its glass) goes with it
                bool inside = false;
                for (var up = node.parent; up && up != body && !inside; up = up.parent)
                    inside = PanelPieceOf(up.name, out var above) && above == piece;
                if (inside) continue;
                if (!found.TryGetValue(piece, out var list)) found[piece] = list = new List<Transform>();
                list.Add(node);
            }
            bool any = false;
            foreach (var (_, piece, limit) in PanelNodes)
            {
                if (!found.TryGetValue(piece, out var nodes)) continue;
                var region = new Bounds();
                bool boxed = false;
                foreach (var part in parts)
                {
                    if (!part.space || part.bodyWeight != null || part.stock.Length == 0 || !Under(part.space, nodes)) continue;
                    var own = part.source.BoxIn(transform.worldToLocalMatrix * part.space.localToWorldMatrix);
                    if (!boxed) region = own; else region.Encapsulate(own);
                    boxed = true;
                }
                if (!boxed) continue;
                region.Expand(PanelPad * 2f);
                // left and right from where it sits, not its name: a model may be turned round in the library
                var sided = Sided(piece, region.center.x < bodyCentre.x);
                if (panels.Exists(p => p.piece == sided)) continue;
                panels.Add(new Panel { piece = sided, limit = limit, region = region, nodes = nodes });
                any = true;
            }
            return any;
        }

        // a body whose panels do not come off by name never uncovers its inner nodes: they stay as the model has them
        void FindInners(bool split)
        {
            inners.Clear();
            if (!split || !body) return;
            foreach (var node in body.GetComponentsInChildren<Transform>(true))
                if (node.name.StartsWith(InnerPrefix, System.StringComparison.OrdinalIgnoreCase))
                    inners.Add((node, node.name.IndexOf("rear", System.StringComparison.OrdinalIgnoreCase) < 0));
            ShowInners();
        }

        // drawn only while a panel over them is off (they are dented with the body all along, so they fit it when they show)
        void ShowInners()
        {
            if (inners.Count == 0) return;
            bool front = lidOpen && !lidBehind, rear = lidOpen && lidBehind;
            foreach (var panel in panels)
            {
                if (!panel.off) continue;
                front |= panel.piece is CarPiece.Bonnet or CarPiece.BumperFront or CarPiece.Grille or CarPiece.HeadlampLeft or CarPiece.HeadlampRight;
                rear |= panel.piece is CarPiece.Boot or CarPiece.BumperRear;
            }
            foreach (var (node, isFront) in inners)
                if (node) node.gameObject.SetActive(isFront ? front : rear);
        }

        bool lidOpen, lidBehind;

        /// <summary>The garage has the lid over the engine open: what is under it is drawn though no panel is off.</summary>
        public void ShowUnderLid(bool open, bool behind)
        {
            if (lidOpen == open && lidBehind == behind) return;
            (lidOpen, lidBehind) = (open, behind);
            ShowInners();
        }

        static CarPiece Sided(CarPiece piece, bool left) => piece switch
        {
            CarPiece.DoorLeft or CarPiece.DoorRight => left ? CarPiece.DoorLeft : CarPiece.DoorRight,
            CarPiece.RearDoorLeft or CarPiece.RearDoorRight => left ? CarPiece.RearDoorLeft : CarPiece.RearDoorRight,
            CarPiece.MirrorLeft or CarPiece.MirrorRight => left ? CarPiece.MirrorLeft : CarPiece.MirrorRight,
            CarPiece.HeadlampLeft or CarPiece.HeadlampRight => left ? CarPiece.HeadlampLeft : CarPiece.HeadlampRight,
            _ => piece,
        };

        static bool Under(Transform t, List<Transform> nodes)
        {
            foreach (var node in nodes)
                if (node && (t == node || t.IsChildOf(node))) return true;
            return false;
        }

        // a corner box round each wheel, open to the outside; which corner from where the wheel sits
        void FindWheelPanels(List<Transform> wheels, Vector3 lo, float cx, float cz)
        {
            if (wheels == null) return;
            foreach (var wheel in wheels)
            {
                if (!wheel) continue;
                var at = transform.InverseTransformPoint(wheel.position);
                bool left = at.x < cx, front = at.z > cz;
                var piece = front ? (left ? CarPiece.WheelFrontLeft : CarPiece.WheelFrontRight) : (left ? CarPiece.WheelRearLeft : CarPiece.WheelRearRight);
                if (panels.Exists(p => p.piece == piece)) continue;
                float x0 = left ? at.x - 1f : at.x - 0.3f, x1 = left ? at.x + 0.3f : at.x + 1f;
                panels.Add(new Panel
                {
                    piece = piece, limit = WheelLimit, least = WheelHit, wheel = wheel,
                    region = Box(x0, x1, lo.y - 1f, at.y + 0.45f, at.z - 0.55f, at.z + 0.55f),
                });
            }
        }

        void WearPanels(in ImpactEvent e, Vector3 localHit, DentShape shape)
        {
            if (shape.depth <= 0f || !PartsComeOff) return;
            var wreck = Wrecking;
            float frail = wreck == Core.MatchRules.WreckLevel.Glass ? GlassWear : 1f;
            foreach (var panel in panels)
            {
                if (panel.off || shape.depth * frail < panel.least) continue;
                if (panel.wheel && wreck == Core.MatchRules.WreckLevel.NoWheels) continue;
                float d = Mathf.Sqrt(panel.region.SqrDistance(localHit));
                if (d >= shape.radius) continue;
                panel.wear += shape.depth * frail * (1f - d / shape.radius);
                if (panel.wear < panel.limit || FollowsOwner) continue;
                if (panel.wheel) LoseWheel(panel);
                else TearOff(panel, e);
            }
        }

        // the local player's own car only: every machine sees every car come apart
        void CountLoss(bool wheel)
        {
            if (!car) car = GetComponent<CarController>();
            var me = Players.NetworkPlayer.Local;
            if (car && me && me.Car == car) Players.PlayerStats.AddLostPiece(wheel);
        }

        void MendPanels()
        {
            foreach (var panel in panels)
            {
                if (panel.off && panel.nodes != null) ShowNodes(panel.nodes, true);
                panel.wear = 0f;
                panel.off = false;
            }
            ShowInners();
            MendWheels();
        }

        void MendWheels()
        {
            foreach (var (visual, scale) in hiddenWheels)
                if (visual) visual.localScale = scale;
            hiddenWheels.Clear();
            if (!car) car = GetComponent<CarController>();
            if (car) foreach (var wheel in car.Wheels) wheel.lost = false;
        }

        // the mirror hangs on the front door: with the door gone it would float
        void TearOffMirror(CarPiece door, in ImpactEvent e)
        {
            if (door is not (CarPiece.DoorLeft or CarPiece.DoorRight)) return;
            var side = door == CarPiece.DoorLeft ? CarPiece.MirrorLeft : CarPiece.MirrorRight;
            var mirror = panels.Find(p => p.piece == side);
            if (mirror != null && !mirror.off && mirror.nodes != null) TearOff(mirror, e);
        }

        // the panel comes off as a loose piece that falls and tumbles: a split model's own nodes, else the body's faces there
        void TearOff(Panel panel, in ImpactEvent e)
        {
            using var _ = TearMarker.Auto();
            panel.off = true;
            CountLoss(false);
            // the piece is copied from the meshes: they must have the last dents
            foreach (var part in parts)
                if (panel.nodes == null || part.space && Under(part.space, panel.nodes)) Show(part);
            var world = transform.TransformPoint(panel.region.center);
            var piece = panel.nodes != null ? CopyNodes(panel, world) : CutPiece(panel, world);
            ShowInners();
            TearOffMirror(panel.piece, e);
            PieceLost?.Invoke(panel.piece, panel.region.center - bodyCentre);
            if (!piece) return;
            if (Quiet)
            {
                piece.AddComponent<LostPanel>(); // frees its meshes
                Destroy(piece);
                return;
            }

            var bounds = new Bounds();
            bool any = false;
            foreach (var r in piece.GetComponentsInChildren<Renderer>())
            {
                if (!any) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
                any = true;
            }
            // the box round the shell, thick enough to lie on the road rather than through it
            var collider = piece.AddComponent<BoxCollider>();
            var size = piece.transform.InverseTransformVector(bounds.size);
            collider.center = piece.transform.InverseTransformPoint(bounds.center);
            collider.size = new Vector3(Mathf.Max(Mathf.Abs(size.x), 0.08f), Mathf.Max(Mathf.Abs(size.y), 0.08f), Mathf.Max(Mathf.Abs(size.z), 0.08f));
            Vector3 outward = transform.TransformDirection((panel.region.center - bodyCentre).normalized);
            // a mirror or a lamp is a few kilos, a door or bonnet about ten
            float mass = Mathf.Clamp(bounds.size.magnitude * 6f, 2f, 10f);
            Launch(piece, collider, mass, outward * 2.5f + Vector3.up * 1.8f, Random.insideUnitSphere * 5f);
            if (TryGetComponent(out Fx.CarFx fx)) fx.PartBurst(world, outward);
            piece.AddComponent<LostPanel>().life = PieceLife;
            Keep(piece);
            var clip = Audio.SoundBank.ImpactClip(Audio.ImpactSound.Metal, Random.Range(0, Audio.SoundBank.ImpactVariants));
            Audio.OneShotPool.Play(clip, world, mass < 5f ? 0.6f : 0.9f, Random.Range(0.8f, 0.95f) * (mass < 5f ? 1.25f : 1f), true, 0, 60f);
        }

        // the panel's faces, as the body has them now (dents and all), become a loose piece; the body there sinks into a dark
        // bare cavity (the faces stay, sunk: the body is one shell, a hole would show the road through the car)
        GameObject CutPiece(Panel panel, Vector3 world)
        {
            var pieceMesh = new List<(Mesh mesh, Material[] materials, Matrix4x4 toWorld)>();
            foreach (var part in parts)
            {
                if (!part.space || part.bodyWeight != null || part.gone || !part.Own()) continue;
                var renderer = part.space.GetComponent<MeshRenderer>();
                if (!renderer) continue;
                var cut = Cut(part, panel, renderer.sharedMaterials, out var materials);
                if (cut) pieceMesh.Add((cut, materials, part.space.localToWorldMatrix));
            }
            if (pieceMesh.Count == 0) return null;
            var piece = new GameObject($"Lost{panel.piece}");
            piece.transform.SetPositionAndRotation(world, transform.rotation);
            foreach (var (mesh, materials, toWorld) in pieceMesh) AddShell(piece.transform, mesh, materials, toWorld);
            return piece;
        }

        // a split model's panel: a copy of its nodes as they are now (dents, scratches, cracked glass) falls off, the nodes
        // themselves are hidden until the car is mended; the body behind is modelled (a door shows the cabin, the rest a dark cavity), so it is left as it is
        GameObject CopyNodes(Panel panel, Vector3 world)
        {
            var piece = new GameObject($"Lost{panel.piece}");
            piece.transform.SetPositionAndRotation(world, transform.rotation);
            foreach (var node in panel.nodes)
            {
                if (!node || !node.gameObject.activeSelf) continue;
                var copy = Instantiate(node.gameObject, piece.transform, true);
                copy.name = node.name;
                foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    // copied, it still names the car's own mesh, and would take that with it
                    if (behaviour is OwnedMesh owned) owned.mesh = null;
                    Destroy(behaviour);
                }
                foreach (var c in copy.GetComponentsInChildren<Collider>(true)) Destroy(c);
                // its own meshes: the car's go back to stock when it is mended
                foreach (var filter in copy.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh) filter.sharedMesh = Instantiate(filter.sharedMesh);
                foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = piece.layer;
                // a tint set per renderer is not copied with it
                Renderer[] from = node.GetComponentsInChildren<Renderer>(true), to = copy.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < from.Length && i < to.Length; i++)
                {
                    if (!from[i].HasPropertyBlock()) continue;
                    tint ??= new MaterialPropertyBlock();
                    from[i].GetPropertyBlock(tint);
                    to[i].SetPropertyBlock(tint);
                }
            }
            ShowNodes(panel.nodes, false);
            if (piece.transform.childCount > 0) return piece;
            Destroy(piece);
            return null;
        }

        // hides or brings back a split panel's nodes; hidden ones take no dents
        void ShowNodes(List<Transform> nodes, bool on)
        {
            foreach (var node in nodes)
                if (node) node.gameObject.SetActive(on);
            foreach (var part in parts)
                if (part.space && Under(part.space, nodes)) part.gone = !on;
        }

        // the wheel comes off its hub and rolls away; the corner sits down on the hub (CarController.Wheel.lost)
        void LoseWheel(Panel panel)
        {
            int lostAlready = 0;
            foreach (var p in panels) if (p.wheel && p.off) lostAlready++;
            if (lostAlready >= MostWheelsLost) return;
            var root = panel.wheel;
            if (!root) return;
            panel.off = true;
            if (!car) car = GetComponent<CarController>();
            CarController.Wheel source = null;
            if (car) foreach (var w in car.Wheels) if (w.visual == root) source = w;
            if (source != null) source.lost = true;
            CountLoss(true);

            var piece = new GameObject($"Lost{panel.piece}");
            piece.transform.SetPositionAndRotation(root.position, transform.rotation);
            var toPiece = piece.transform.worldToLocalMatrix;
            var box = new Bounds();
            bool any = false;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh || filter.name is "WheelBlur" or "BrakeGlow") continue;
                if (!filter.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled) continue;
                AddShell(piece.transform, filter.sharedMesh, renderer.sharedMaterials, filter.transform.localToWorldMatrix);
                var b = filter.sharedMesh.bounds;
                var toHere = toPiece * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = toHere.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) box = new Bounds(corner, Vector3.zero); else box.Encapsulate(corner);
                    any = true;
                }
            }
            if (!Quiet && TryGetComponent(out Fx.CarFx wheelFx)) wheelFx.PartBurst(root.position, root.position - transform.position);
            hiddenWheels.Add((root, root.localScale));
            root.localScale = Vector3.zero;
            if (!any || Quiet)
            {
                Destroy(piece);
                return;
            }

            float radius = Mathf.Max(0.12f, Mathf.Max(box.extents.y, box.extents.z));
            float width = Mathf.Max(0.08f, box.size.x);
            var collider = piece.AddComponent<MeshCollider>();
            var tyre = Tyre(radius, width, box.center);
            collider.sharedMesh = tyre;
            collider.convex = true;
            Vector3 velocity = car ? car.Velocity : Vector3.zero;
            float side = Mathf.Sign(transform.InverseTransformPoint(root.position).x - bodyCentre.x);
            // spun as it was rolling, so it runs on down the road
            Vector3 roll = transform.right * (Vector3.Dot(velocity, transform.forward) / radius);
            Launch(piece, collider, 18f, transform.right * (side * 2.2f) + Vector3.up * 1.4f, roll + Random.insideUnitSphere * 2f);
            var lost = piece.AddComponent<LostPanel>();
            lost.life = PieceLife;
            lost.ownsMeshes = false;
            lost.colliderMesh = tyre;
            Keep(piece);
            var clip = Audio.SoundBank.ImpactClip(Audio.ImpactSound.Metal, Random.Range(0, Audio.SoundBank.ImpactVariants));
            Audio.OneShotPool.Play(clip, root.position, 1f, Random.Range(0.7f, 0.8f), true, 0, 70f);
        }

        static MeshRenderer AddShell(Transform piece, Mesh mesh, Material[] materials, Matrix4x4 toWorld)
        {
            var go = new GameObject("Shell");
            go.transform.SetParent(piece, false);
            // the shell sits where the body part sits, expressed under the piece
            var local = piece.worldToLocalMatrix * toWorld;
            go.transform.localPosition = local.GetColumn(3);
            go.transform.localRotation = local.rotation;
            go.transform.localScale = local.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            return r;
        }

        // leaves the car the way the car was going, thrown out from where it hung; never hits its own car
        void Launch(GameObject piece, Collider collider, float mass, Vector3 throwOut, Vector3 spin)
        {
            if (TryGetComponent(out CarDirt dirt)) dirt.LeaveOn(piece);
            var rb = piece.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.1f;
            rb.angularDamping = 0.4f;
            rb.maxAngularVelocity = 60f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            if (!car) car = GetComponent<CarController>();
            Vector3 carVelocity = car ? car.Velocity : Vector3.zero;
            // a blast flings them wide and high
            if (blastThrow > 0f)
            {
                throwOut = throwOut * (1f + 2.2f * blastThrow) + Vector3.up * (5f * blastThrow) + Random.insideUnitSphere * (2.5f * blastThrow);
                spin *= 1f + 1.5f * blastThrow;
            }
            rb.linearVelocity = carVelocity * 0.85f + throwOut;
            rb.angularVelocity = spin;
            foreach (var own in GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(collider, own);
            // wheels driving over it hear and feel metal
            var registry = DriveSurfaces.Registry;
            var metal = registry != null ? registry.Find("Metal") : null;
            if (metal != null) DriveSurfaceTag.Set(piece, metal);
        }

        static void Keep(GameObject piece)
        {
            pieces.Enqueue(piece);
            while (pieces.Count > MaxPieces)
            {
                var old = pieces.Dequeue();
                if (old) Destroy(old);
            }
        }

        // a closed cylinder along X for the lost wheel to roll on
        static Mesh Tyre(float radius, float width, Vector3 centre)
        {
            const int Sides = 14;
            var verts = new Vector3[Sides * 2];
            var tris = new List<int>();
            for (int i = 0; i < Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides;
                var ring = new Vector3(0f, Mathf.Sin(a) * radius, Mathf.Cos(a) * radius);
                verts[i] = centre + ring + Vector3.left * (width * 0.5f);
                verts[i + Sides] = centre + ring + Vector3.right * (width * 0.5f);
                int j = (i + 1) % Sides;
                tris.AddRange(new[] { i, j, i + Sides, j, j + Sides, i + Sides });
                if (i > 0 && i < Sides - 1)
                {
                    tris.AddRange(new[] { 0, i + 1, i });
                    tris.AddRange(new[] { Sides, Sides + i, Sides + i + 1 });
                }
            }
            var mesh = new Mesh { name = "LostWheel (collider)", vertices = verts };
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // faces of one body part inside the panel and facing out of it: copied into a mesh of their own, made bare on the body
        Mesh Cut(Part part, Panel panel, Material[] shared, out Material[] used)
        {
            used = null;
            var mesh = part.mesh;
            var toCar = transform.worldToLocalMatrix * part.space.localToWorldMatrix;
            part.Touch();
            var verts = part.moved;
            var normals = mesh.normals;
            var uv0 = new List<Vector2>();
            mesh.GetUVs(0, uv0);
            var keep = new Dictionary<int, int>();
            var newVerts = new List<Vector3>();
            var newNormals = new List<Vector3>();
            var newUv0 = new List<Vector2>();
            var newMask = new List<Vector2>();
            var subs = new List<List<int>>();
            var materials = new List<Material>();
            var inset = new HashSet<int>();
            var three = new int[3];

            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var m = sub < shared.Length ? shared[sub] : null;
                if (m && IsGlass(m.name)) continue;
                var tris = mesh.GetTriangles(sub);
                List<int> taken = null;
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    var pa = toCar.MultiplyPoint3x4(verts[a]);
                    var pb = toCar.MultiplyPoint3x4(verts[b]);
                    var pc = toCar.MultiplyPoint3x4(verts[c]);
                    var mid = (pa + pb + pc) / 3f;
                    if (!panel.region.Contains(mid)) continue;
                    var n = Vector3.Cross(pb - pa, pc - pa);
                    if (n.sqrMagnitude < 1e-12f) continue;
                    n.Normalize();
                    var away = panel.facing != Vector3.zero ? panel.facing : (mid - bodyCentre).normalized;
                    if (Vector3.Dot(n, away) < 0.3f) continue;
                    taken ??= new List<int>();
                    three[0] = a; three[1] = b; three[2] = c;
                    foreach (int i in three)
                    {
                        if (!keep.TryGetValue(i, out int j))
                        {
                            j = newVerts.Count;
                            keep[i] = j;
                            newVerts.Add(verts[i]);
                            newNormals.Add(i < normals.Length ? normals[i] : Vector3.up);
                            newUv0.Add(i < uv0.Count ? uv0[i] : Vector2.zero);
                            newMask.Add(part.mask != null && i < part.mask.Count ? part.mask[i] : Vector2.zero);
                        }
                        taken.Add(j);
                        inset.Add(i);
                    }
                }
                if (taken == null) continue;
                subs.Add(taken);
                materials.Add(m);
            }
            if (subs.Count == 0) return null;

            // the body under it: a dark bare cavity, well in
            var inward = part.space.InverseTransformDirection(transform.TransformDirection(-(panel.region.center - bodyCentre).normalized));
            foreach (int i in inset)
            {
                part.moved[i] += inward * BareInset;
                if (part.mask != null && i < part.mask.Count) part.mask[i] = new Vector2(1f, Mathf.Max(part.mask[i].y, BareSoot));
            }
            mesh.vertices = part.moved;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (part.mask != null) mesh.SetUVs(3, part.mask);

            var cut = new Mesh { name = $"{panel.piece} (lost)" };
            if (newVerts.Count > 65000) cut.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            cut.SetVertices(newVerts);
            cut.SetNormals(newNormals);
            cut.SetUVs(0, newUv0);
            cut.SetUVs(3, newMask);
            cut.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) cut.SetTriangles(subs[i], i);
            cut.RecalculateBounds();
            used = materials.ToArray();
            return cut;
        }
    }

    /// <summary>A panel or wheel lying where it fell: clatters when hit, gives a car running into it a small jolt,
    /// and after its life sinks into the ground and is gone.</summary>
    public sealed class LostPanel : MonoBehaviour
    {
        const float ClatterSpeed = 2f;   // m/s: slower knocks are silent
        const float JoltSpeed = 4f;      // m/s: a car slower than this just nudges it

        public float life = 25f;
        public bool ownsMeshes = true;   // a panel's shell is cut for it; a wheel's are the car model's own
        public Mesh colliderMesh;
        public Audio.ImpactSound sound = Audio.ImpactSound.Metal;
        public bool hideOnly;            // map decor: switched off, not destroyed, in case something in the map still holds it
        float born, clattered = float.NegativeInfinity;

        void Start() => born = Time.time;

        void Update()
        {
            float age = Time.time - born;
            if (age < life) return;
            if (TryGetComponent(out Rigidbody rb) && !rb.isKinematic)
            {
                rb.isKinematic = true;
                foreach (var c in GetComponents<Collider>()) c.enabled = false;
            }
            transform.position += Vector3.down * (0.4f * Time.deltaTime);
            if (age <= life + 2.5f) return;
            if (hideOnly)
            {
                gameObject.SetActive(false);
                Destroy(this);
            }
            else Destroy(gameObject);
        }

        void OnCollisionEnter(Collision collision)
        {
            float speed = collision.relativeVelocity.magnitude;
            if (speed < ClatterSpeed || collision.contactCount == 0 || Time.time - clattered < 0.15f) return;
            clattered = Time.time;
            Vector3 point = collision.GetContact(0).point;
            var clip = Audio.SoundBank.ImpactClip(sound, Random.Range(0, Audio.SoundBank.ImpactVariants));
            float volume = 0.15f + 0.6f * Mathf.InverseLerp(ClatterSpeed, 18f, speed);
            Audio.OneShotPool.Play(clip, point, volume, Random.Range(1.05f, 1.3f), true, 0, 45f);

            // a car running into it: the piece is knocked up ahead of it and the car hops a little where it met it
            var body = collision.rigidbody;
            if (!body || speed < JoltSpeed || body.isKinematic || !body.TryGetComponent(out CarController car) || !car.Simulate) return;
            if (TryGetComponent(out Rigidbody own)) own.AddForce(Vector3.up * Mathf.Min(speed * 0.25f, 4f), ForceMode.VelocityChange);
            float hop = Mathf.Min(0.2f + speed * 0.015f, 0.55f);
            body.AddForceAtPosition(Vector3.up * (hop * body.mass), point, ForceMode.Impulse);
        }

        void OnDestroy()
        {
            if (colliderMesh) Destroy(colliderMesh);
            if (!ownsMeshes) return;
            foreach (var f in GetComponentsInChildren<MeshFilter>())
                if (f.sharedMesh) Destroy(f.sharedMesh);
        }
    }
}
