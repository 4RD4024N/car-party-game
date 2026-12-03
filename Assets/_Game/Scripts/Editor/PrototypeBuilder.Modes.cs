using System.Collections.Generic;
using CarParty.Core;
using CarParty.Modes;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Mini-game wiring: GameSystems with its modes, the ball's physics material and the race gates.</summary>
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

        // ================= Football =================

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

        /// <summary>Gate arches in driving order (the first is start / finish), each facing along the way between its
        /// neighbours; returns their centres and banners.</summary>
        static (Transform[] gates, Renderer[] banners) BuildRaceGates(IReadOnlyList<Vector3> positions)
        {
            var poses = new Pose[positions.Count];
            for (int i = 0; i < positions.Count; i++)
            {
                Vector3 next = positions[(i + 1) % positions.Count];
                Vector3 previous = positions[(i + positions.Count - 1) % positions.Count];
                Vector3 direction = Vector3.ProjectOnPlane((next - positions[i]).normalized + (positions[i] - previous).normalized, Vector3.up);
                poses[i] = new Pose(positions[i], Quaternion.LookRotation(direction.normalized));
            }
            var halfWidths = new float[positions.Count];
            System.Array.Fill(halfWidths, 7f);
            return BuildRaceGates("RaceGates", poses, halfWidths);
        }

        /// <summary>Gate arches at <paramref name="poses"/> in driving order (the first is start / finish), the pillars
        /// <paramref name="halfWidths"/> from the centre, under a new root; returns their centres and banners.</summary>
        static (Transform[] gates, Renderer[] banners) BuildRaceGates(string rootName, IReadOnlyList<Pose> poses, IReadOnlyList<float> halfWidths)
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

            var root = new GameObject(rootName).transform;
            var gates = new Transform[poses.Count];
            var banners = new Renderer[poses.Count];
            const float height = 5f;
            for (int i = 0; i < poses.Count; i++)
            {
                float halfWidth = halfWidths[i];
                var gate = Marker(i == 0 ? "Gate_Start" : $"Gate_{i}", root, poses[i].position, poses[i].rotation);
                gates[i] = gate;

                // The pillars are only a look: nothing in them stops a car (RaceTrackSet also moves them off the road).
                for (int side = -1; side <= 1; side += 2)
                {
                    var post = Solid(PrimitiveType.Cylinder, "Pillar", gate, new Vector3(side * halfWidth, height * 0.5f, 0f), Vector3.zero,
                        new Vector3(0.6f, height * 0.5f, 0.6f), pillar);
                    Object.DestroyImmediate(post.GetComponent<Collider>());
                    DressGatePillar(post);
                }
                var bannerObject = CreateVisual(PrimitiveType.Cube, "Banner", gate, new Vector3(0f, height, 0f), Quaternion.identity,
                    new Vector3(halfWidth * 2f + 0.5f, 1.2f, 0.4f), banner); // ends inside the pillars
                banners[i] = bannerObject.GetComponent<Renderer>();

                string label = i == 0 ? CarParty.Localization.Loc.T("sign.race.startfinish") : i.ToString();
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
