using CarParty.Core;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Road grime on the paint (Car Paint Damage's _Dirt): slow on tarmac, fast on loose ground, faster when sliding. Kept for the match, clean back in the room. Visual only, worked out per machine.</summary>
    [DisallowMultipleComponent]
    public class CarDirt : MonoBehaviour
    {
        // per metre, 1 = as dirty as it gets: ~15 km of clean road, 1.2 km of dirt track
        const float CleanPerMetre = 1f / 15000f;
        const float LoosePerMetre = 1f / 1200f;
        // a sliding tyre throws up more (times the rate at full slide)
        const float SlideBoost = 2.5f;
        // a bigger jump in one frame is a respawn or teleport, not driving
        const float TeleportDistance = 6f;

        static readonly int DirtId = Shader.PropertyToID("_Dirt"), DirtColorId = Shader.PropertyToID("_DirtColor"),
            DirtFrameId = Shader.PropertyToID("_DirtFrame"), ScrubId = Shader.PropertyToID("_Scrub");
        // a sliding tyre's tread is rubbed clean within a third of a second and dulls again over a few
        const float ScrubRise = 3f, ScrubFade = 0.35f;
        static readonly Color RoadGrime = new(0.34f, 0.28f, 0.21f);

        CarController car;
        CarVisuals visuals;
        Material bound;
        int boundBody = -1;
        readonly float[] scrub = new float[4];
        Vector3 lastPosition;
        float ground;
        float amount;
        Color mud = RoadGrime;
        GameManager subscribed;

        public float Amount => amount;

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
            if (paint != bound || visuals.BodyVersion != boundBody)
            {
                bound = paint;
                boundBody = visuals.BodyVersion;
                ground = MeasureGround();
                System.Array.Clear(scrub, 0, scrub.Length);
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
                    // takes the colour of the loose ground, a little at a time
                    var target = Color.Lerp(RoadGrime, under / touching, loose);
                    mud = Color.Lerp(mud, target, Mathf.Clamp01(moved * rate * 4f));
                }
            }

            paint.SetFloat(DirtId, amount);
            // crash marks are drawn in this frame too, so it is set on a clean car as well
            var frame = Matrix4x4.Translate(new Vector3(0f, -ground, 0f)) * car.UnleanedBodyFrame();
            paint.SetMatrix(DirtFrameId, frame);
            if (amount > 0f) paint.SetColor(DirtColorId, mud);
            foreach (var grimed in visuals.GrimedMaterials)
            {
                if (!grimed) continue;
                grimed.SetFloat(DirtId, amount);
                grimed.SetColor(DirtColorId, mud);
                grimed.SetMatrix(DirtFrameId, frame);
            }

            var wheels = car.Wheels;
            for (int i = 0; i < scrub.Length && i < wheels.Count; i++)
            {
                float sliding = car.IsInWorld && wheels[i].grounded ? Mathf.Clamp01(wheels[i].slide) : 0f;
                scrub[i] = Mathf.MoveTowards(scrub[i], sliding, (sliding > scrub[i] ? ScrubRise : ScrubFade) * Time.deltaTime);
            }
            foreach (var (wheel, tyre) in visuals.TyreMaterials)
            {
                if (!tyre) continue;
                tyre.SetFloat(DirtId, amount);
                tyre.SetColor(DirtColorId, mud);
                tyre.SetFloat(ScrubId, wheel < scrub.Length ? scrub[wheel] : 0f);
            }
        }

        // bottom of the tyres in car space, car standing: where the grime is measured up from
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
