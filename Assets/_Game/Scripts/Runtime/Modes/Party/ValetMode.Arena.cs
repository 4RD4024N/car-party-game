using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Modes
{
    // the car park: three double rows of bays between two aisles, a ring road round them, pillars, cones and parked cars in the way;
    // built alike on every machine from a fixed seed, so only the target bay is networked
    public partial class ValetMode
    {
        const float Half = 38f;
        const float BayWidth = 3.2f, BayDepth = 6f;
        const int BaysPerSide = 18;
        static readonly float[] Rows = { -22f, 0f, 22f };
        static readonly float[] AisleLines = { -33f, -11f, 11f, 33f };

        // slate asphalt, white lines, concrete pillars, yellow warning paint (ART_DIRECTION: ground table)
        static readonly Color Asphalt = new(0.27f, 0.29f, 0.33f);
        static readonly Color Line = new(0.92f, 0.92f, 0.9f);
        static readonly Color Pillar = new(0.62f, 0.6f, 0.56f);
        static readonly Color Warning = new(0.95f, 0.75f, 0.12f);
        static readonly Color ConeOrange = new(1f, 0.45f, 0.1f);
        static readonly Color Booth = new(0.3f, 0.45f, 0.7f);

        struct Bay
        {
            public Vector3 middle, into, right;
            public bool blocked;
        }

        readonly List<Bay> bays = new();
        readonly List<Pose> starts = new();
        readonly List<Material> paint = new();
        Transform root;

        protected override void BuildMap()
        {
            root = ArenaKit.Root("ValetCarPark");
            var random = new System.Random(7311);
            // looks only, merged per material: ground paint, props that cast shadows, the tower and skyline far off
            var ground = new Shapes();
            var props = new Shapes();
            var far = new Shapes();

            // the plain slab in the shared map asphalt (the old floor model had oil patches on it)
            var floor = ArenaKit.Box(root, "Floor", center + Vector3.down * 0.5f, new Vector3(Half * 2f + 4f, 1f, Half * 2f + 4f), Asphalt);
            floor.GetComponent<Renderer>().sharedMaterial = DecorMaterial(new Look(Asphalt, Fx.MapPaint.Kind.Asphalt, 0.2f));
            Tag(floor, "Asphalt");

            for (int r = 0; r < Rows.Length; r++)
            {
                float row = Rows[r];
                PaintZone(ground, r);
                for (int k = 0; k < BaysPerSide; k++)
                {
                    float x = (k - (BaysPerSide - 1) * 0.5f) * BayWidth;
                    AddBay(ground, new Vector3(x, 0f, row - BayDepth * 0.5f), Vector3.forward);
                    AddBay(ground, new Vector3(x, 0f, row + BayDepth * 0.5f), Vector3.back);
                }
                // on the bay lines where the two halves meet, every fourth bay
                for (int k = 1; k <= BaysPerSide - 1; k += 4)
                {
                    float x = (k - BaysPerSide * 0.5f) * BayWidth;
                    var pillar = ArenaKit.Box(root, "Pillar", center + new Vector3(x, 2f, row), new Vector3(0.8f, 4f, 0.8f), Pillar, art: "ParkPillar");
                    Tag(pillar, "Concrete");
                    SleevePillar(props, center + new Vector3(x, 0f, row), r);
                }
                // yellow kerb islands at the row ends
                foreach (float side in new[] { -1f, 1f })
                {
                    var island = ArenaKit.Box(root, "Island", center + new Vector3(side * (BaysPerSide * 0.5f * BayWidth + 1.4f), 0.08f, row),
                        new Vector3(2.4f, 0.16f, BayDepth * 2f), Warning);
                    Tag(island, "Concrete");
                    HatchIsland(ground, island.transform.position);
                }
            }

            // a third of the bays already taken: just in the way
            var library = Library;
            for (int i = 0; i < bays.Count; i++)
            {
                if (random.NextDouble() > 0.38 || !library || library.Count == 0) continue;
                var bay = bays[i];
                bay.blocked = true;
                bays[i] = bay;
                ParkedCar(library, bay, random, out var material);
                if (material) paint.Add(material);
            }

            // cones at a few bay mouths, never at a free bay's own
            for (int n = 0, tries = 0; n < 14 && tries < 200; tries++)
            {
                var bay = bays[random.Next(bays.Count)];
                if (!bay.blocked) continue;
                Vector3 at = bay.middle - bay.into * (BayDepth * 0.5f + 0.7f) + bay.right * (float)(random.NextDouble() - 0.5) * 2f;
                var cone = ArenaKit.Cylinder(root, "Cone", at + Vector3.up * 0.4f, 0.5f, 0.8f, ConeOrange, collider: true, art: "DriftCone");
                Tag(cone, "Concrete");
                n++;
            }

            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                var barrier = ArenaKit.Box(root, "Barrier", center + turn * new Vector3(0f, 0.6f, Half + 0.5f), new Vector3(1f, 1.2f, Half * 2f + 2f), Warning,
                    turn * Quaternion.Euler(0f, 90f, 0f), art: "ParkBarrier");
                Tag(barrier, "Concrete");
                ArenaKit.Box(root, "Booth", center + turn * new Vector3(Half - 3.5f, 1.5f, Half - 3.5f), new Vector3(3f, 3f, 3f), Booth,
                    turn * Quaternion.Euler(0f, 225f, 0f), art: "ParkBooth");
                // lamps stand on the outer barrier line, out of the aisles
                foreach (float along in new[] { -20f, 0f, 20f })
                    ArenaKit.Box(root, "Lamp", center + turn * new Vector3(along, 3.5f, Half - 0.6f), new Vector3(0.4f, 7f, 0.4f), Pillar, art: "ParkLamp");
            }

            DressLot(ground, props, far);
            ground.Build(this, root, "ValetPaint", false);
            props.Build(this, root, "ValetDecor", true);
            far.Build(this, root, "ValetBackdrop", false, backdrop: true);

            // starts along the aisles and the ring road, either way along them
            foreach (float z in AisleLines)
                for (float x = -24f; x <= 24.1f; x += 8f)
                {
                    float lane = z > 0 ? 1.6f : -1.6f;
                    starts.Add(new Pose(center + new Vector3(x, 0.6f, z + lane), Quaternion.LookRotation(Vector3.right)));
                    starts.Add(new Pose(center + new Vector3(x, 0.6f, z - lane), Quaternion.LookRotation(Vector3.left)));
                }
            foreach (float x in new[] { -33f, 33f })
                foreach (float z in new[] { -22f, 0f, 22f })
                    starts.Add(new Pose(center + new Vector3(x, 0.6f, z), Quaternion.LookRotation(z >= 0 ? Vector3.back : Vector3.forward)));

            DriveSurfaces.Forget();
        }

        protected override void ClearMap()
        {
            ClearView();
            ClearDecor();
            foreach (var m in paint) if (m) Destroy(m);
            paint.Clear();
            if (root) Destroy(root.gameObject);
            root = null;
            bays.Clear();
            starts.Clear();
        }

        static void Tag(GameObject go, string surface)
        {
            var found = DriveSurfaces.Registry ? DriveSurfaces.Registry.Find(surface) : null;
            if (found) DriveSurfaceTag.Set(go, found);
            else Debug.LogError($"ValetMode: no drive surface '{surface}'");
        }

        void AddBay(Shapes ground, Vector3 local, Vector3 into)
        {
            var bay = new Bay { middle = center + local, into = into, right = new Vector3(into.z, 0f, -into.x) };
            bays.Add(bay);
            float yaw = Mathf.Atan2(into.x, into.z) * Mathf.Rad2Deg;
            var line = PaintOf(Line);
            ground.Flat(line, bay.middle + Vector3.up * 0.02f + bay.right * BayWidth * 0.5f, 0.14f, BayDepth, yaw);
            ground.Flat(line, bay.middle + Vector3.up * 0.02f - bay.right * BayWidth * 0.5f, 0.14f, BayDepth, yaw);
            WheelStop(ground, bay.middle + into * (BayDepth * 0.5f - 0.5f) + Vector3.up * 0.075f, into);
        }

        void ParkedCar(CarModelLibrary library, Bay bay, System.Random random, out Material material)
        {
            int model = library.Selectable(random.Next(library.Count));
            var car = new GameObject("ParkedCar").transform;
            car.SetParent(root, false);
            bool reversed = random.NextDouble() < 0.4;
            // not quite straight: a valet's car park
            float skew = (float)(random.NextDouble() - 0.5) * 6f;
            car.SetPositionAndRotation(bay.middle + bay.right * (float)(random.NextDouble() - 0.5) * 0.4f,
                Quaternion.LookRotation(reversed ? -bay.into : bay.into) * Quaternion.Euler(0f, skew, 0f));
            var bounds = TrafficCar.Dress(car, library, model, TrafficSim.Palette[random.Next(TrafficSim.Palette.Length)], out _, out material);
            CarLodTable.Apply(car);
            var box = car.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }

        static CarModelLibrary Library
        {
            get
            {
                var visuals = FindAnyObjectByType<CarVisuals>();
                return visuals ? visuals.Library : null;
            }
        }
    }
}
