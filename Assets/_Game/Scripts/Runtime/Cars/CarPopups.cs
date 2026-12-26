using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Pop-up headlamps: the model has them up; this lays the lids flush with the lamps off and swings them up before the
    /// bulbs light. Looks only, the hull never changes.</summary>
    sealed class CarPopups
    {
        // hinge line across the car in the body's own space (height, along), and the degrees the model stands open:
        // the numbers of the model's Blender script (popup() in gen_<car>.py)
        struct Hinge
        {
            public float height, along, open;
        }

        static readonly Dictionary<string, Hinge> Hinges = new()
        {
            ["roadster-90s"] = new Hinge { height = 0.68103f, along = -1.41322f, open = 45f },
            ["coupe-fd"] = new Hinge { height = 0.69276f, along = -1.67314f, open = 30f },
        };

        // headlamp parts that stand at another angle; 0 has no lids to move
        static readonly Dictionary<(string model, string part), float> PartOpen = new()
        {
            [("roadster-90s", "headlamps-sleepy")] = 23f,
            [("roadster-90s", "headlamps-flush")] = 0f,
        };

        const string LidName = "body_panel_headlamp_", ShellName = "Headlight_";
        const float RiseSeconds = 0.55f, FallSeconds = 0.65f;
        // the bulbs light in the last of the way up
        const float LightFrom = 0.8f;

        /// <summary>Called every frame the lids are to stay up with the lamps off: the garage while headlamps are being picked.</summary>
        public static void HoldOpen() => heldFrame = Time.frameCount;
        static int heldFrame = -10;
        static bool Held => Time.frameCount - heldFrame <= 2;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => heldFrame = -10;

        struct Piece
        {
            public Transform node;
            public Matrix4x4 rest; // in the body's space, lids up
            public Vector3 restPosition;
            public Quaternion restRotation;
        }

        readonly List<Piece> pieces = new();
        Transform body;
        Hinge hinge;
        float open, shown = -1f;

        /// <summary>The way up, 0 to 1; 1 on a car without lids.</summary>
        public float Open => pieces.Count == 0 ? 1f : open;
        /// <summary>The lids are far enough up for the bulbs to light.</summary>
        public bool Clear => Open >= LightFrom;

        /// <summary>For a newly built body, before anything has moved; the lids start where the lamps want them.</summary>
        public void Bind(Transform newBody, CarModelLibrary.Entry entry, CarParts worn, bool lit)
        {
            pieces.Clear();
            shown = -1f;
            body = newBody;
            if (!body || entry == null || !entry.model || !Hinges.TryGetValue(entry.model.name, out hinge)) return;
            if (PartOpen.TryGetValue((entry.model.name, worn[CarPartSlot.Headlamps] ?? ""), out float angle)) hinge.open = angle;
            if (hinge.open <= 0f) return;
            var toBody = body.worldToLocalMatrix;
            foreach (var node in body.GetComponentsInChildren<Transform>(true))
            {
                if (!node.name.StartsWith(LidName) && !node.name.StartsWith(ShellName)) continue;
                // a glass under its lid moves with it
                if (node.parent && node.parent.name.StartsWith(LidName)) continue;
                pieces.Add(new Piece
                {
                    node = node, rest = toBody * node.localToWorldMatrix,
                    restPosition = node.localPosition, restRotation = node.localRotation,
                });
            }
            open = lit || Held ? 1f : 0f;
            Pose();
        }

        /// <summary>One frame: <paramref name="up"/> while the lamps are on or their bulbs still glow.</summary>
        public void Step(bool up, float dt)
        {
            if (pieces.Count == 0) return;
            up |= Held;
            open = Mathf.MoveTowards(open, up ? 1f : 0f, dt / (up ? RiseSeconds : FallSeconds));
            Pose();
        }

        void Pose()
        {
            if (!body || Mathf.Approximately(open, shown)) return;
            shown = open;
            float down = hinge.open * (1f - Mathf.SmoothStep(0f, 1f, open));
            var at = new Vector3(0f, hinge.height, hinge.along);
            var turn = Quaternion.AngleAxis(-down, Vector3.right);
            foreach (var piece in pieces)
            {
                if (!piece.node) continue;
                if (down <= 0f)
                {
                    piece.node.localPosition = piece.restPosition;
                    piece.node.localRotation = piece.restRotation;
                    continue;
                }
                var stood = Matrix4x4.TRS(at - turn * at, turn, Vector3.one) * piece.rest;
                piece.node.SetPositionAndRotation(body.TransformPoint(stood.GetColumn(3)), body.rotation * (turn * piece.rest.rotation));
            }
        }
    }
}
