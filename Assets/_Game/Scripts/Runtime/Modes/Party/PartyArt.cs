using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Modelled party arena and combat race parts by key; a part with a model replaces its plain shape (collider kept), loaded on demand and freed with its map</summary>
    public class PartyArt : MonoBehaviour
    {
        [Tooltip("The colour palette the models are mapped onto (the city's), put on every part of them.")]
        [SerializeField] Material palette;

        // by Resources path; a missing model is cached as null so it is looked up once
        readonly Dictionary<string, GameObject> loaded = new();

        public Material Palette => palette;

        public static PartyArt Instance { get; private set; }

        public IEnumerable<GameObject> LoadedModels
        {
            get
            {
                foreach (var model in loaded.Values)
                    if (model) yield return model;
            }
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public GameObject Get(string key) => IsMazeKit(key) && !MazeKitReady(key) ? null : Load(PathOf(key));

        // a theme's kit is used once its materials are made (PrototypeBuilder.MazeKit leaves this marker beside the pieces): a half-landed kit shows the old look
        public const string MazeKitReadyMarker = "MazeKitReady";
        readonly Dictionary<string, bool> kitReady = new();

        bool MazeKitReady(string key)
        {
            string folder = PathOf(key);
            folder = folder.Substring(0, folder.LastIndexOf('/') + 1);
            if (!kitReady.TryGetValue(folder, out bool ready))
                kitReady[folder] = ready = Resources.Load<TextAsset>(folder + MazeKitReadyMarker);
            return ready;
        }

        /// <summary>Resources path of a key: the labyrinth kits' MZ_&lt;CODE&gt;_* pieces sit in MazeKit/&lt;Theme&gt;/, a key with a slash is a path under Resources, the rest in Party/</summary>
        public static string PathOf(string key)
        {
            if (key.IndexOf('/') >= 0) return key;
            if (key.StartsWith(MazeKitPrefix, System.StringComparison.Ordinal) && key.Length > 7 && key[6] == '_')
            {
                string theme = MazeKitTheme(key.Substring(3, 3));
                if (theme != null) return $"MazeKit/{theme}/{key}";
            }
            return "Party/" + key;
        }

        public const string MazeKitPrefix = "MZ_";

        /// <summary>The labyrinth kit's folder for its theme code (GDN, CRN, TPL, LIB); null for none</summary>
        public static string MazeKitTheme(string code) => code switch
        {
            "GDN" => "Garden",
            "CRN" => "Corn",
            "TPL" => "Temple",
            "LIB" => "Library",
            _ => null,
        };

        /// <summary>A labyrinth kit piece: shown with its own materials, placed whole</summary>
        public static bool IsMazeKit(string key) => key != null && key.StartsWith(MazeKitPrefix, System.StringComparison.Ordinal);

        public GameObject GetWeapon(string file) => Load("Weapons/" + file);

        /// <summary>Forgets the models read so far; Resources.UnloadUnusedAssets frees them</summary>
        public void ReleaseModels()
        {
            loaded.Clear();
            kitReady.Clear();
        }

        GameObject Load(string path)
        {
            if (!loaded.TryGetValue(path, out var model))
                loaded[path] = model = Resources.Load<GameObject>(path);
            return model;
        }
    }
}
