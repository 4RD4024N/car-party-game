using System.Reflection;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The ice fjord's rink (Map_Football_Fjord) has its goals 10 m in from the ends, shut at the sides, back and top, so
    /// play goes round behind them. <see cref="FootballMode"/> counts a goal for a ball past the goal line inside the
    /// mouth's width and height, however far past - so a ball rolling round behind a goal would score. This keeps that
    /// from happening while the map is loaded:
    /// <list type="bullet">
    /// <item>when the mode has a <c>goalDepth</c> field (the integration's limit: no goal further than that past the
    /// line, in the pitch frame's units), it is set to this rink's goal depth, and put back to what it was when the map
    /// goes;</item>
    /// <item>without it, while any ball is behind a goal (further out than the goal's back can hold a ball) the mode's
    /// goal height is put out of reach and given back as soon as no ball is there. A ball cannot get from behind a goal
    /// into it, nor from inside it out behind, without passing round the shut box, so a check per physics step and per
    /// frame is never late.</item>
    /// </list>
    /// Built by PrototypeBuilder.FootballIce; nothing networked (the host's mode is the one that scores).
    /// </summary>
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
            // The mode's limit is in the frame's units (its X is stretched by the frame's scale).
            float stretch = Mathf.Max(0.001f, Mathf.Abs(field.lossyScale.x / Mathf.Max(0.001f, transform.lossyScale.x)));
            savedDepth = (float)GoalDepthField.GetValue(m);
            GoalDepthField.SetValue(m, goalDepth / stretch);
            depthSet = true;
        }

        void FixedUpdate() => Guard();

        void Update() => Guard();

        // Without the mode's own depth limit: the goal height out of reach while a ball is behind a goal.
        void Guard()
        {
            if (depthSet || GoalHeightField == null || !field) return;
            var m = Mode;
            if (!m) return;
            bool behind = false;
            foreach (var b in balls)
            {
                if (!b) continue;
                // the ball's distance along the frame's X in metres (the frame is stretched along X)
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
