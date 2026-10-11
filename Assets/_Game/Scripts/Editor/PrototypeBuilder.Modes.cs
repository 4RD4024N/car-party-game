using System.Collections.Generic;
using CarParty.Core;
using CarParty.Modes;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Mini-game wiring and arenas: GameSystems with its modes, the football field and the race gates.</summary>
    public static partial class PrototypeBuilder
    {
        // ================= GameSystems =================

        static GameObject NewGameSystems()
        {
            var systems = new GameObject("GameSystems");
            systems.AddComponent<NetworkObject>();
            return systems;
        }

        /// <summary>Adds a mode with its round spawns and serialized settings (name → float/int/bool/Object/Object[]).</summary>
        static T AddMode<T>(GameObject systems, Transform[] spawns, params (string name, object value)[] settings) where T : GameMode
        {
            var mode = systems.AddComponent<T>();
            var so = new SerializedObject(mode);
            AssignArray(so.FindProperty("spawnPoints"), spawns);
            foreach (var (name, value) in settings)
            {
                var property = so.FindProperty(name);
                switch (value)
                {
                    case float f: property.floatValue = f; break;
                    case int i: property.intValue = i; break;
                    case bool b: property.boolValue = b; break;
                    case Object[] array: AssignArray(property, array); break;
                    case Object o: property.objectReferenceValue = o; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return mode;
        }

        static void FinishGameSystems(GameObject systems, Transform[] lobbySpawns, params GameMode[] modes)
        {
            var gameManager = systems.AddComponent<GameManager>();
            var so = new SerializedObject(gameManager);
            AssignArray(so.FindProperty("modes"), modes);
            AssignArray(so.FindProperty("lobbySpawnPoints"), lobbySpawns);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Transform Marker(string name, Transform parent, Vector3 position, Quaternion rotation)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(position, rotation);
            return t;
        }

        static void InvisibleWall(string name, Transform parent, Vector3 position, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.AddComponent<BoxCollider>().size = size;
        }

        // ================= Football =================

        const float FieldHalfLength = 22f; // goal lines at ±X
        const float FieldHalfWidth = 16f;
        const float GoalHalfWidth = 4f;
        const float GoalHeight = 4f;
        const float GoalDepth = 4f;

        /// <summary>Walled pitch whose surface is at <paramref name="center"/>; Kırmızı's goal at -X, Mavi's at +X.</summary>
        static (Transform field, Rigidbody ball, Transform[] spawns) BuildFootballField(Vector3 center)
        {
            var pitch = CreateMaterial("Pitch", new Color(0.25f, 0.55f, 0.27f), 0.1f);
            var line = CreateMaterial("PitchLine", new Color(0.95f, 0.95f, 0.92f), 0.2f);
            var wall = CreateMaterial("FieldWall", new Color(0.85f, 0.87f, 0.9f), 0.3f);
            var red = CreateMaterial("TeamRed", new Color(0.95f, 0.26f, 0.21f), 0.4f);
            var blue = CreateMaterial("TeamBlue", new Color(0.13f, 0.59f, 0.95f), 0.4f);
            var ballMaterial = CreateMaterial("Ball", new Color(1f, 0.95f, 0.85f), 0.5f);

            var field = new GameObject("FootballField").transform;
            field.position = center;

            float floorLength = (FieldHalfLength + GoalDepth + 1f) * 2f;
            Solid(PrimitiveType.Cube, "Floor", field, new Vector3(0f, -0.5f, 0f), Vector3.zero,
                new Vector3(floorLength, 1f, FieldHalfWidth * 2f + 2f), pitch);
            CreateVisual(PrimitiveType.Cube, "CenterLine", field, new Vector3(0f, 0.01f, 0f), Quaternion.identity,
                new Vector3(0.3f, 0.02f, FieldHalfWidth * 2f), line);
            CreateVisual(PrimitiveType.Cylinder, "CenterCircle", field, new Vector3(0f, 0.01f, 0f), Quaternion.identity,
                new Vector3(9f, 0.01f, 9f), line);
            CreateVisual(PrimitiveType.Cylinder, "CenterCircleInner", field, new Vector3(0f, 0.015f, 0f), Quaternion.identity,
                new Vector3(8.4f, 0.01f, 8.4f), pitch);

            const float wallHeight = 3f;
            const float invisibleHeight = 14f;
            // Long side walls.
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * (FieldHalfWidth + 0.5f);
                Solid(PrimitiveType.Cube, "SideWall", field, new Vector3(0f, wallHeight * 0.5f, z), Vector3.zero,
                    new Vector3(floorLength, wallHeight, 1f), wall);
                InvisibleWall("SideWallHigh", field, center + new Vector3(0f, invisibleHeight * 0.5f, z),
                    new Vector3(floorLength, invisibleHeight, 1f));
            }

            // End walls with a goal mouth in the middle, and the goal box behind it.
            float segment = FieldHalfWidth - GoalHalfWidth;
            for (int end = -1; end <= 1; end += 2)
            {
                var team = end < 0 ? red : blue;
                float x = end * (FieldHalfLength + 0.5f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = side * (GoalHalfWidth + segment * 0.5f);
                    Solid(PrimitiveType.Cube, "EndWall", field, new Vector3(x, wallHeight * 0.5f, z), Vector3.zero,
                        new Vector3(1f, wallHeight, segment), wall);
                    InvisibleWall("EndWallHigh", field, center + new Vector3(x, invisibleHeight * 0.5f, z),
                        new Vector3(1f, invisibleHeight, segment));
                }
                // Above the goal mouth.
                Solid(PrimitiveType.Cube, "Crossbar", field, new Vector3(x, GoalHeight + 0.25f, 0f), Vector3.zero,
                    new Vector3(1f, 0.5f, GoalHalfWidth * 2f + 1f), team);
                InvisibleWall("AboveGoal", field, center + new Vector3(x, (GoalHeight + invisibleHeight) * 0.5f + 0.5f, 0f),
                    new Vector3(1f, invisibleHeight - GoalHeight, GoalHalfWidth * 2f));
                for (int side = -1; side <= 1; side += 2)
                    Solid(PrimitiveType.Cube, "Post", field, new Vector3(x, GoalHeight * 0.5f, side * (GoalHalfWidth + 0.25f)),
                        Vector3.zero, new Vector3(1.2f, GoalHeight, 0.5f), team);

                // Goal box: back, sides and roof in the team colour.
                float boxX = end * (FieldHalfLength + 1f + GoalDepth * 0.5f);
                Solid(PrimitiveType.Cube, "GoalBack", field, new Vector3(end * (FieldHalfLength + 1f + GoalDepth), GoalHeight * 0.5f, 0f),
                    Vector3.zero, new Vector3(0.5f, GoalHeight, GoalHalfWidth * 2f + 1f), team);
                Solid(PrimitiveType.Cube, "GoalRoof", field, new Vector3(boxX, GoalHeight + 0.25f, 0f), Vector3.zero,
                    new Vector3(GoalDepth + 1f, 0.5f, GoalHalfWidth * 2f + 1f), team);
                for (int side = -1; side <= 1; side += 2)
                    Solid(PrimitiveType.Cube, "GoalSide", field, new Vector3(boxX, GoalHeight * 0.5f, side * (GoalHalfWidth + 0.25f)),
                        Vector3.zero, new Vector3(GoalDepth + 1f, GoalHeight, 0.5f), team);
            }
            InvisibleWall("Ceiling", field, center + Vector3.up * (invisibleHeight + 0.5f),
                new Vector3(floorLength, 1f, FieldHalfWidth * 2f + 2f));

            // Ball: big, light and bouncy, simulated by the host.
            var ballObject = Solid(PrimitiveType.Sphere, "Ball", field, new Vector3(0f, 2f, 0f), Vector3.zero, Vector3.one * 3f, ballMaterial);
            ballObject.GetComponent<SphereCollider>().sharedMaterial = GetBallPhysicsMaterial();
            AddBody(ballObject, 40f);
            var ball = ballObject.GetComponent<Rigidbody>();
            ball.linearDamping = 0.15f;
            ball.angularDamping = 0.3f;
            ball.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            MakeNetworked(ballObject);

            // Slots alternate teams: even = Kırmızı on the -X half, odd = Mavi on the +X half.
            var spawnRoot = new GameObject("FootballSpawnPoints").transform;
            var spawns = new Transform[4];
            for (int slot = 0; slot < spawns.Length; slot++)
            {
                float side = slot % 2 == 0 ? -1f : 1f;
                float z = slot < 2 ? -5f : 5f;
                spawns[slot] = Marker($"Spawn_{slot + 1}", spawnRoot, center + new Vector3(side * 12f, 0.6f, z),
                    Quaternion.LookRotation(new Vector3(-side, 0f, 0f)));
            }
            return (field, ball, spawns);
        }

        static PhysicsMaterial GetBallPhysicsMaterial()
        {
            const string path = Root + "/Materials/Ball.physicMaterial";
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (!material)
            {
                material = new PhysicsMaterial("Ball");
                AssetDatabase.CreateAsset(material, path);
            }
            material.bounciness = 0.7f;
            material.dynamicFriction = 0.4f;
            material.staticFriction = 0.4f;
            material.bounceCombine = PhysicsMaterialCombine.Maximum;
            EditorUtility.SetDirty(material);
            return material;
        }

        // ================= Race =================

        /// <summary>Gate arches in driving order (the first is start / finish); returns their centres and banners.</summary>
        static (Transform[] gates, Renderer[] banners) BuildRaceGates(IReadOnlyList<Vector3> positions)
        {
            var pillar = CreateMaterial("GatePillar", new Color(0.2f, 0.2f, 0.24f), 0.3f);
            var banner = CreateMaterial("GateBanner", Color.white, 0.4f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var textMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/GateText.mat");
            if (!textMaterial)
            {
                textMaterial = new Material(Shader.Find("CarParty/Text3D"));
                AssetDatabase.CreateAsset(textMaterial, Root + "/Materials/GateText.mat");
            }
            textMaterial.mainTexture = font.material.mainTexture;
            EditorUtility.SetDirty(textMaterial);

            var root = new GameObject("RaceGates").transform;
            var gates = new Transform[positions.Count];
            var banners = new Renderer[positions.Count];
            const float halfWidth = 7f;
            const float height = 5f;
            for (int i = 0; i < positions.Count; i++)
            {
                Vector3 next = positions[(i + 1) % positions.Count];
                Vector3 previous = positions[(i + positions.Count - 1) % positions.Count];
                Vector3 direction = Vector3.ProjectOnPlane((next - positions[i]).normalized + (positions[i] - previous).normalized, Vector3.up);
                var gate = Marker(i == 0 ? "Gate_Start" : $"Gate_{i}", root, positions[i], Quaternion.LookRotation(direction.normalized));
                gates[i] = gate;

                for (int side = -1; side <= 1; side += 2)
                    Solid(PrimitiveType.Cylinder, "Pillar", gate, new Vector3(side * halfWidth, height * 0.5f, 0f), Vector3.zero,
                        new Vector3(0.6f, height * 0.5f, 0.6f), pillar);
                var bannerObject = CreateVisual(PrimitiveType.Cube, "Banner", gate, new Vector3(0f, height, 0f), Quaternion.identity,
                    new Vector3(halfWidth * 2f + 0.6f, 1.2f, 0.4f), banner);
                banners[i] = bannerObject.GetComponent<Renderer>();

                string label = i == 0 ? "START / BİTİŞ" : i.ToString();
                for (int face = -1; face <= 1; face += 2)
                {
                    var text = new GameObject("Label").AddComponent<TextMesh>();
                    text.transform.SetParent(gate, false);
                    text.transform.localPosition = new Vector3(0f, height, face * 0.25f);
                    text.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 0f, -face));
                    text.text = label;
                    text.font = font;
                    text.fontSize = 64;
                    text.characterSize = 0.08f;
                    text.anchor = TextAnchor.MiddleCenter;
                    text.alignment = TextAlignment.Center;
                    text.fontStyle = FontStyle.Bold;
                    text.color = new Color(0.1f, 0.1f, 0.12f);
                    text.GetComponent<MeshRenderer>().sharedMaterial = textMaterial;
                }
            }
            return (gates, banners);
        }
    }
}
