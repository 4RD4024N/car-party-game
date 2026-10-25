using System;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The modelled parts of the party arenas (Assets/_Game/Art/Party/&lt;key&gt;.fbx, made in Blender), by key. Where a
    /// part has a model, <see cref="ArenaKit"/> shows it in place of its plain shape, fitted to the shape's box, and
    /// keeps the shape's collider; where none has come yet the shape stays as it is. Filled in by
    /// the editor's upkeep (or Car Party → Update Playground From Models).
    /// </summary>
    public class PartyArt : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public string key;
            public GameObject model;
        }

        [SerializeField] Entry[] models = Array.Empty<Entry>();
        [Tooltip("The colour palette the models are mapped onto (the city's), put on every part of them.")]
        [SerializeField] Material palette;

        public Material Palette => palette;

        public static PartyArt Instance { get; private set; }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public GameObject Get(string key)
        {
            foreach (var entry in models)
                if (entry.key == key) return entry.model;
            return null;
        }
    }
}
