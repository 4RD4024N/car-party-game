using CarParty.Core;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Road grime building up on the paint as the car drives (CarParty/Car Paint Damage's _Dirt): slowly on clean
    /// tarmac, fast on loose ground (a surface that throws dust or clods, see Surfaces.DriveSurface), faster still when
    /// the tyres slide. It climbs from the sills and bumpers up the doors and takes the colour of what was driven
    /// through. Kept for the whole match; back in the room the car is clean again.
    /// <para>
    /// Only the look, worked out on every machine from the car's own movement and wheels (no network traffic): two
    /// machines may show a little more or less of it.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public class CarDirt : MonoBehaviour
    {
        // How much one metre adds (1 = as dirty as it gets): about 15 km of clean road, 1.2 km of dirt track.
        const float CleanPerMetre = 1f / 15000f;
        const float LoosePerMetre = 1f / 1200f;
        // A sliding tyre throws up more (at full slide, this many times the rate).
        const float SlideBoost = 2.5f;
        // A jump further than this in one frame is a respawn or a teleport, not driving.
        const float TeleportDistance = 6f;

        static readonly int DirtId = Shader.PropertyToID("_Dirt"), DirtColorId = Shader.PropertyToID("_DirtColor"),
            DirtFrameId = Shader.PropertyToID("_DirtFrame");
        static readonly Color RoadGrime = new(0.34f, 0.28f, 0.21f);

        CarController car;
        CarVisuals visuals;
        Material bound;
        Vector3 lastPosition;
        float ground;               // car space y of the bottom of the tyres, the car standing
        float amount;
        Color mud = RoadGrime;
        GameManager subscribed;

        /// <summary>How dirty the car is, 0 clean .. 1.</summary>
        public float Amount => amount;

        /// <summary>Washed clean.</summary>
        public void Clean() => amount = 0f;

        void Awake()
        {
            car = GetComponent<CarController>();
            visuals = GetComponent<CarVisuals>();
        }

        void OnEnable() => lastPosition = transform.position;

        void OnDisable()
        {
            if (subscribed) subscribed.StateChanged -= OnStateChanged;
            subscribed = null;
        }

        void OnStateChanged(GameState state)
        {
            if (state == GameState.Lobby) Clean();
        }

        void LateUpdate()
        {
            if (subscribed != GameManager.Instance)
            {
                if (subscribed) subscribed.StateChanged -= OnStateChanged;
                subscribed = GameManager.Instance;
                if (subscribed) subscribed.StateChanged += OnStateChanged;
            }
            var paint = visuals ? visuals.PaintMaterial : null;
            Vector3 position = transform.position;
            float moved = Vector3.Distance(position, lastPosition);
            lastPosition = position;
            if (!paint || !car) return;
            if (paint != bound)
            {
                bound = paint;
                ground = MeasureGround();
            }

            if (car.IsInWorld && moved > 0.0005f && moved < TeleportDistance)
            {
                float loose = 0f, slide = 0f;
                Color under = Color.black;
                int touching = 0;
                foreach (var wheel in car.Wheels)
                {
                    if (!wheel.grounded || !wheel.surface) continue;
                    var surface = wheel.surface;
                    loose += Mathf.Clamp01(surface.drivingDust * 0.5f + surface.debrisAmount * 0.4f);
                    slide += Mathf.Clamp01(wheel.slide);
                    under += surface.debrisColorA;
                    touching++;
                }
                if (touching > 0)
                {
                    loose /= touching;
                    slide /= touching;
                    float rate = Mathf.Lerp(CleanPerMetre, LoosePerMetre, loose) * (1f + slide * SlideBoost);
                    amount = Mathf.Min(1f, amount + moved * rate);
                    // The grime takes the colour of the loose ground it picks up, a little at a time.
                    var target = Color.Lerp(RoadGrime, under / touching, loose);
                    mud = Color.Lerp(mud, target, Mathf.Clamp01(moved * rate * 4f));
                }
            }

            paint.SetFloat(DirtId, amount);
            if (amount <= 0f) return;
            paint.SetColor(DirtColorId, mud);
            paint.SetMatrix(DirtFrameId, Matrix4x4.Translate(new Vector3(0f, -ground, 0f)) * transform.worldToLocalMatrix);
        }

        // The bottom of the tyres in car space, the car standing: where the grime is measured up from.
        float MeasureGround()
        {
            float lowest = float.PositiveInfinity;
            foreach (var wheel in car.Wheels)
            {
                if (!wheel.visual) continue;
                float radius = wheel.visualRadius > 0.05f ? wheel.visualRadius : 0.33f;
                lowest = Mathf.Min(lowest, wheel.visualRestPosition.y - radius);
            }
            return float.IsFinite(lowest) ? lowest : 0f;
        }
    }
}
