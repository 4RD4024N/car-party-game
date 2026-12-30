using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A car park's bay lamps in one mesh and one draw, bay after bay: a lamp's colour is in its corners (CarParty/Map Coat), rewritten only when one changes.</summary>
    [RequireComponent(typeof(MeshFilter))]
    public sealed class ParkBayLamps : MonoBehaviour
    {
        // the coat's alpha: up to a half how smooth a paint is, above it a lamp's brightness over four
        const byte Unlit = 90, Burning = 255;

        [Tooltip("How many corners of the mesh each bay's lamp has.")]
        [SerializeField] int corners;

        Mesh mesh;
        Color32[] colours;
        bool changed;

        public int Corners { get => corners; set => corners = value; }

        public void Show(int bay, Color colour, bool lit)
        {
            if (!mesh)
            {
                var filter = GetComponent<MeshFilter>();
                mesh = Instantiate(filter.sharedMesh);
                mesh.name = filter.sharedMesh.name;
                mesh.MarkDynamic();
                mesh.hideFlags = HideFlags.DontSave;
                filter.sharedMesh = mesh;
                colours = mesh.colors32;
            }
            Color32 c = colour;
            c.a = lit ? Burning : Unlit;
            for (int i = bay * corners; i < (bay + 1) * corners && i < colours.Length; i++) colours[i] = c;
            changed = true;
        }

        void LateUpdate() => Flush();

        public void Flush()
        {
            if (!changed) return;
            changed = false;
            mesh.colors32 = colours;
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
        }
    }
}
