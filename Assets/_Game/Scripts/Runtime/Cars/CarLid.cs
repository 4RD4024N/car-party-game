using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>The lid over the engine (bonnet, or the engine lid behind the seats) swung open while the garage shows what is under
    /// it. Looks only: the lid is the model's own panel, put back as it was once nobody holds it.</summary>
    [DisallowMultipleComponent]
    public sealed class CarLid : MonoBehaviour
    {
        const float OpenAngle = 62f, OpenSeconds = 0.45f;

        struct Piece
        {
            public Transform node;
            public Vector3 position;
            public Quaternion rotation;
        }

        readonly List<Piece> pieces = new();
        CarVisuals visuals;
        CarDamage damage;
        Vector3 hinge;      // car space, a point of the line across the car
        bool behind;
        float open;
        int heldFrame;

        /// <summary>Called every frame the lid is to stay open.</summary>
        public static void HoldOpen(CarController car)
        {
            if (!car.TryGetComponent(out CarLid lid)) lid = car.gameObject.AddComponent<CarLid>();
            lid.heldFrame = Time.frameCount;
        }

        void Awake()
        {
            visuals = GetComponent<CarVisuals>();
            damage = GetComponent<CarDamage>();
        }

        // after the car's own movers
        void LateUpdate()
        {
            bool held = Time.frameCount - heldFrame <= 2;
            // a part picked builds the body anew: its lid is another one, shut
            if (pieces.Count == 0 || !pieces[0].node || !pieces[0].node.IsChildOf(transform)) Find();
            open = Mathf.MoveTowards(open, held ? 1f : 0f, Time.unscaledDeltaTime / OpenSeconds);
            if (damage) damage.ShowUnderLid(open > 0f && pieces.Count > 0, behind);
            Pose();
            if (!held && open <= 0f) Destroy(this);
        }

        void OnDisable()
        {
            open = 0f;
            Pose();
            if (damage) damage.ShowUnderLid(false, behind);
        }

        void Find()
        {
            pieces.Clear();
            if (!visuals || !visuals.EngineSpot(out var engine) || !TryGetComponent(out CarController car)) return;
            behind = engine.z < car.BodyBounds.center.z;
            string name = CarDamage.PanelPrefix + (behind ? "boot" : "bonnet");
            var box = new Bounds();
            foreach (var node in GetComponentsInChildren<Transform>())
            {
                if (!node.name.StartsWith(name) || (node.parent && node.parent.name.StartsWith(name))) continue;
                pieces.Add(new Piece { node = node, position = node.localPosition, rotation = node.localRotation });
                foreach (var filter in node.GetComponentsInChildren<MeshFilter>())
                {
                    if (!filter.sharedMesh) continue;
                    var own = filter.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = own.center + Vector3.Scale(own.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                        var at = transform.InverseTransformPoint(filter.transform.TransformPoint(corner));
                        if (box.size == Vector3.zero && box.center == Vector3.zero) box = new Bounds(at, Vector3.one * 1e-4f);
                        else box.Encapsulate(at);
                    }
                }
            }
            // hung on its edge by the cabin, which on every car is its high one
            hinge = new Vector3(0f, box.max.y, behind ? box.max.z : box.min.z);
        }

        void Pose()
        {
            float angle = OpenAngle * Mathf.SmoothStep(0f, 1f, open);
            var turn = Quaternion.AngleAxis(behind ? angle : -angle, Vector3.right);
            foreach (var piece in pieces)
            {
                if (!piece.node) continue;
                piece.node.SetLocalPositionAndRotation(piece.position, piece.rotation);
                if (angle <= 0f) continue;
                var at = transform.InverseTransformPoint(piece.node.position);
                piece.node.SetPositionAndRotation(transform.TransformPoint(hinge + turn * (at - hinge)),
                    transform.rotation * turn * Quaternion.Inverse(transform.rotation) * piece.node.rotation);
            }
        }
    }
}
