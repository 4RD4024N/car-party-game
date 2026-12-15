using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.Core
{
    /// <summary>Restores a map scene's references into the Playground when it loads and clears them on unload (Unity keeps none across scenes).</summary>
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
        // every scene that finished loading: sceneLoaded comes after its objects' Awake, so a map's links are in by then.
        // Most maps have nothing to link and no MapLinks at all; without this they never counted as ready and every
        // round on them waited out GameManager's map load timeout (30 s) behind the loading screen
        static readonly HashSet<string> Loaded = new();

        /// <summary>The map scene is loaded and its links (if it has any) are made.</summary>
        public static bool IsReady(string scene) => Ready.Contains(scene) || Loaded.Contains(scene);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Track()
        {
            Ready.Clear();
            Loaded.Clear();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Loaded.Add(scene.name);

        static void OnSceneUnloaded(Scene scene) => Loaded.Remove(scene.name);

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

        public void SetLinks(List<Link> value) => links = value;
    }
}
