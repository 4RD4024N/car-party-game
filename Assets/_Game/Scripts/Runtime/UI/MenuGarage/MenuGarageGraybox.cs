using UnityEngine;

namespace CarParty.UI
{
    /// <summary>Stand-in for MenuGarage.fbx when it is missing: plain boxes and quads carrying the same node names
    /// (Car_Lift, Cam_*, CamTarget_*, Hot_*, Label_*, Screen_*, Logo_Sign, Door_Roller, Lamp_*). +Z is the roller door.</summary>
    public static class MenuGarageGraybox
    {
        static Shader lit;

        public static Transform Build(Transform parent)
        {
            lit = Shader.Find("Universal Render Pipeline/Lit");
            var set = new GameObject("MenuGarage_Graybox").transform;
            set.SetParent(parent, false);

            var concrete = Mat(new Color(0.36f, 0.35f, 0.33f), 0.45f);
            var wall = Mat(new Color(0.52f, 0.47f, 0.42f), 0.15f);
            var ceiling = Mat(new Color(0.2f, 0.2f, 0.21f), 0.1f);
            var steel = Mat(new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.6f);
            var yellow = Mat(new Color(0.85f, 0.62f, 0.08f), 0.45f);
            var red = Mat(new Color(0.62f, 0.08f, 0.07f), 0.55f, 0.2f);
            var dark = Mat(new Color(0.07f, 0.07f, 0.08f), 0.5f);
            var wood = Mat(new Color(0.32f, 0.2f, 0.12f), 0.3f);
            var board = Mat(new Color(0.9f, 0.9f, 0.88f), 0.3f);
            var door = Mat(new Color(0.24f, 0.33f, 0.3f), 0.35f, 0.3f);
            var glow = Mat(new Color(1f, 0.92f, 0.8f), 0.2f);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(1f, 0.9f, 0.75f) * 2.2f);

            // shell: 14 m wide, 11 m deep, 4.5 m tall; the door wall at z = 4.5 (solid to cars: MenuGarage gives Set_Shell colliders)
            var shell = Empty("Set_Shell", set, Vector3.zero);
            Box("Floor", shell, new Vector3(0f, -0.05f, -1f), new Vector3(14f, 0.1f, 11f), concrete);
            Box("Ceiling", shell, new Vector3(0f, 4.55f, -1f), new Vector3(14f, 0.1f, 11f), ceiling);
            Box("Wall_Back", shell, new Vector3(0f, 2.25f, -6.55f), new Vector3(14.2f, 4.6f, 0.1f), wall);
            Box("Wall_Left", shell, new Vector3(-7.05f, 2.25f, -1f), new Vector3(0.1f, 4.6f, 11.2f), wall);
            Box("Wall_Right", shell, new Vector3(7.05f, 2.25f, -1f), new Vector3(0.1f, 4.6f, 11.2f), wall);
            Box("Wall_Front_L", shell, new Vector3(-4.6f, 2.25f, 4.55f), new Vector3(4.8f, 4.6f, 0.1f), wall);
            Box("Wall_Front_R", shell, new Vector3(4.6f, 2.25f, 4.55f), new Vector3(4.8f, 4.6f, 0.1f), wall);
            Box("Wall_Front_Top", shell, new Vector3(0f, 4.05f, 4.55f), new Vector3(4.4f, 0.9f, 0.1f), wall);

            // lift: two posts and the pad the car stands on
            var lift = Empty("Car_Lift", set, Vector3.zero);
            lift.localRotation = Quaternion.Euler(0f, 155f, 0f);
            Box("Lift_Post_L", set, new Vector3(-1.7f, 1.1f, 0f), new Vector3(0.28f, 2.2f, 0.28f), yellow);
            Box("Lift_Post_R", set, new Vector3(1.7f, 1.1f, 0f), new Vector3(0.28f, 2.2f, 0.28f), yellow);
            Box("Lift_Pad", set, new Vector3(0f, 0.01f, 0f), new Vector3(3.0f, 0.02f, 5.2f), steel);
            Box("Hot_Garage", set, new Vector3(0f, 0.03f, 0f), new Vector3(3.2f, 0.02f, 5.4f), steel);

