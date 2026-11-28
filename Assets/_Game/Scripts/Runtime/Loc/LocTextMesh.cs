using UnityEngine;

namespace CarParty.Localization
{
    /// <summary>
    /// A TextMesh in the world (a sign) written from the language tables: <see cref="Key"/> in the language picked in the
    /// settings, written again whenever it changes (<see cref="Loc.Changed"/>).
    /// </summary>
    [RequireComponent(typeof(TextMesh))]
    public class LocTextMesh : MonoBehaviour
    {
        string key;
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
