using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;
using L = CarParty.Modes.RedLightMuseumLayout;

namespace CarParty.Modes
{
    /// <summary>
    /// Builds Gece Müzesi on every machine alike: a closed building (walls up to a roof, one floor and one ceiling
    /// collider, so there is no way out of it) with marble floors, moon through real holes in the roof, three themed
    /// corridors per gallery with doorways between them, checkpoint halls with a giant night guard each and a lit
    /// atrium past the finish. Floor heights: rugs +0.02, lines +0.03, stars +0.035, yellow lines +0.04.
    /// </summary>
    public sealed class RedLightMuseumArena
    {
        /// <summary>The moon: its angles light the floor through the skylights, and the shafts lean the same way.</summary>
        static readonly Vector3 MoonAngles = new(64f, -32f, 0f);

        const float WallHeight = 14.3f, DividerHeight = 5f, RoofUnder = 13f, RoofDepth = 1f;
        const float FloorDepth = 0.4f, PillarHeight = 13.1f;
        // Free-standing pillars keep to the walls of a three-corridor room: inside this they would stand under a skylight.
        const float PillarSide = 19.2f;

        const string Prefix = "RedLightMuseum";

        static readonly Color Marble = new(0.93f, 0.93f, 0.92f);
        static readonly Color Plaster = new(0.81f, 0.78f, 0.71f);
        static readonly Color Oak = new(0.27f, 0.2f, 0.12f);
        static readonly Color Bone = new(0.85f, 0.78f, 0.62f);
        static readonly Color Brass = new(0.71f, 0.54f, 0.13f);
        static readonly Color NightBlue = new(0.09f, 0.14f, 0.22f);
        static readonly Color RugDino = new(0.369f, 0.42f, 0.235f);
        static readonly Color RugSpace = new(0.102f, 0.18f, 0.302f);
        static readonly Color RugEgypt = new(0.639f, 0.553f, 0.243f);
        static readonly Color Star = new(0.941f, 0.902f, 0.816f);
        static readonly Color Line = new(0.941f, 0.925f, 0.878f);
        static readonly Color CheckpointLine = new(0.95f, 0.8f, 0.2f);
        static readonly Color GreenLamp = new(0.25f, 1f, 0.4f), AmberLamp = new(1f, 0.78f, 0.15f), RedLamp = new(1f, 0.18f, 0.12f);

        enum Theme { Dinosaur, Space, Egypt }

        // The corridors of each gallery, from its left to its right: never the same way round twice in a row.
        static readonly Theme[][] Order =
        {
            new[] { Theme.Dinosaur, Theme.Space, Theme.Egypt },
            new[] { Theme.Space, Theme.Egypt, Theme.Dinosaur },
            new[] { Theme.Egypt, Theme.Dinosaur, Theme.Space },
            new[] { Theme.Dinosaur, Theme.Egypt, Theme.Space },
        };

        readonly Transform root;
        readonly L route;
        readonly RedLightMuseumRig rig;
        readonly FlatMarks marks = new();
        readonly List<Vector3> shaftVertices = new();
        readonly List<Color> shaftColours = new();
        readonly List<int> shaftTriangles = new();

        /// <summary>The materials the mode's own light code colours (its lamps, rails and watcher's eyes).</summary>
        public Material[] Lamps { get; }
        public Material Rail { get; }
        public Material Eye { get; }

        Material beamMaterial, textMaterial;
        Mesh coneMesh;

        public RedLightMuseumArena(Transform root, L route)
        {
            this.root = root;
            this.route = route;
            rig = root.gameObject.AddComponent<RedLightMuseumRig>();
            Rail = ArenaKit.Fade(GreenLamp);
            Eye = ArenaKit.Fade(RedLamp);
            Lamps = new[] { ArenaKit.Fade(RedLamp), ArenaKit.Fade(AmberLamp), ArenaKit.Fade(GreenLamp) };
            Build();
        }

        // ================= The building =================

        void Build()
        {
            MakeBeamAssets();
            Shell();
            OuterWalls();
            for (int g = 0; g < L.Galleries; g++) Gallery(g);
            for (int hall = 1; hall < L.Galleries; hall++) Hall(hall);
            Foyer();
            Atrium();
            marks.Build(root);
            BuildShafts();
            Atmosphere();
        }