            // roller door, hinged at its top
            var roller = Empty("Door_Roller", set, new Vector3(0f, 3.6f, 4.5f));
            Box("Hot_FreeDrive", roller, new Vector3(0f, -1.8f, 0f), new Vector3(4.4f, 3.6f, 0.08f), steel);

            // exit door, front right, hinged on its left edge (seen from inside)
            var exitHinge = Empty("Door_Exit", set, new Vector3(5.7f, 0f, 4.46f));
            Box("Hot_Quit", exitHinge, new Vector3(-0.5f, 1.05f, 0f), new Vector3(1.0f, 2.1f, 0.08f), door);

            // trophy shelf with its screen, front left
            Box("Hot_Stats", set, new Vector3(-4.4f, 1.4f, 4.25f), new Vector3(2.4f, 2.8f, 0.45f), wood);
            Quad("Screen_Stats", set, new Vector3(-4.4f, 1.75f, 4.015f), Vector3.back, Vector3.up, 1.28f, 0.8f, dark);

            // race board on the left wall
            Box("Hot_Solo", set, new Vector3(-6.95f, 2.0f, 3.0f), new Vector3(0.06f, 1.6f, 2.6f), board);

            // desk with the monitor and a radio, left
            Box("Desk", set, new Vector3(-6.1f, 0.4f, 1.0f), new Vector3(1.4f, 0.8f, 2.2f), wood);
            var monitor = Box("Hot_Online", set, new Vector3(-6.55f, 1.45f, 1.0f), new Vector3(0.08f, 0.88f, 1.38f), dark);
            Box("Radio", monitor, monitor.InverseTransformPoint(set.TransformPoint(new Vector3(-6.0f, 0.92f, 1.95f))), new Vector3(4f, 0.25f, 0.4f), red);
            Quad("Screen_Online", set, new Vector3(-6.505f, 1.45f, 1.0f), Vector3.right, Vector3.up, 1.28f, 0.8f, dark);

            // tool chest with the tablet on a stand, right
            var chest = Box("Hot_Settings", set, new Vector3(5.8f, 0.55f, 0.5f), new Vector3(0.9f, 1.1f, 1.6f), red);
            Box("Stand", chest, chest.InverseTransformPoint(set.TransformPoint(new Vector3(5.62f, 1.3f, 0.5f))), new Vector3(0.05f / 0.9f, 0.5f / 1.1f, 0.62f / 1.6f), dark);
            var tabletFacing = new Vector3(-1f, 0.35f, 0f).normalized;
            Quad("Screen_Settings", set, new Vector3(5.58f, 1.36f, 0.5f), tabletFacing, Vector3.up, 0.6f, 0.45f, dark);

            // sign over the roller door; the logo quad faces into the room
            Box("Sign_Board", set, new Vector3(0f, 4.05f, 4.47f), new Vector3(3.3f, 0.82f, 0.05f), dark);
            Quad("Logo_Sign", set, new Vector3(0f, 4.05f, 4.44f), Vector3.back, Vector3.up, 2.9f, 0.79f, dark);

            // ceiling lamps
            var lamps = new[] { new Vector3(-4f, 4.4f, -3f), new Vector3(4f, 4.4f, -3f), new Vector3(-4f, 4.4f, 2f), new Vector3(4f, 4.4f, 2f), new Vector3(0f, 4.4f, -4.5f), new Vector3(0f, 4.4f, 2.6f) };
            for (int i = 0; i < lamps.Length; i++)
            {
                Empty("Lamp_" + (i + 1), set, lamps[i] - Vector3.up * 0.1f);
                Box("Fixture_" + (i + 1), set, lamps[i], new Vector3(1.4f, 0.06f, 0.22f), glow);
            }

