using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace CarParty.Core
{
    /// <summary>
    /// A map scene's (Scenes/Maps, loaded with its mode's round - see <see cref="GameManager"/>) links into the
    /// always-loaded Playground: which fields of which components there point at objects of this map - a mode's
    /// arena set, spawn points, the ball - and at what. Unity keeps no references across scenes, so the builder that
    /// split the maps off (the editor's upkeep, PrototypeBuilder.SplitMapsIntoScenes) recorded them here and cleared them over there; this
    /// sets them again when the map loads, on every machine, and clears them when it goes.
    /// </summary>
    public class MapLinks : MonoBehaviour
    {
        [Serializable]
        public class Link
        {
            [Tooltip("Hierarchy path of the GameObject in the Playground (e.g. GameSystems).")]
            public string target;
            [Tooltip("The component's type, \"Namespace.Type, Assembly\".")]
            public string component;
            [Tooltip("Which of the GameObject's components of that type (0: the first).")]
            public int index;
            [Tooltip("The serialized field.")]
            public string field;
            public bool array;
            public UnityEngine.Object[] values = Array.Empty<UnityEngine.Object>();
        }

        [SerializeField] List<Link> links = new();

        static readonly HashSet<string> Ready = new();

        /// <summary>The map scene <paramref name="scene"/> is loaded and its links are set (the mode can use it).</summary>
        public static bool IsReady(string scene) => Ready.Contains(scene);

        public IReadOnlyList<Link> Links => links;

        void Awake()
        {
            foreach (var link in links) Apply(link, true);
            Ready.Add(gameObject.scene.name);
        }

        void OnDestroy()
        {
            Ready.Remove(gameObject.scene.name);
            foreach (var link in links) Apply(link, false);
        }

        static void Apply(Link link, bool set)
        {
            var target = GameObject.Find(link.target);
            var type = Type.GetType(link.component);
            if (!target || type == null)
            {
                if (set) Debug.LogWarning($"[CarParty] Map link {link.target}/{link.component}.{link.field}: not found");
                return;
            }
            var components = target.GetComponents(type);
            if (link.index < 0 || link.index >= components.Length) return;
            var component = components[link.index];
            var field = FindField(type, link.field);
            if (field == null)
            {
                if (set) Debug.LogWarning($"[CarParty] Map link: {type.Name} has no field {link.field}");
                return;
            }
            if (link.array)
            {
                var element = field.FieldType.GetElementType();
                if (element == null) return;
                var values = Array.CreateInstance(element, set ? link.values.Length : 0);
                if (set)
                    for (int i = 0; i < link.values.Length; i++)
                        if (link.values[i] && element.IsInstanceOfType(link.values[i])) values.SetValue(link.values[i], i);
                field.SetValue(component, values);
            }
            else
            {
                var value = set && link.values.Length > 0 ? link.values[0] : null;
                field.SetValue(component, value && field.FieldType.IsInstanceOfType(value) ? value : null);
            }
        }

        static FieldInfo FindField(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var field = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            return null;
        }

        /// <summary>The links, replaced: by the editor's map splitter, or by a track built as its scene loads (before this wakes).</summary>
        public void SetLinks(List<Link> value) => links = value;
    }
}
