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

        public GameObject Get(string key) => Load("Party/" + key);

        public GameObject GetWeapon(string file) => Load("Weapons/" + file);

        /// <summary>Forgets the models read so far; Resources.UnloadUnusedAssets frees them</summary>
        public void ReleaseModels() => loaded.Clear();

        GameObject Load(string path)
        {
            if (!loaded.TryGetValue(path, out var model))
                loaded[path] = model = Resources.Load<GameObject>(path);
            return model;
        }
    }
}
