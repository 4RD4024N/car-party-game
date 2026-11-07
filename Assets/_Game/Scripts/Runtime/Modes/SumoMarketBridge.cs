using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// An arched canal bridge between two heaving market barges (<see cref="SumoMarketHeave"/>): its ends rest on
    /// both, so it rises by their mean and tips by their difference over its span, always meeting both decks.
    /// Same clock as the barges, so the same on every machine.
    /// </summary>
    [DisallowMultipleComponent]
    public class SumoMarketBridge : MonoBehaviour
    {
        [SerializeField] SumoMarketHeave from, to;
        [Tooltip("Level, from the first barge toward the second.")]
        [SerializeField] Vector3 along = Vector3.forward;
        [Tooltip("How far apart its two resting points are (m).")]
        [SerializeField] float span = 15f;

        Vector3 restPosition;
        Quaternion restRotation;

        public void Configure(SumoMarketHeave from, SumoMarketHeave to, Vector3 along, float span)
        {
            this.from = from;
            this.to = to;
            along.y = 0f;
            this.along = along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.forward;
            this.span = Mathf.Max(1f, span);
        }

        void Awake()
        {
            restPosition = transform.position;
            restRotation = transform.rotation;
            Fx.SurfaceLibrary.AttachToObject(gameObject);
        }

        void FixedUpdate() => Apply(SumoMarketHeave.Clock(true));

        void Update() => Apply(SumoMarketHeave.Clock(false));

        void Apply(double time)
        {
            if (!from || !to) return;
            float a = from.OffsetAt(time), b = to.OffsetAt(time);
            Vector3 tipped = (along * span + Vector3.up * (b - a)).normalized;
            transform.SetPositionAndRotation(restPosition + Vector3.up * ((a + b) * 0.5f),
                Quaternion.FromToRotation(along, tipped) * restRotation);
        }
    }
}
