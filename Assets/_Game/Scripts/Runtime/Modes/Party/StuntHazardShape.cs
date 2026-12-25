using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    using Skin = StuntCourseShape.Skin;

    /// <summary>Stands a stunt course's obstacles (<see cref="StuntHazard"/>) on it from the modelled parts (<see cref="StuntHazardKit"/>) with simple solids, and paints what they reach on the road.</summary>
    public static class StuntHazardShape
    {
        const float Paint = 0.02f, LeafThick = 0.35f, ArmHigh = 0.95f, RamHigh = 1.42f, SignAt = 3.1f;
        /// <summary>The solid between twin gates' two doorways: the one part of an obstacle that stands still.</summary>
        public const string PostName = "GatePost";

        /// <summary>An obstacle on its piece: what stands still, and the bodies that move and shove.</summary>
        public static void Stand(Transform root, StuntCourse.Placed placed, StuntHazard hazard, List<StuntHazardMover> movers)
        {
            var kit = StuntHazardKit.Instance;
            if (!kit)
            {
                Debug.LogError("[Stunt] Resources/StuntHazardKit is missing.");
                return;
            }
            var spot = placed.At(hazard.U);
            var facing = Quaternion.LookRotation(spot.forward, spot.up);
            // parts made for the right side stand on the left turned half round
            var turned = hazard.Side < 0f ? facing * Quaternion.Euler(0f, 180f, 0f) : facing;
            Transform Stay(string name, bool sided, bool shadows = true)
            {
                var part = kit.Place(root, name, spot.middle, shadows);
                part.localRotation = sided ? turned : facing;
                return part;
            }
            GameObject Body(string name, Vector3 local, bool sided)
            {
                var go = new GameObject("Hazard_" + name);
                go.transform.SetParent(root, false);
                go.transform.localRotation = sided ? turned : facing;
                go.transform.localPosition = spot.middle + facing * local;
                go.AddComponent<Rigidbody>().isKinematic = true;
                return go;
            }
            void Turned(Transform part, int side) => part.localRotation = side < 0 ? facing * Quaternion.Euler(0f, 180f, 0f) : facing;
            StuntHazardMover Run(GameObject go, float side, Transform lamps = null)
            {
                var mover = go.AddComponent<StuntHazardMover>();
                mover.Configure(hazard, side, lamps ? lamps.gameObject : null);
                movers.Add(mover);
                return mover;
            }
            static void Box(GameObject on, Vector3 middle, Vector3 size)
            {
                var box = on.AddComponent<BoxCollider>();
                (box.center, box.size) = (middle, size);
            }
            static void Roll(GameObject on, int axis, float radius, float height, Vector3 middle)
            {
                var roll = on.AddComponent<CapsuleCollider>();
                (roll.direction, roll.radius, roll.height, roll.center) = (axis, radius, height, middle);
            }
            switch (hazard.Kind)
            {
                case StuntHazard.Sort.Arm:
                    Stay("SweepBase", false);
                    var sweeper = Body("Arm", Vector3.zero, false);
                    kit.Place(sweeper.transform, "SweepHub");
                    Roll(sweeper, 1, StuntHazard.HubWide, 4.6f, Vector3.up * 0.9f);
                    for (int k = 0; k < hazard.Arms; k++)
                    {
                        var arm = kit.Place(sweeper.transform, "SweepArm").gameObject;
                        arm.transform.localRotation = Quaternion.Euler(0f, k * 360f / hazard.Arms, 0f);
                        Roll(arm, 2, StuntHazard.ArmThick, StuntHazard.ArmLong + StuntHazard.ArmThick * 2f, new Vector3(0f, ArmHigh, StuntHazard.ArmLong * 0.5f));
                    }
                    Run(sweeper, 0f);
                    break;
                case StuntHazard.Sort.Ram:
                    bool glove = hazard.Look == 0;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (!hazard.Both && side != (int)hazard.Side) continue;
                        Turned(Stay(glove ? "PunchWall" : "PunchHousing", false), side);
                        var lamp = Stay(glove ? "PunchLamp" : "HousingLamp", false, false);
                        Turned(lamp, side);
                        var ram = Body("Ram", Vector3.zero, false);
                        Turned(ram.transform, side);
                        kit.Place(ram.transform, glove ? "PunchGlove" : "PunchBlock");
                        float face = StuntPieceKit.Half - StuntHazard.RamDeep;
                        Box(ram, new Vector3(face + 0.85f, 1.35f, 0f), new Vector3(1.7f, 2f, StuntHazard.RamHalf * 2f - 0.1f));
                        Roll(ram, 0, 0.3f, 4.4f, new Vector3(StuntPieceKit.Half + 1.6f, RamHigh, 0f));
                        Run(ram, side, lamp);
                    }
                    break;
                case StuntHazard.Sort.Gate:
                    Stay("GateFrame", false);
                    var post = new GameObject(PostName);
                    post.transform.SetParent(root, false);
                    post.transform.localPosition = spot.middle;
                    post.transform.localRotation = facing;
                    Box(post, Vector3.up * 2.5f, new Vector3(StuntHazard.PostWide * 2f, 5f, StuntHazard.PostHalf * 2f));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var wing = Body("Gate", Vector3.zero, false);
                        Turned(wing.transform, side);
                        kit.Place(wing.transform, "GateLeaf");
                        Box(wing, new Vector3(3f, 1.8f, 0f), new Vector3(6f, 3.5f, StuntHazard.GateHalf * 2f));
                        Vector3 over = facing * Vector3.right * (side * SignAt);
                        var stop = Stay("GateLamp", false, false);
                        var sign = Stay("GateGo", false, false);
                        stop.localPosition += over;
                        sign.localPosition += over;
                        Run(wing, side, stop).Go(sign);
                    }
                    break;
                case StuntHazard.Sort.Ball:
                    Stay("BallChute", true);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var ball = Body("Ball", Vector3.zero, false);
                        kit.Place(ball.transform, "Ball", scale: hazard.Size);
                        ball.AddComponent<SphereCollider>().radius = hazard.Size;
                        Run(ball, side);
                    }
                    break;
                case StuntHazard.Sort.Swing:
                    Stay("MalletFrame", false);
                    var swing = Body("Swing", Vector3.up * StuntHazard.SwingHigh, false);
                    kit.Place(swing.transform, hazard.Look == 0 ? "Mallet" : "Pendulum");
                    if (hazard.Look == 0) Roll(swing, 0, 1.08f, 2.9f, Vector3.down * StuntHazard.SwingLong);
                    else
                    {
                        var weight = swing.AddComponent<SphereCollider>();
                        (weight.radius, weight.center) = (1.3f, Vector3.down * StuntHazard.SwingLong);
                    }
                    Run(swing, 0f);
                    break;
                case StuntHazard.Sort.Press:
                    Stay("PressFrame", false);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var warning = Stay("PressLamp", false, false);
                        warning.localPosition += facing * Vector3.right * (side * StuntHazard.PressAt);
                        var press = Body("Press", Vector3.right * (side * StuntHazard.PressAt), false);
                        kit.Place(press.transform, "PressHead");
                        Box(press, Vector3.up * 0.65f, new Vector3(StuntHazard.PressWide * 2f, 1.3f, StuntHazard.PressHalf * 2f));
                        Run(press, side, warning);
                    }
                    break;
                case StuntHazard.Sort.Rotor:
                    Stay("PropTower", true);
                    var rotor = Body("Rotor", new Vector3(hazard.Side * StuntHazard.RotorAt, StuntHazard.RotorHigh, 0f), false);
                    kit.Place(rotor.transform, "PropRotor");
                    // two boxes across the hub, a blade at each end
                    Box(rotor, Vector3.zero, new Vector3(0.94f, StuntHazard.RotorLong * 2f, 0.4f));
                    Box(rotor, Vector3.zero, new Vector3(StuntHazard.RotorLong * 2f, 0.94f, 0.4f));
                    Run(rotor, 0f);
                    break;
                case StuntHazard.Sort.Jet:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (!hazard.Both && side != (int)hazard.Side) continue;
                        Vector3 foot = Vector3.right * (side * StuntHazard.JetAt);
                        Stay("GeyserGrate", false, false).localPosition += facing * foot;
                        var lit = Stay("GeyserLamp", false, false);
                        lit.localPosition += facing * foot;
                        var jet = Body("Jet", foot, false);
                        Run(jet, side, lit).Water(kit.Place(jet.transform, "GeyserJet", shadows: false), kit.Place(jet.transform, "GeyserCrown", shadows: false),
                            kit.Place(jet.transform, "GeyserSplash", shadows: false));
                    }
                    break;
                case StuntHazard.Sort.Disc:
                    Stay("DiscRim", false, false);
                    var disc = Body("Disc", Vector3.zero, false);
                    kit.Place(disc.transform, "Disc", shadows: false);
                    Run(disc, 0f);
                    break;
                default:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var leaf = Body("Door", Vector3.right * (side * StuntPieceKit.Half), false);
                        leaf.transform.localRotation = side < 0 ? facing * Quaternion.Euler(0f, 180f, 0f) : facing;
                        kit.Place(leaf.transform, "DoorLeaf");
                        Box(leaf, new Vector3(-StuntPieceKit.Half * 0.5f, -LeafThick * 0.5f, 0f), new Vector3(StuntPieceKit.Half, LeafThick, hazard.Size * 2f));
                        leaf.AddComponent<StuntSurface>();
                        var asphalt = Surfaces.DriveSurfaces.Registry ? Surfaces.DriveSurfaces.Registry.Find("Asphalt") : null;
                        if (asphalt) Surfaces.DriveSurfaceTag.Set(leaf, asphalt);
                        Run(leaf, side, kit.Place(leaf.transform, "DoorLamp", shadows: false));
                    }
                    break;
            }
        }

        /// <summary>What an obstacle reaches, painted on the road.</summary>
        public static void Mark(StuntCourseShape.Builder look, in StuntCourse.Placed placed, StuntHazard hazard)
        {
            var spot = placed.At(hazard.U);
            Vector3 Place(float x, float z) => spot.middle + spot.Right * x + spot.up * Paint + spot.forward * z;
            int Put(float x, float z) => look.Point(Place(x, z), spot.up, spot.forward, x, z);
            void Patch(float x0, float x1, float z0, float z1, float slant = 0f) =>
                look.Quad((int)Skin.Cap, Put(x0, z0), Put(x1, z0), Put(x0 + slant, z1), Put(x1 + slant, z1));
            // hatching from one x to another
            void Hatch(float from, float to, float half)
            {
                for (float x = from; x < to - 0.9f; x += 1.1f) Patch(x, x + 0.5f, -half, half, 0.45f);
            }
            switch (hazard.Kind)
            {
                case StuntHazard.Sort.Arm:
                    // the ring its tips run along, in dashes
                    const int cuts = 72;
                    float outer = StuntHazard.ArmLong + 0.5f, inner = outer - 0.35f;
                    for (int i = 0; i < cuts; i++)
                    {
                        if (i % 4 == 3) continue;
                        float a = i * 2f * Mathf.PI / cuts, b = (i + 1) * 2f * Mathf.PI / cuts;
                        look.Quad((int)Skin.Cap, Put(Mathf.Sin(a) * inner, Mathf.Cos(a) * inner), Put(Mathf.Sin(a) * outer, Mathf.Cos(a) * outer),
                            Put(Mathf.Sin(b) * inner, Mathf.Cos(b) * inner), Put(Mathf.Sin(b) * outer, Mathf.Cos(b) * outer));
                    }
                    break;
                case StuntHazard.Sort.Ram:
                    float reach = StuntPieceKit.Half - StuntHazard.RamDeep - StuntHazard.RamStroke;
                    if (hazard.Both || hazard.Side > 0f) Hatch(reach + 0.2f, 4.8f, StuntHazard.RamHalf);
                    if (hazard.Both || hazard.Side < 0f) Hatch(-4.8f, -reach - 0.2f, StuntHazard.RamHalf);
                    break;
                case StuntHazard.Sort.Gate:
                    // the line it shuts on
                    Patch(-4.8f, 4.8f, -1.05f, -0.8f);
                    Patch(-4.8f, 4.8f, 0.8f, 1.05f);
                    break;
                case StuntHazard.Sort.Rotor:
                    if (hazard.Side > 0f) Hatch(0.6f, 4.8f, 0.8f);
                    else Hatch(-4.8f, -0.6f, 0.8f);
                    break;
                case StuntHazard.Sort.Press:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // a frame round where each comes down
                        float x0 = side > 0 ? 0.35f : -4.8f, x1 = side > 0 ? 4.8f : -0.35f, z = StuntHazard.PressHalf + 0.3f;
                        Patch(x0, x1, -z, -z + 0.25f);
                        Patch(x0, x1, z - 0.25f, z);
                        Patch(x0, x0 + 0.25f, -z + 0.25f, z - 0.25f);
                        Patch(x1 - 0.25f, x1, -z + 0.25f, z - 0.25f);
                    }
                    break;
                case StuntHazard.Sort.Swing:
                case StuntHazard.Sort.Ball:
                    // the two edges of its lane
                    float lane = hazard.Kind == StuntHazard.Sort.Ball ? hazard.Size + 0.25f : 1.45f;
                    for (int side = -1; side <= 1; side += 2)
                        for (float x = -4.6f; x < 4.4f; x += 1.55f) Patch(x, x + 1f, side * lane - 0.12f, side * lane + 0.12f);
                    break;
            }
        }
    }
}
