using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The floating market's long-tail boat (Map_Sumo_06_market): moored by a barge, every <see cref="cycleSeconds"/>
    /// it casts off and runs one lap of the lagoon in <see cref="lapSeconds"/> - easing off and in, fastest at half
    /// way (~9 m/s) - its hull skimming the barges' rims, so a car hanging over an edge gets knocked (and one that
    /// falls onto it rides along until it drives off). Its place comes from the server's clock (the barges' clock,
    /// <see cref="SumoMarketHeave.Clock"/>), so every machine sees it at the same spot; it moves through its kinematic
    /// Rigidbody, so it shoves what it meets. The propeller on its long tail whirs faster under way.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class SumoMarketBoat : MonoBehaviour
    {
        [Tooltip("The lagoon's middle (world): the lap goes round it.")]
        [SerializeField] Vector3 centre;
        [Tooltip("+1 or -1: which way round (the way its bow points at the mooring).")]
        [SerializeField] float direction = 1f;
        [SerializeField] float lapSeconds = 14f;
        [SerializeField] float cycleSeconds = 30f;
        [SerializeField] float bob = 0.05f;
        [SerializeField] Transform propeller;
        [Tooltip("The propeller's shaft, in its own space.")]
        [SerializeField] Vector3 propellerAxis = Vector3.forward;

        Rigidbody body;
        Vector3 restPosition;
        Quaternion restRotation, propellerRest;
        float propellerAngle;

        public void Configure(Vector3 centre, float direction, Transform propeller, Vector3 propellerAxis)
        {
            this.centre = centre;
            this.direction = direction < 0f ? -1f : 1f;
            this.propeller = propeller;
            this.propellerAxis = propellerAxis.sqrMagnitude > 1e-6f ? propellerAxis.normalized : Vector3.forward;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            restPosition = transform.position;
            restRotation = transform.rotation;
            if (propeller) propellerRest = propeller.localRotation;
            Fx.SurfaceLibrary.AttachToObject(gameObject);
        }

        /// <summary>How far round its lap (0..1, eased) and how fast it goes (0..1) at <paramref name="time"/>.</summary>
        public (float turn, float speed) LapAt(double time)
        {
            if (cycleSeconds <= 0f || lapSeconds <= 0f) return (0f, 0f);
            double inCycle = time - System.Math.Floor(time / cycleSeconds) * cycleSeconds;
            if (inCycle >= lapSeconds) return (0f, 0f);
            float u = (float)(inCycle / lapSeconds);
            return (u * u * (3f - 2f * u), 4f * u * (1f - u));
        }

        void Pose(double time, out Vector3 position, out Quaternion rotation)
        {
            var (turn, _) = LapAt(time);
            var round = Quaternion.AngleAxis(360f * turn * direction, Vector3.up);
            float swell = bob * Mathf.Sin((float)(time % 2.7 / 2.7) * Mathf.PI * 2f);
            position = centre + round * (restPosition - centre) + Vector3.up * swell;
            rotation = round * restRotation;
        }

        void FixedUpdate()
        {
            Pose(SumoMarketHeave.Clock(true), out var position, out var rotation);
            body.MovePosition(position);
            body.MoveRotation(rotation);
        }

        void Update()
        {
            if (!propeller) return;
            var (_, speed) = LapAt(SumoMarketHeave.Clock(false));
            propellerAngle = (propellerAngle + (240f + 1800f * speed) * Time.deltaTime) % 360f;
            propeller.localRotation = propellerRest * Quaternion.AngleAxis(propellerAngle, propellerAxis);
        }
    }
}
