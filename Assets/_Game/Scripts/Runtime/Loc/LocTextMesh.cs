using UnityEngine;

namespace CarParty.Localization
{
    /// <summary>A world TextMesh (a sign) rewritten from <see cref="Key"/> whenever the language changes.</summary>
    [RequireComponent(typeof(TextMesh))]
    public class LocTextMesh : MonoBehaviour
    {
        [SerializeField] string key;
        TextMesh mesh;

        public string Key
        {
            get => key;
            set
            {
                key = value;
                Write();
            }
        }

        /// <summary>The sign follows this key from now on.</summary>
        public static void Follow(TextMesh sign, string key)
        {
            if (sign) sign.gameObject.AddComponent<LocTextMesh>().Key = key;
        }

        void OnEnable()
        {
            Loc.Changed += Write;
            Write();
        }

        void OnDisable() => Loc.Changed -= Write;

        void Write()
        {
            if (string.IsNullOrEmpty(key)) return;
            if (!mesh) mesh = GetComponent<TextMesh>();
            if (mesh) mesh.text = Loc.T(key);
        }
    }
}
