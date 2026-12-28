using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    public static partial class PrototypeBuilder
    {
        static void Configure(GameMode mode, Transform[] spawns, params (string name, object value)[] settings)
        {
            var so = new SerializedObject(mode);
            AssignArray(so.FindProperty("spawnPoints"), spawns);
            foreach (var (name, value) in settings)
            {
                var property = so.FindProperty(name);
                switch (value)
                {
                    case float f: property.floatValue = f; break;
                    case int i: property.intValue = i; break;
                    case Object o: property.objectReferenceValue = o; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material PaletteMaterial()
        {
            var material = CreateMaterial("CityPalette", Color.white, 0.15f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            EditorUtility.SetDirty(material);
            return material;
        }

        // the palette in the race tracks' look (docs/ART_DIRECTION.md); PaletteMaterial() is for the maps not moved over yet
        static Material TrackPalette() => ParkTrackPalette();

        static GameObject InstantiatePrefixedModel(string path, string name, Vector3 position, Material palette = null)
        {
            ConfigurePrefixedImport(path);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = name;
            root.transform.position = position;
            SetupPrefixedObjects(root, palette ? palette : PaletteMaterial());
            return root;
        }

        static Transform FindPrefixed(Transform root, string prefix) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith(prefix));

        static Transform[] FindAllPrefixed(Transform root, string prefix) =>
            root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(prefix)).OrderBy(t => t.name).ToArray();

        static Transform SpawnAbove(Transform marker, Transform parent, string name, float lift)
        {
            var forward = Vector3.ProjectOnPlane(marker.forward, Vector3.up);
            return Marker(name, parent, marker.position + Vector3.up * lift,
                forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity);
        }

    }
}
