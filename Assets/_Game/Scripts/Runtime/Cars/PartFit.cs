using System.Collections;
using System.Collections.Generic;
using CarParty.Audio;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>A part or a set of wheels just picked comes onto the car from a little way off and knocks it on its springs.
    /// Looks only. The nodes stand away from their places for the picture alone: everything else finds them where they belong.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(1000)]
    public sealed class PartFit : MonoBehaviour
    {
        const float Seconds = 0.24f, WheelStagger = 0.05f, Away = 0.34f, WheelAway = 0.4f;
        // share of its width a piece that wraps both flanks starts wider by
        const float Wider = 0.16f;

        struct Piece
        {
            public Transform node;
            public Vector3 from;        // car space, m; zero: closes in on the car from both sides
            public Vector3 knock;       // pitch, roll (deg/s), heave (m/s) when it is home
            public float delay;
            public bool home;
            public Vector3 position, scale;
        }

        static readonly WaitForEndOfFrame FrameEnd = new();

        readonly List<Piece> pieces = new();
        CarController car;
        float began;
        bool moved;

        /// <summary>For a car whose body was just built again with other parts, or other wheels, on the same model.</summary>
        public static void Play(CarVisuals visuals, CarModelLibrary.Entry entry, CarParts old, CarParts now, bool wheels)
        {
            if (!visuals.isActiveAndEnabled || !visuals.TryGetComponent(out CarController car) || !car.BodyVisual || !car.IsInWorld) return;
            if (!visuals.TryGetComponent(out PartFit fit)) fit = visuals.gameObject.AddComponent<PartFit>();
            fit.Begin(car, entry, old, now, wheels);
        }

        void Begin(CarController owner, CarModelLibrary.Entry entry, CarParts old, CarParts now, bool wheels)
        {
            PutBack();
            car = owner;
            pieces.Clear();
            began = Time.unscaledTime;
            bool taken = false;
            if (entry.parts != null)
                foreach (CarPartSlot slot in System.Enum.GetValues(typeof(CarPartSlot)))
                {
                    if (old[slot] == now[slot]) continue;
                    taken = true;
                    // what is on the car now: the new part's nodes, or the stock ones the old part had taken the place of
                    var names = new HashSet<string>();
                    Names(entry.PartAt(slot, entry.PartIndex(slot, old[slot])), names);
                    Names(entry.PartAt(slot, entry.PartIndex(slot, now[slot])), names);
                    Find(car.BodyVisual, names, slot);
                }
            if (wheels)
            {
                int i = 0;
                foreach (var wheel in car.Wheels)
                    if (wheel.visual)
                    {
                        float side = Mathf.Sign(transform.InverseTransformPoint(wheel.visual.position).x);
                        pieces.Add(new Piece { node = wheel.visual, from = new Vector3(side * WheelAway, 0f, 0f), delay = WheelStagger * i++, knock = new Vector3(0f, side * -12f, 0.05f) });
                    }
            }
            enabled = pieces.Count > 0;
            // a part taken off with nothing in its place: the car only rises a little
            if (!enabled && taken) car.KickBodyHeave(0.2f);
        }

        static void Names(CarPart part, HashSet<string> into)
        {
            if (part == null || !part.model) return;
            foreach (Transform holder in part.model.transform)
                foreach (Transform node in holder)
                    if (!node.name.StartsWith(CarPart.WithoutName)) into.Add(node.name);
        }

        void Find(Transform node, HashSet<string> names, CarPartSlot slot)
        {
            if (names.Contains(node.name))
            {
                if (!pieces.Exists(p => p.node == node) && Middle(node, out var middle)) pieces.Add(Make(node, slot, middle));
                return; // what hangs on it comes along
            }
            foreach (Transform child in node) Find(child, names, slot);
        }

        // car space
        bool Middle(Transform node, out Vector3 middle)
        {
            middle = default;
            bool any = false;
            var box = new Bounds();
            foreach (var filter in node.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh) continue;
                var at = transform.InverseTransformPoint(filter.transform.TransformPoint(filter.sharedMesh.bounds.center));
                if (any) box.Encapsulate(at);
                else box = new Bounds(at, Vector3.zero);
                any = true;
            }
            middle = box.center;
            return any;
        }

        Piece Make(Transform node, CarPartSlot slot, Vector3 middle)
        {
            var piece = new Piece { node = node };
            bool sided = Mathf.Abs(middle.x) > 0.3f;
            switch (slot)
            {
                case CarPartSlot.BumperFront or CarPartSlot.Lip or CarPartSlot.Grille or CarPartSlot.Headlamps:
                    piece.from = Vector3.forward * Away;
                    piece.knock = new Vector3(24f, 0f, -0.15f);
                    break;
                case CarPartSlot.BumperRear or CarPartSlot.Taillamps or CarPartSlot.Exhaust:
                    piece.from = Vector3.back * Away;
                    piece.knock = new Vector3(-24f, 0f, -0.15f);
                    break;
                case CarPartSlot.Mirrors or CarPartSlot.Skirts or CarPartSlot.Fenders:
                    if (sided) piece.from = new Vector3(Mathf.Sign(middle.x) * Away, 0f, 0f);
                    piece.knock = new Vector3(0f, sided ? -Mathf.Sign(middle.x) * 14f : 18f, -0.15f);
                    break;
                default:
                    piece.from = Vector3.up * Away;
                    piece.knock = new Vector3(middle.z > 0.3f ? 18f : middle.z < -0.3f ? -18f : 0f, 0f, -0.4f);
                    break;
            }
            return piece;
        }

        void LateUpdate()
        {
            PutBack();
            float since = Time.unscaledTime - began;
            bool any = false, landed = false;
            var right = transform.right;
            for (int i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[i];
                if (piece.home) continue;
                if (!piece.node || !piece.node.IsChildOf(transform))
                {
                    piece.home = true;
                    pieces[i] = piece;
                    continue;
                }
                float t = Mathf.Clamp01((since - piece.delay) / Seconds), far = 1f - t * t * t;
                if (t >= 1f)
                {
                    piece.home = true;
                    pieces[i] = piece;
                    landed = true;
                    car.KickBodyLean(piece.knock.x, piece.knock.y);
                    car.KickBodyHeave(piece.knock.z);
                    continue;
                }
                any = true;
                piece.position = piece.node.localPosition;
                piece.scale = piece.node.localScale;
                pieces[i] = piece;
                moved = true;
                if (piece.from != Vector3.zero)
                {
                    piece.node.position += transform.TransformVector(piece.from * far);
                    continue;
                }
                // wider about the car's middle, along whichever of the node's axes lies across it
                float wide = 1f + Wider * far;
                var across = piece.node.InverseTransformDirection(right);
                int axis = Mathf.Abs(across.x) > 0.9f ? 0 : Mathf.Abs(across.y) > 0.9f ? 1 : 2;
                var scale = piece.scale;
                scale[axis] *= wide;
                piece.node.localScale = scale;
                float out_ = Vector3.Dot(piece.node.position - transform.position, right);
                piece.node.position += right * (out_ * (wide - 1f));
            }
            if (landed) SoundBank.PlayAt(SoundBank.Ratchet, transform.position, 0.5f);
            if (moved) StartCoroutine(AfterPicture());
            if (!any) enabled = false;
        }

        IEnumerator AfterPicture()
        {
            yield return FrameEnd;
            PutBack();
        }

        void PutBack()
        {
            if (!moved) return;
            moved = false;
            foreach (var piece in pieces)
            {
                if (piece.home || !piece.node) continue;
                piece.node.localPosition = piece.position;
                piece.node.localScale = piece.scale;
            }
        }

        void OnDisable() => PutBack();
    }
}