        // One floor and one ceiling collider over the whole plan (no seams to catch a wheel on), and the ground far under.
        void Shell()
        {
            Vector3 middle = route.Middle;
            Hidden("FloorCollider", middle + Vector3.down * 0.5f, new Vector3(210f, 1f, 260f), Prefix + "Floor", Marble);
            Hidden("CeilingCollider", middle + Vector3.up * (RoofUnder + RoofDepth * 0.5f), new Vector3(210f, RoofDepth, 260f), Prefix + "Roof", Oak);
            ArenaKit.Box(root, "Ground", middle + Vector3.down * 40f, new Vector3(700f, 1f, 700f), NightBlue, collider: false);
        }

        void OuterWalls()
        {
            var line = L.Outline;
            for (int i = 0; i < line.Length; i++)
            {
                Vector2 a = line[i], b = line[(i + 1) % line.Length], next = line[(i + 2) % line.Length];
                Vector2 d = (b - a).normalized, turn = (next - b).normalized;
                float cross = d.x * turn.y - d.y * turn.x;
                // A right turn is an outer corner: this wall runs on across the next one's end. A left turn is an inner
                // corner: it stops at the next wall's back. Either way no two walls share a face.
                float length = (b - a).magnitude + (cross < 0f ? 1.2f : -1.2f);
                Vector2 outward = new(-d.y, d.x);
                float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 20f));
                float each = length / pieces;
                for (int k = 0; k < pieces; k++)
                {
                    Vector2 middle = a + d * ((k + 0.5f) * each) + outward * 0.6f;
                    ArenaKit.Box(root, "Wall", route.Plan(middle, WallHeight * 0.5f), new Vector3(1.2f, WallHeight, each), Plaster,
                        Quaternion.Euler(0f, yaw, 0f), art: Prefix + "WallTall");
                }
                // The light rail along the inside, showing the light from anywhere.
                Vector2 railMiddle = (a + b) * 0.5f + outward * (-0.04f + 0f);
                var rail = ArenaKit.Box(root, "LightRail", route.Plan(railMiddle, 4.45f), new Vector3(0.24f, 0.12f, (b - a).magnitude), Color.white,
                    Quaternion.Euler(0f, yaw, 0f), collider: false);
                rail.GetComponent<Renderer>().sharedMaterial = Rail;
            }
        }

        // ================= A gallery =================

        void Gallery(int g)
        {
            float yaw = route.Yaw(g);
            var facing = route.Facing(g);
            for (int k = 0; k < 3; k++)
                Slabs(route.At(g, 10f + k * 20f, 0f), 20f, yaw);

            // The two dividing walls, a doorway in each: not opposite each other, the other way round on the next gallery.
            for (int side = -1; side <= 1; side += 2)
            {
                float t = side * L.DividerAxis;
                int door = (side < 0) == (g % 2 == 0) ? 2 : 4;
                for (int k = 0; k < 6; k++)
                {
                    float s = 5f + k * 10f;
                    Vector3 at = route.At(g, s, t, DividerHeight * 0.5f);
                    if (k != door)
                    {
                        ArenaKit.Box(root, "Divider", at, new Vector3(1.2f, DividerHeight, 10f), Plaster, facing, art: Prefix + "Wall");
                        continue;
                    }
                    Decor("Doorway", at, new Vector3(1.2f, DividerHeight, 10f), Plaster, facing, Prefix + "Doorway");
                    foreach (float jamb in new[] { -4.5f, 4.5f })
                        Hidden("DoorJamb", route.At(g, s + jamb, t, DividerHeight * 0.5f), new Vector3(1.2f, DividerHeight, 1f), Prefix + "Doorway", Plaster, facing);
                }
                var rail = ArenaKit.Box(root, "LightRail", route.At(g, L.GalleryLength * 0.5f, t, DividerHeight + 0.05f), new Vector3(0.5f, 0.16f, L.GalleryLength),
                    Color.white, facing, collider: false);
                rail.GetComponent<Renderer>().sharedMaterial = Rail;
            }

            for (int c = 0; c < 3; c++)
                Corridor(g, L.CorridorSide(c), Order[g][c]);

            // The next hall's signal, on its far wall over the dividers: seen from every corridor of this gallery. After
            // the last gallery, hung over the finish line.
            if (g < L.Galleries - 1)
                Signal(route.Hall(g + 1) + route.Heading(g) * (L.InnerHalf - 1f) + Vector3.up * 8.6f, yaw + 180f);
            else
            {
                Signal(route.At(g, L.GalleryLength, 0f, 8.8f), yaw + 180f);
                ArenaKit.Box(root, "SignalRod", route.At(g, L.GalleryLength, 0f, (12.7f + RoofUnder) * 0.5f), new Vector3(0.14f, RoofUnder - 12.7f, 0.14f), Brass, collider: false);
            }
        }

        void Corridor(int g, float axis, Theme theme)
        {
            Rug(g, axis, theme);
            Banner(g, axis, theme);
            switch (theme)
            {
                case Theme.Dinosaur: Dinosaurs(g, axis); break;
                case Theme.Space: SpaceRoom(g, axis); break;
                default: EgyptRoom(g, axis); break;
            }
        }

        void Rug(int g, float axis, Theme theme)
        {
            Color rug = theme switch { Theme.Dinosaur => RugDino, Theme.Space => RugSpace, _ => RugEgypt };
            float yaw = route.Yaw(g);
            marks.Add(rug, route.At(g, L.GalleryLength * 0.5f, axis, 0.02f), 5f, L.GalleryLength - 0.6f, yaw);
            if (theme != Theme.Space) return;
            var random = new System.Random(211 + g * 17);
            for (int i = 0; i < 40; i++)
            {
                float s = 1f + (float)random.NextDouble() * (L.GalleryLength - 2f);
                float t = axis + ((float)random.NextDouble() - 0.5f) * 4.4f;
                marks.Add(Star, route.At(g, s, t, 0.035f), 0.12f, 0.12f, yaw);
            }
        }

        void Banner(int g, float axis, Theme theme)
        {
            (string text, Color colour) = theme switch
            {
                Theme.Dinosaur => ("DİNOZORLAR", new Color(0.3f, 0.42f, 0.2f)),
                Theme.Space => ("UZAY", new Color(0.12f, 0.2f, 0.4f)),
                _ => ("MISIR", new Color(0.64f, 0.5f, 0.15f)),
            };
            var facing = route.Facing(g);
            Vector3 at = route.At(g, 1.5f, axis, 6.8f);
            ArenaKit.Box(root, "Banner", at, new Vector3(9f, 1.8f, 0.15f), colour, facing, collider: false);
            ArenaKit.Box(root, "BannerRod", route.At(g, 1.5f, axis, 7.7f + (RoofUnder - 7.7f) * 0.5f), new Vector3(0.1f, RoofUnder - 7.7f, 0.1f), Brass, facing, collider: false);
            Text("BannerText", at - route.Heading(g) * 0.14f, facing, text, 0.15f, new Color(0.98f, 0.94f, 0.82f));
        }

        // A label hidden behind what stands before it: the kit's own draws on top of everything, and in here it would show
        // every room's name through the walls.
        void Text(string name, Vector3 at, Quaternion facing, string text, float size, Color colour)
        {
            var label = ArenaKit.Label(root, name, at, facing, text, size, colour);
            if (!textMaterial)
            {
                var shader = Shader.Find("CarParty/Text3D");
                if (shader) textMaterial = rig.Own(new Material(shader) { mainTexture = label.font.material.mainTexture });
            }
            if (textMaterial) label.GetComponent<MeshRenderer>().sharedMaterial = textMaterial;
        }

        // A marble column on its foot, up into the roof.
        void Pillar(Vector3 foot) =>
            ArenaKit.Box(root, "Pillar", foot + Vector3.up * (PillarHeight * 0.5f), new Vector3(1.8f, PillarHeight, 1.8f), Marble, art: Prefix + "Pillar");

        // The great skeleton down the middle: quick lanes either side; a fossil case at each end to steer round.
        void Dinosaurs(int g, float axis)
        {
            var facing = route.Facing(g);
            Skeleton(g, 30f, axis, 1f, route.Yaw(g));
            foreach (float s in new[] { 25.5f, 34.5f })
                foreach (float k in new[] { -2.75f, 2.75f })
                    Decor("Rope", route.At(g, s, axis + k, 0.55f), new Vector3(0.5f, 1.1f, 9f), Brass, facing, Prefix + "Rope");
            ArenaKit.Box(root, "Case", route.At(g, 8f, axis + 3.6f, 0.75f), new Vector3(3f, 1.5f, 2f), Oak, facing, art: Prefix + "CaseFossil");
            ArenaKit.Box(root, "Case", route.At(g, 52f, axis - 3.6f, 0.75f), new Vector3(3f, 1.5f, 2f), Oak, facing, art: Prefix + "CaseFossil");
            Lamp(route.At(g, 30f, axis, 9.5f), new Color(1f, 0.82f, 0.56f), 34f, 100f, true);
        }

        void Skeleton(int g, float along, float side, float scale, float yaw)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            Decor("Skeleton", route.At(g, along, side, 4.5f * scale), new Vector3(6f, 9f, 20f) * scale, Bone, rotation, Prefix + "Skeleton");
            // Its collider: the plinth with the rope round it (the head and tail hang out over the lanes, above a car).
            Hidden("SkeletonPlinth", route.At(g, along, side, 1.5f), new Vector3(5.8f * scale, 3f, 19f * scale), Prefix + "Skeleton", Bone, rotation);
        }

        // Rope pens on the sides, by turns: a rocket, moon rock, moon rock, the lane weaving between; planets overhead.
        void SpaceRoom(int g, float axis)
        {
            float first = g % 2 == 0 ? 1f : -1f;
            var facing = route.Facing(g);
            Pen(g, axis, first, 8f, 18f);
            Pen(g, axis, -first, 30f, 40f);
            Pen(g, axis, first, 50f, 58f);
            ArenaKit.Box(root, "Rocket", route.At(g, 13f, axis + first * 4f, 5.5f), new Vector3(3.6f, 11f, 3.6f), Marble, facing, art: Prefix + "Rocket");
            ArenaKit.Box(root, "Case", route.At(g, 35f, axis - first * 4f, 0.75f), new Vector3(3f, 1.5f, 2f), Oak, facing, art: Prefix + "CaseMoon");
            ArenaKit.Box(root, "Case", route.At(g, 54f, axis + first * 4f, 0.75f), new Vector3(3f, 1.5f, 2f), Oak, facing, art: Prefix + "CaseMoon");
            Planet(route.At(g, 25f, axis, 9.6f), new Vector3(7f, 3.2f, 7f), Prefix + "PlanetRing", 14f + g * 3f);
            Planet(route.At(g, 44f, axis, 9.8f), new Vector3(4f, 4f, 4f), Prefix + "PlanetBall", -22f);
            Lamp(route.At(g, 30f, axis, 10f), new Color(0.58f, 0.68f, 1f), 34f, 110f, false);
        }

        void Pen(int g, float axis, float side, float s0, float s1)
        {
            float inner = axis + side * 1.5f, outer = axis + side * 6.2f;
            Rope(g, s0, inner, s1, inner);
            Rope(g, s0, inner, s0, outer);
            Rope(g, s1, inner, s1, outer);
        }

        void Rope(int g, float s0, float t0, float s1, float t1)
        {
            Vector3 a = route.At(g, s0, t0), b = route.At(g, s1, t1);
            Vector3 d = b - a;
            ArenaKit.Box(root, "Rope", (a + b) * 0.5f + Vector3.up * 0.55f, new Vector3(0.5f, 1.1f, d.magnitude), Brass, Quaternion.LookRotation(d), art: Prefix + "Rope");
        }

        void Planet(Vector3 at, Vector3 size, string art, float speed)
        {
            if (!ArenaKit.HasModel(art)) return;
            var ball = ArenaKit.Box(root, "Planet", at, size, Marble, collider: false, art: art);
            rig.AddSpinner(ball.transform, speed);
            float top = at.y + size.y * 0.5f - route.Origin.y;
            ArenaKit.Box(root, "PlanetWire", new Vector3(at.x, route.Origin.y + (top + RoofUnder) * 0.5f, at.z), new Vector3(0.06f, RoofUnder - top, 0.06f), Oak, collider: false);
        }

        // Lotus columns along the walls and show cases down the middle, by turns: the tight, twisting way. An obelisk at the end.
        void EgyptRoom(int g, float axis)
        {
            var facing = route.Facing(g);
            foreach (float s in new[] { 5f, 15f, 35f })
                foreach (float k in new[] { -4.7f, 4.7f })
                    ArenaKit.Box(root, "Column", route.At(g, s, axis + k, 4f), new Vector3(1.8f, 8f, 1.8f), Plaster, facing, art: Prefix + "EgyptColumn");
            var lengthways = Quaternion.Euler(0f, route.Yaw(g) + 90f, 0f);
            float k2 = -1.6f;
            foreach (float s in new[] { 10f, 20f, 30f, 40f, 50f })
            {
                ArenaKit.Box(root, "Case", route.At(g, s, axis + k2, 0.75f), new Vector3(3f, 1.5f, 2f), Oak, lengthways, art: Prefix + "Case");
                k2 = -k2;
            }
            ArenaKit.Box(root, "Obelisk", route.At(g, 55.5f, axis, 4.5f), new Vector3(2.4f, 9f, 2.4f), Plaster, facing, art: Prefix + "Obelisk");
            foreach (float s in new[] { 12f, 38f, 52f })
                foreach (float side in new[] { -1f, 1f })
                    ArenaKit.Box(root, "Sarcophagus", route.At(g, s, axis + side * 5.95f, 1.8f), new Vector3(1.6f, 3.6f, 1f), Brass,
                        Quaternion.LookRotation(route.Right(g) * -side), art: Prefix + "Sarcophagus");
            Lamp(route.At(g, 30f, axis, 9f), new Color(1f, 0.72f, 0.36f), 34f, 100f, true);
        }

        // ================= A checkpoint hall =================

        void Hall(int hall)
        {
            Vector3 middle = route.Hall(hall);
            Decor("HallFloor", middle + Vector3.down * (FloorDepth * 0.5f), new Vector3(L.HallSide, FloorDepth, L.HallSide), Marble, Quaternion.identity, Prefix + "HallFloor");
            Vector3 roofAt = middle + Vector3.up * (RoofUnder + RoofDepth * 0.5f);
            Decor("HallRoof", roofAt, new Vector3(L.HallSide, RoofDepth, L.HallSide), Oak, Quaternion.identity, Prefix + "HallRoof");
            // The lantern's moon, and the four small ones in its corners (see the model).
            Shaft(middle, 8f, 8f, 0f);
            foreach (float a in new[] { -13f, 13f })
                foreach (float b in new[] { -13f, 13f })
                    Shaft(middle + new Vector3(a, 0f, b), 3f, 3f, 0f);

            // The yellow line across the hall's door: passing it is the checkpoint. A chequered flag at each wall.
            int g = hall - 1;
            marks.Add(CheckpointLine, route.At(g, L.GalleryLength, 0f, 0.04f), L.InnerHalf * 2f, 0.6f, route.Yaw(g));
            foreach (float side in new[] { -1f, 1f })
                CheckpointFlag(g, side);

            // The guard in the corner the route turns round, seeing down both galleries; a rope round him, columns by him.
            Vector3 outer = route.HallOuter(hall);
            Vector3 corner = middle + new Vector3(outer.x * (L.InnerHalf - 4.2f), 0f, outer.z * (L.InnerHalf - 4.2f));
            Guard(corner, Quaternion.LookRotation(-outer), 1f, 46f);
            const float Fence = 13.2f, Reach = L.InnerHalf - 0.3f;
            Vector3 at(float u, float v) => middle + new Vector3(outer.x * u, 0f, outer.z * v);
            HallRope(at(Fence, Reach), at(Fence, Fence));
            HallRope(at(Fence, Fence), at(Reach, Fence));
            foreach (float v in new[] { -7f, 3f })
            {
                Pillar(at(L.InnerHalf - 1.8f, v));
                Pillar(at(v, L.InnerHalf - 1.8f));
            }
            Lamp(middle + Vector3.up * 11f, new Color(1f, 0.86f, 0.66f), 42f, 240f, true);
        }

        void HallRope(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            ArenaKit.Box(root, "Rope", (a + b) * 0.5f + Vector3.up * 0.55f, new Vector3(0.5f, 1.1f, d.magnitude), Brass, Quaternion.LookRotation(d), art: Prefix + "Rope");
        }

        void CheckpointFlag(int g, float side)
        {
            var facing = route.Facing(g);
            float t = side * (L.InnerHalf - 0.5f);
            ArenaKit.Box(root, "CheckpointPost", route.At(g, L.GalleryLength, t, 3.2f), new Vector3(0.3f, 4f, 0.3f), new Color(0.15f, 0.15f, 0.17f), facing, collider: false);
            for (int k = 0; k < 4; k++)
                for (int r = 0; r < 2; r++)
                    ArenaKit.Box(root, "CheckpointFlag", route.At(g, L.GalleryLength, t - side * (0.5f + k * 0.5f), 4.6f + r * 0.5f), new Vector3(0.5f, 0.5f, 0.05f),
                        (k + r) % 2 == 0 ? Color.white : new Color(0.1f, 0.1f, 0.1f), facing, collider: false);
        }

        // ================= The foyer and the atrium =================

        void Foyer()
        {
            const int G = 0;
            foreach (float s in new[] { -7.5f, -22.5f })
                Slabs(route.At(G, s, 0f), 15f, 0f);
            marks.Add(Line, route.At(G, 0f, 0f, 0.03f), L.InnerHalf * 2f, 0.8f);
            ArenaKit.Box(root, "Desk", route.At(G, -26.5f, 0f, 0.65f), new Vector3(8f, 1.3f, 2.4f), Oak, art: Prefix + "Desk");
            foreach (float t in new[] { -PillarSide, PillarSide })
                Pillar(route.At(G, -25f, t));
            // The museum's name, over the three corridors.
            Vector3 sign = route.At(G, -0.8f, 0f, 9.6f);
            ArenaKit.Box(root, "Sign", sign, new Vector3(24f, 2.6f, 0.2f), new Color(0.48f, 0.13f, 0.14f), collider: false);
            foreach (float t in new[] { -10f, 10f })
                ArenaKit.Box(root, "SignRod", route.At(G, -0.8f, t, 10.9f + (RoofUnder - 10.9f) * 0.5f), new Vector3(0.1f, RoofUnder - 10.9f, 0.1f), Brass, collider: false);
            Text("SignText", sign + Vector3.back * 0.2f, Quaternion.identity, "GECE MÜZESİ", 0.28f, new Color(0.98f, 0.9f, 0.62f));
            Lamp(route.At(G, -14f, 0f, 10.5f), new Color(1f, 0.86f, 0.66f), 38f, 180f, false);
        }

        void Atrium()
        {
            const int G = L.Galleries - 1;
            float start = L.GalleryLength;
            float each = L.AtriumLength / 4f;
            for (int k = 0; k < 4; k++)
                Slabs(route.At(G, start + (k + 0.5f) * each, 0f), each, route.Yaw(G));

            // The finish line: a chequered band across, the first thing past the last gallery.
            int squares = 16;
            float width = L.InnerHalf * 2f / squares;
            for (int k = 0; k < squares; k++)
                for (int row = 0; row < 2; row++)
                    marks.Add((k + row) % 2 == 0 ? Color.white : Color.black,
                        route.At(G, start + (row + 0.5f) * 1.25f, -L.InnerHalf + (k + 0.5f) * width, 0.03f), 1.25f, width);

            // The great guard at the far end, the great skeleton (head to the cars) and a rocket either side of the way.
            Guard(route.At(G, start + 75f, 0f), route.Facing(G) * Quaternion.Euler(0f, 180f, 0f), 1.3f, 74f);
            HallRope(route.At(G, start + 66f, -6f), route.At(G, start + 66f, 6f));
            Skeleton(G, start + 36f, -13f, 1.25f, route.Yaw(G) + 180f);
            ArenaKit.Box(root, "Rocket", route.At(G, start + 36f, 13f, 5.5f), new Vector3(3.6f, 11f, 3.6f), Marble, art: Prefix + "Rocket");
            Rope(G, start + 31f, 9f, start + 41f, 9f);
            Planet(route.At(G, start + 48f, 0f, 9.6f), new Vector3(7f, 3.2f, 7f), Prefix + "PlanetRing", 11f);
            foreach (float t in new[] { -13f, 13f })
                ArenaKit.Box(root, "Obelisk", route.At(G, start + 70f, t, 4.5f), new Vector3(2.4f, 9f, 2.4f), Plaster, art: Prefix + "Obelisk");
            foreach (float s in new[] { 12f, 58f })
                foreach (float t in new[] { -PillarSide, PillarSide })
                    Pillar(route.At(G, start + s, t));
            Lamp(route.At(G, start + 36f, 0f, 11f), new Color(1f, 0.86f, 0.66f), 48f, 300f, true);
        }

        // ================= The guard =================

        void Guard(Vector3 foot, Quaternion facing, float scale, float beamLength)
        {
            ArenaKit.Box(root, "Guard", foot + Vector3.up * 3.85f * scale, new Vector3(4f, 7.7f, 4f) * scale, new Color(0.15f, 0.2f, 0.35f), facing, art: Prefix + "Guard");

            var head = new GameObject("GuardNeck").transform;
            head.SetParent(root, false);
            head.SetPositionAndRotation(foot + Vector3.up * 7.62f * scale, facing);
            var skull = ArenaKit.Box(head, "GuardHead", head.position + Vector3.up * 0.7f * scale, new Vector3(1.4f, 1.4f, 1.7f) * scale, new Color(0.98f, 0.86f, 0.74f), facing,
                collider: false, art: Prefix + "GuardHead");
            skull.transform.localRotation = Quaternion.identity;
            foreach (float s in new[] { -1f, 1f })
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(eye.GetComponent<Collider>());
                eye.name = "GuardEye";
                eye.transform.SetParent(head, false);
                eye.transform.localPosition = new Vector3(s * 0.2f * scale, 0.5f * scale, 0.5f * scale);
                eye.transform.localScale = Vector3.one * 0.14f * scale;
                var look = eye.GetComponent<Renderer>();
                look.sharedMaterial = Eye;
                look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var arm = new GameObject("GuardShoulder").transform;
            arm.SetParent(root, false);
            arm.SetPositionAndRotation(foot + facing * new Vector3(1.55f, 6.6f, 0f) * scale, facing);
            var limb = ArenaKit.Box(arm, "GuardArm", arm.position + facing * Vector3.forward * 1.7f * scale, new Vector3(1f, 1f, 3.4f) * scale, new Color(0.15f, 0.2f, 0.35f), facing,
                collider: false, art: Prefix + "GuardArm");
            limb.transform.localRotation = Quaternion.identity;

            Vector3 tip = new(0f, 0f, 3.45f * scale);
            var cone = new GameObject("GuardBeam");
            cone.transform.SetParent(arm, false);
            cone.transform.localPosition = tip;
            cone.transform.localScale = Vector3.one * beamLength;
            cone.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            var renderer = cone.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = beamMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.enabled = false;

            var lamp = new GameObject("GuardLamp").AddComponent<Light>();
            lamp.transform.SetParent(arm, false);
            lamp.transform.localPosition = tip;
            lamp.type = LightType.Spot;
            lamp.spotAngle = 34f;
            lamp.innerSpotAngle = 18f;
            lamp.range = beamLength;
            lamp.color = new Color(1f, 0.92f, 0.7f);
            lamp.shadows = LightShadows.None;
            lamp.intensity = 0f;
            lamp.enabled = false;

            // Start away from the cars, the flashlight down (the rig eases from here).
            head.localRotation = Quaternion.Euler(0f, 165f, 0f) * Quaternion.identity;
            arm.localRotation = Quaternion.Euler(58f, 0f, 0f);
            // The rig works in the local frames, so the facing has to be on a parent: both pivots hang off one.
            var body = new GameObject("GuardFrame").transform;
            body.SetParent(root, false);
            body.SetPositionAndRotation(foot, facing);
            head.SetParent(body, true);
            arm.SetParent(body, true);
            head.localPosition = Vector3.up * 7.62f * scale;
            head.localRotation = Quaternion.Euler(0f, 165f, 0f);
            arm.localPosition = new Vector3(1.55f, 6.6f, 0f) * scale;
            arm.localRotation = Quaternion.Euler(58f, 0f, 0f);
            rig.AddGuard(head, arm, lamp, renderer);
        }

        void MakeBeamAssets()
        {
            beamMaterial = rig.Own(ArenaKit.Fade(new Color(1f, 0.93f, 0.68f, 0f)));
            beamMaterial.SetFloat("_Cull", 0f); // seen from inside too
            rig.UseBeam(beamMaterial);

            // A cone along +Z from the origin, one unit long, bright at the lens and gone at its far end.
            const int Sides = 18;
            float radius = Mathf.Tan(15f * Mathf.Deg2Rad);
            var vertices = new Vector3[Sides * 2];
            var colours = new Color[Sides * 2];
            var triangles = new int[Sides * 6];
            for (int i = 0; i < Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides;
                vertices[i] = new Vector3(Mathf.Cos(a) * 0.012f, Mathf.Sin(a) * 0.012f, 0f);
                vertices[Sides + i] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 1f);
                colours[i] = new Color(1f, 1f, 1f, 0.42f);
                colours[Sides + i] = new Color(1f, 1f, 1f, 0f);
                int j = (i + 1) % Sides;
                triangles[i * 6] = i;
                triangles[i * 6 + 1] = Sides + i;
                triangles[i * 6 + 2] = Sides + j;
                triangles[i * 6 + 3] = i;
                triangles[i * 6 + 4] = Sides + j;
                triangles[i * 6 + 5] = j;
            }
            coneMesh = rig.Own(new Mesh { name = "GuardBeam", vertices = vertices, colors = colours, triangles = triangles });
            coneMesh.RecalculateBounds();
        }

        // ================= Pieces =================

        // A floor piece and the roof piece over it, with the moon coming down through its three skylights.
        void Slabs(Vector3 at, float length, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Decor("Floor", at + Vector3.down * (FloorDepth * 0.5f), new Vector3(L.HallSide, FloorDepth, length), Marble, turn, Prefix + "Floor");
            Decor("Roof", at + Vector3.up * (RoofUnder + RoofDepth * 0.5f), new Vector3(L.HallSide, RoofDepth, length), Oak, turn, Prefix + "Roof");
            float halfLength = 6f * length / 20f;
            Vector3 right = turn * Vector3.right;
            for (int c = 0; c < 3; c++)
                Shaft(at + right * L.CorridorSide(c), yaw == 0f ? 4f : halfLength, yaw == 0f ? halfLength : 4f, 0f);
        }

        // A faint leaning shaft of moon from a skylight (halves in x and z around the point on the floor below it) to the floor.
        void Shaft(Vector3 under, float halfX, float halfZ, float y)
        {
            Vector3 moon = Quaternion.Euler(MoonAngles) * Vector3.forward;
            Vector3 lean = moon * (RoofUnder / -moon.y);
            Vector3 top = under + Vector3.up * (RoofUnder + y);
            Vector3 x = Vector3.right * halfX, z = Vector3.forward * halfZ;
            Vector3[] corners = { -x - z, x - z, x + z, -x + z };
            Color bright = new(0.6f, 0.72f, 1f, 0.11f), faint = new(0.6f, 0.72f, 1f, 0.015f);
            for (int i = 0; i < 4; i++)
            {
                int first = shaftVertices.Count;
                Vector3 a = top + corners[i], b = top + corners[(i + 1) % 4];
                shaftVertices.Add(a);
                shaftVertices.Add(b);
                shaftVertices.Add(b + lean);
                shaftVertices.Add(a + lean);
                shaftColours.Add(bright);
                shaftColours.Add(bright);
                shaftColours.Add(faint);
                shaftColours.Add(faint);
                shaftTriangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
        }

        void BuildShafts()
        {
            var mesh = rig.Own(new Mesh { name = "MoonShafts", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 });
            mesh.SetVertices(shaftVertices);
            mesh.SetColors(shaftColours);
            mesh.SetTriangles(shaftTriangles, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("MoonShafts");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var material = rig.Own(ArenaKit.Fade(Color.white));
            material.SetFloat("_Cull", 0f);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // The mode's three lamps on a small housing, facing the cars.
        void Signal(Vector3 at, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var box = ArenaKit.Box(root, "LightHousing", at, new Vector3(3f, 7.8f, 1.2f), new Color(0.12f, 0.12f, 0.14f), turn, collider: false, art: "RedLightHousing");
            box.name = "LightHousing";
            for (int k = 0; k < 3; k++)
            {
                var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(lamp.GetComponent<Collider>());
                lamp.name = "Lamp";
                lamp.transform.SetParent(root, false);
                // +Z of the turned housing is toward the cars: the lamps stand out on that side.
                lamp.transform.SetPositionAndRotation(at + turn * new Vector3(0f, 2.4f - k * 2.4f, 0.66f), turn);
                lamp.transform.localScale = new Vector3(1.9f, 1.9f, 0.7f);
                var renderer = lamp.GetComponent<Renderer>();
                renderer.sharedMaterial = Lamps[k];
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // A model that takes no part in the physics; left out altogether where its model is missing.
        GameObject Decor(string name, Vector3 at, Vector3 size, Color colour, Quaternion rotation, string art)
        {
            var go = ArenaKit.Box(root, name, at, size, colour, rotation, collider: false, art: art);
            if (!ArenaKit.HasModel(art)) go.SetActive(false);
            return go;
        }

        // A collider with no looks of its own where the model that shows it has come; a plain box where it has not.
        GameObject Hidden(string name, Vector3 at, Vector3 size, string art, Color colour, Quaternion? rotation = null)
        {
            var go = ArenaKit.Box(root, name, at, size, colour, rotation);
            if (ArenaKit.HasModel(art)) go.GetComponent<Renderer>().enabled = false;
            return go;
        }

        void Lamp(Vector3 at, Color colour, float range, float intensity, bool flicker)
        {
            var go = new GameObject("MuseumLamp");
            go.transform.SetParent(root, false);
            go.transform.position = at;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = colour;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            if (flicker) rig.AddFlicker(light);
        }

        // Night: a thin blue moon, dim blue air, the dark of a building at night in the shadows.
        void Atmosphere()
        {
            var go = new GameObject("Atmosphere");
            go.transform.SetParent(root, false);
            go.transform.position = route.Middle;
            go.AddComponent<DriftAtmosphere>().Within(450f).ClearToSky()
                .Configure(MoonAngles, new Color(0.62f, 0.72f, 1f), 0.9f, new Color(0.05f, 0.07f, 0.14f), 0.0035f,
                    new Color(0.03f, 0.05f, 0.12f), new Color(0.24f, 0.29f, 0.44f), new Color(0.18f, 0.18f, 0.25f), new Color(0.1f, 0.1f, 0.12f), 1f);
        }
    }
}