            Pair(set, "Title", new Vector3(0.6f, 2.5f, -6.0f), new Vector3(0f, 1.3f, 1.6f));
            Pair(set, "Garage", new Vector3(2.8f, 1.5f, -3.2f), new Vector3(0f, 0.7f, 0f));
            Pair(set, "Online", new Vector3(-3.6f, 1.55f, 0.6f), new Vector3(-6.5f, 1.45f, 1.0f));
            Pair(set, "Settings", new Vector3(4.2f, 1.9f, 0.5f), new Vector3(5.58f, 1.36f, 0.5f));
            Pair(set, "Stats", new Vector3(-4.2f, 1.75f, 1.6f), new Vector3(-4.4f, 1.75f, 4.0f));
            Pair(set, "Exit", new Vector3(3.0f, 1.7f, 1.2f), new Vector3(5.2f, 1.3f, 4.4f));

            Empty("Label_Solo", set, new Vector3(-6.7f, 3.15f, 3.0f));
            Empty("Label_Online", set, new Vector3(-6.2f, 2.15f, 1.0f));
            Empty("Label_FreeDrive", set, new Vector3(0f, 2.9f, 4.3f));
            Empty("Label_Garage", set, new Vector3(0f, 2.1f, 0f));
            Empty("Label_Stats", set, new Vector3(-4.4f, 3.15f, 4.1f));
            Empty("Label_Settings", set, new Vector3(5.6f, 1.95f, 0.5f));
            Empty("Label_Quit", set, new Vector3(5.2f, 2.45f, 4.3f));
            return set;
        }

