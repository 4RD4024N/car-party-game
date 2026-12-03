using System.Reflection;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Keeps a ball behind the fjord rink's shut goals from scoring: limits goalDepth, or lifts goal height while one is there</summary>
    public class FootballIceRink : MonoBehaviour
    {
        [Tooltip("The pitch frame the mode works in (+X toward Mavi's goal; stretched along X so the mode's goal line lands on these goals).")]
        [SerializeField] Transform field;
        [SerializeField] Rigidbody[] balls = System.Array.Empty<Rigidbody>();
        [Tooltip("Metres from the centre spot to each goal line.")]
        [SerializeField] float goalLine = 50f;
        [Tooltip("Metres from the goal line to the goal's back net, inside.")]
        [SerializeField] float goalDepth = 3.5f;
        [Tooltip("A ball's centre further than this (metres, along X, either way) is behind a goal: no goal can count.")]
        [SerializeField] float behindFrom = 53.4f;

        static readonly FieldInfo GoalHeightField = typeof(FootballMode).GetField("goalHeight", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo GoalDepthField = typeof(FootballMode).GetField("goalDepth", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        const float OutOfReach = -10000f;

        FootballMode mode;
        float savedHeight, savedDepth;
        bool depthSet, heightLowered;

        public void Configure(Transform field, Rigidbody[] balls, float goalLine, float goalDepth, float behindFrom)
        {
            this.field = field;
            this.balls = balls;
            this.goalLine = goalLine;
            this.goalDepth = goalDepth;
            this.behindFrom = behindFrom;
        }

        FootballMode Mode
        {
            get
            {
                if (!mode) mode = FindFirstObjectByType<FootballMode>(FindObjectsInactive.Include);
                return mode;
            }
        }

        void Start()
        {
            var m = Mode;
            if (!m || GoalDepthField == null || GoalDepthField.FieldType != typeof(float) || !field) return;
            // the mode's limit is in frame units (X stretched by the frame scale)
            float stretch = Mathf.Max(0.001f, Mathf.Abs(field.lossyScale.x / Mathf.Max(0.001f, transform.lossyScale.x)));
            savedDepth = (float)GoalDepthField.GetValue(m);
            GoalDepthField.SetValue(m, goalDepth / stretch);
            depthSet = true;
        }

        void FixedUpdate() => Guard();

        void Update() => Guard();

        void Guard()
        {
            if (depthSet || GoalHeightField == null || !field) return;
            var m = Mode;
            if (!m) return;
            bool behind = false;
            foreach (var b in balls)
            {
                if (!b) continue;
                Vector3 local = field.InverseTransformPoint(b.position);
                float metres = Mathf.Abs(local.x * field.lossyScale.x);
                if (metres > behindFrom && local.y > -5f) behind = true;
            }
            if (behind && !heightLowered)
            {
                savedHeight = (float)GoalHeightField.GetValue(m);
                GoalHeightField.SetValue(m, OutOfReach);
                heightLowered = true;
            }
            else if (!behind && heightLowered) Restore();
        }

        void Restore()
        {
            if (heightLowered && mode && (float)GoalHeightField.GetValue(mode) == OutOfReach) GoalHeightField.SetValue(mode, savedHeight);
            heightLowered = false;
        }

        void OnDisable() => Restore();

        void OnDestroy()
        {
            Restore();
            if (depthSet && mode) GoalDepthField.SetValue(mode, savedDepth);
            depthSet = false;
        }
    }
}
