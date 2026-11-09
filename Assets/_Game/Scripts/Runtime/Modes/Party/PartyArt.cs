using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The modelled parts of the party arenas (Assets/_Game/Art/Resources/Party/&lt;key&gt;.fbx, made in Blender) and the
    /// combat race's (Art/Resources/Weapons), by key. Where a part has a model, <see cref="ArenaKit"/> shows it in place
    /// of its plain shape, fitted to the shape's box, and keeps the shape's collider; where none has come yet the shape
    /// stays as it is. A model is read from disk when first asked for and let go with its map
    /// (<see cref="ReleaseModels"/>), so the memory only ever holds the models of the map in play.
    /// </summary>
    public class PartyArt : MonoBehaviour
    {
        [Tooltip("The colour palette the models are mapped onto (the city's), put on every part of them.")]
        [SerializeField] Material palette;

        // By Resources path; a part without a model is kept too (as null), so it is looked for once.
        readonly Dictionary<string, GameObject> loaded = new();

        public Material Palette => palette;

        public static PartyArt Instance { get; private set; }

        /// <summary>The models read in for the map in play.</summary>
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

        /// <summary>A combat race model by its file name in Art/Resources/Weapons.</summary>
        public GameObject GetWeapon(string file) => Load("Weapons/" + file);

        /// <summary>Forgets the models read so far: unused once their map is gone, Resources.UnloadUnusedAssets frees them.</summary>
        public void ReleaseModels() => loaded.Clear();

        GameObject Load(string path)
        {
            if (!loaded.TryGetValue(path, out var model))
                loaded[path] = model = Resources.Load<GameObject>(path);
            return model;
        }
    }
}
