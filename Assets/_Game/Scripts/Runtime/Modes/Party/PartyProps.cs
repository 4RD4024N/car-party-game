using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Small things several modes put up: the repair kit, what the drones drop, checkpoint flags, masts, cables (Resources/PartyProps, made by PropKit from ArtSource/PartyProps/props.py).</summary>
    public class PartyProps : PieceLook
    {
        static PartyProps loaded;
        public static PartyProps Instance => loaded ? loaded : loaded = Resources.Load<PartyProps>("PartyProps");

        /// <summary>Shows a piece where the plain shape stood; the shape stays for its collider and is what moves. The piece keeps its own size, times <paramref name="stretch"/>.</summary>
        /// <returns>The piece's renderer; the shape's own without the model.</returns>
        public static Renderer Wear(GameObject shape, string piece, Vector3? stretch = null) => Put(shape, piece, Divide(stretch ?? Vector3.one, shape.transform.lossyScale));

        /// <summary>The same for a piece modelled one metre each way: it fills the shape.</summary>
        public static Renderer Fill(GameObject shape, string piece) => Put(shape, piece, Vector3.one);

        static Renderer Put(GameObject shape, string piece, Vector3 scale)
        {
            var own = shape.GetComponent<Renderer>();
            var look = Instance ? Instance.Stand(piece, shape.transform, own.shadowCastingMode) : null;
            if (!look) return own;
            look.transform.localScale = scale;
            own.enabled = false;
            return look;
        }

        /// <summary>A cable as long as the thin box it replaces, a socket at each end.</summary>
        public static void Hang(GameObject shape)
        {
            Vector3 size = shape.transform.lossyScale;
            if (!Wear(shape, "Cable", new Vector3(1f, size.y, 1f)).transform.IsChildOf(shape.transform) || shape.GetComponent<Renderer>().enabled) return;
            foreach (float end in new[] { -1f, 1f })
                Place(shape.transform.parent, "Cuff", shape.transform.position + Vector3.up * (end * (size.y * 0.5f - 0.1f)), Quaternion.Euler(end > 0f ? 0f : 180f, 0f, 0f));
        }

        /// <summary>A piece by itself, turned and sized in the world.</summary>
        public static Renderer Place(Transform parent, string piece, Vector3 at, Quaternion turn, Vector3? stretch = null)
        {
            var look = Instance ? Instance.Stand(piece, parent) : null;
            if (!look) return null;
            look.transform.SetPositionAndRotation(at, turn * look.transform.localRotation);
            look.transform.localScale = stretch ?? Vector3.one;
            return look;
        }

        static Vector3 Divide(Vector3 a, Vector3 b) => new(a.x / b.x, a.y / b.y, a.z / b.z);
    }
}