        public static Material Mat(Color colour, float smoothness, float metallic = 0f)
        {
            if (!lit) lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(lit) { name = "Graybox" };
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        static Transform Empty(string name, Transform parent, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        static void Pair(Transform set, string name, Vector3 camera, Vector3 target)
        {
            var cam = Empty("Cam_" + name, set, camera);
            Empty("CamTarget_" + name, set, target);
            cam.localRotation = Quaternion.LookRotation(target - camera);
        }

        public static Transform Box(string name, Transform parent, Vector3 local, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = name;
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            t.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return t;
        }

        // uv (0,0) bottom-left as seen from the side `facing` points to
        public static Transform Quad(string name, Transform parent, Vector3 centre, Vector3 facing, Vector3 up, float width, float height, Material material)
        {
            var t = Empty(name, parent, centre);
            facing.Normalize();
            up = Vector3.ProjectOnPlane(up, facing).normalized;
            // looking at it from the front, right is facing x up
            Vector3 right = Vector3.Cross(facing, up).normalized;
            Vector3 hw = right * (width * 0.5f), hh = up * (height * 0.5f);
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { -hw - hh, hw - hh, -hw + hh, hw + hh };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.normals = new[] { facing, facing, facing, facing };
            mesh.triangles = Vector3.Dot(Vector3.Cross(hw, hh), facing) < 0f ? new[] { 0, 2, 1, 1, 2, 3 } : new[] { 0, 1, 2, 1, 3, 2 };
            mesh.RecalculateBounds();
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return t;
        }

        static readonly Color[] TierMetal = { new(0.78f, 0.47f, 0.28f), new(0.93f, 0.94f, 0.96f), new(1f, 0.76f, 0.33f), new(0.75f, 0.9f, 1f) };

        /// <summary>A stand-in trophy for the shelf (Trophies.fbx missing): a base and a shape by kind in the tier's metal, about 25 cm.</summary>
        public static GameObject Trophy(Players.TrophyKind kind, Players.TrophyTier tier, Transform slot)
        {
            var root = new GameObject("Trophy_" + kind + "_" + tier).transform;
            root.SetParent(slot, false);
            var basis = Mat(new Color(0.08f, 0.07f, 0.065f), 0.6f);
            var m = Mat(TierMetal[(int)tier], 0.85f, 1f);
            Box("Base", root, new Vector3(0f, 0.025f, 0f), new Vector3(0.11f, 0.05f, 0.11f), basis);
            switch (kind)
            {
                case Players.TrophyKind.Cup or Players.TrophyKind.Urn or Players.TrophyKind.Bowl:
                    Shape(PrimitiveType.Cylinder, root, new Vector3(0f, 0.09f, 0f), new Vector3(0.025f, 0.04f, 0.025f), m);
                    Shape(PrimitiveType.Sphere, root, new Vector3(0f, 0.18f, 0f), new Vector3(0.12f, 0.12f, 0.12f), m);
                    Shape(PrimitiveType.Cylinder, root, new Vector3(0f, 0.225f, 0f), new Vector3(0.12f, 0.02f, 0.12f), m);
                    break;
                case Players.TrophyKind.Star or Players.TrophyKind.Crown or Players.TrophyKind.Gem:
                    Shape(PrimitiveType.Cylinder, root, new Vector3(0f, 0.08f, 0f), new Vector3(0.02f, 0.03f, 0.02f), m);
                    for (int i = 0; i < 5; i++)
                    {
                        var arm = Shape(PrimitiveType.Cube, root, new Vector3(0f, 0.17f, 0f), new Vector3(0.03f, 0.09f, 0.015f), m);
                        arm.localRotation = Quaternion.Euler(0f, 0f, i * 72f);
                        arm.localPosition += arm.localRotation * Vector3.up * 0.04f;
                    }
                    break;
                case Players.TrophyKind.Wheel or Players.TrophyKind.Gear:
                    var wheel = Shape(PrimitiveType.Cylinder, root, new Vector3(0f, 0.14f, 0f), new Vector3(0.17f, 0.025f, 0.17f), m);
                    wheel.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                case Players.TrophyKind.Helmet:
                    Shape(PrimitiveType.Sphere, root, new Vector3(0f, 0.13f, 0f), new Vector3(0.15f, 0.13f, 0.16f), m);
                    break;
                case Players.TrophyKind.Flag:
                    Shape(PrimitiveType.Cylinder, root, new Vector3(-0.03f, 0.15f, 0f), new Vector3(0.012f, 0.1f, 0.012f), m);
                    Box("Cloth", root, new Vector3(0.025f, 0.21f, 0f), new Vector3(0.1f, 0.07f, 0.008f), m);
                    break;
                case Players.TrophyKind.Plate:
                    var plate = Box("Plate", root, new Vector3(0f, 0.13f, 0f), new Vector3(0.16f, 0.16f, 0.015f), m);
                    plate.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                    break;
                default: // piston, bolt, cone
                    Shape(kind == Players.TrophyKind.Cone ? PrimitiveType.Capsule : PrimitiveType.Cylinder, root, new Vector3(0f, 0.14f, 0f),
                        new Vector3(0.07f, 0.09f, 0.07f), m);
                    break;
            }
            return root.gameObject;
        }

        /// <summary>A stand-in plinth for a trophy not yet earned.</summary>
        public static GameObject Plinth(Transform slot)
        {
            var root = new GameObject("Trophy_Plinth").transform;
            root.SetParent(slot, false);
            Box("Plinth", root, new Vector3(0f, 0.03f, 0f), new Vector3(0.11f, 0.06f, 0.11f), Mat(new Color(0.06f, 0.055f, 0.05f), 0.4f));
            Box("Tag", root, new Vector3(0f, 0.03f, 0.056f), new Vector3(0.06f, 0.02f, 0.003f), Mat(new Color(0.5f, 0.42f, 0.25f), 0.6f, 0.8f));
            return root.gameObject;
        }

        static Transform Shape(PrimitiveType type, Transform parent, Vector3 local, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            t.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return t;
        }
    }
}
