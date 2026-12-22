using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// How closed in the followed car is (a tunnel, a parking hall, under a bridge) and the echo that gives the engines:
    /// a few rays look for a roof and walls, the reverb on each heard engine follows. Open sky: no reverb, nothing runs.
    /// </summary>
    public static class RoomEcho
    {
        const float LookEvery = 0.1f, RoofReach = 16f, WallReach = 30f, FromGround = 1.2f;
        // per second: the walls close in at once, the open air a little slower so the tail is heard going
        const float In = 6f, Out = 3f;
        // reverb at full, in mB; below Silent it is not heard
        const float FullRoom = -900f, Silent = -10000f;
        const float SmallRoom = 4f, BigRoom = 22f;

        static readonly RaycastHit[] Hits = new RaycastHit[8];
        static float amount, target, size, sizeTarget, nextLook;

        /// <summary>0 under the open sky .. 1 in a tunnel.</summary>
        public static float Amount => amount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            amount = target = nextLook = 0f;
            size = sizeTarget = 8f;
        }

        /// <summary>Once a frame, with the car being listened to (none: open air).</summary>
        public static void Listen(Transform car)
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            if (!car) target = 0f;
            else if (now >= nextLook)
            {
                nextLook = now + LookEvery;
                target = Enclosed(car.position + Vector3.up * FromGround, car.forward, out float found);
                if (target > 0f) sizeTarget = found;
            }
            amount = Mathf.MoveTowards(amount, target, dt * (target > amount ? In : Out));
            size = amount < 0.02f ? sizeTarget : Mathf.MoveTowards(size, sizeTarget, dt * 15f);
        }

        /// <summary>How closed in a point is, 0..1, and about how far (m) its walls and roof stand.</summary>
        public static float Enclosed(Vector3 from, Vector3 along, out float room)
        {
            along = Vector3.ProjectOnPlane(along, Vector3.up);
            along = along.sqrMagnitude > 0.001f ? along.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, along);
            float sum = 0f;
            int roof = 0, walls = 0;
            void Look(Vector3 way, float reach, ref int count)
            {
                if (!Hit(from, way, reach, out float distance)) return;
                count++;
                sum += distance;
            }
            Look(Vector3.up, RoofReach, ref roof);
            // one tree or sign overhead is no roof: it has to be there on every side
            Look((Vector3.up + side * 0.7f).normalized, RoofReach, ref roof);
            Look((Vector3.up - side * 0.7f).normalized, RoofReach, ref roof);
            Look((Vector3.up + along * 0.7f).normalized, RoofReach, ref roof);
            Look((Vector3.up - along * 0.7f).normalized, RoofReach, ref roof);
            room = 8f;
            float covered = Mathf.InverseLerp(2f, 5f, roof);
            if (covered <= 0f) return 0f;
            Look(side, WallReach, ref walls);
            Look(-side, WallReach, ref walls);
            room = sum / (roof + walls);
            // a roof on posts (a bridge, a petrol station) answers only a little
            return covered * Mathf.Lerp(0.35f, 1f, walls * 0.5f);
        }

        // the nearest thing that stands still: cars and loose props are no walls
        static bool Hit(Vector3 from, Vector3 way, float reach, out float distance)
        {
            distance = reach;
            int count = Physics.RaycastNonAlloc(from, way, Hits, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].collider.attachedRigidbody || Hits[i].distance > distance || (way.y > 0.1f && IsLid(Hits[i].collider))) continue;
                distance = Hits[i].distance;
                any = true;
            }
            return any;
        }

        // the unseen lids that keep cars and the ball in an open-air arena; those over the car parks hang higher than RoofReach
        static bool IsLid(Collider roof)
        {
            string name = roof.name;
            return (name == "COL_ceiling" || name.EndsWith("Lid", System.StringComparison.Ordinal)) && !roof.TryGetComponent(out Renderer _);
        }

        /// <summary>Sets an engine's reverb to the room; off where there is no echo or the engine is not heard.</summary>
        public static void Apply(AudioReverbFilter echo, bool heard)
        {
            bool on = heard && amount > 0.01f;
            if (echo.enabled != on) echo.enabled = on;
            if (!on) return;
            echo.room = Mathf.Max(Silent, FullRoom + 2000f * Mathf.Log10(amount));
            echo.decayTime = Mathf.Lerp(0.9f, 2.8f, Mathf.InverseLerp(SmallRoom, BigRoom, size));
            // the first bounce comes back after the way to the wall and home
            echo.reflectionsDelay = Mathf.Clamp(size * 2f / 343f, 0.005f, 0.12f);
        }

        /// <summary>The filter an engine carries, bare walls: off until <see cref="Apply"/> needs it.</summary>
        public static AudioReverbFilter AddTo(GameObject engine)
        {
            var echo = engine.AddComponent<AudioReverbFilter>();
            echo.reverbPreset = AudioReverbPreset.User;
            echo.dryLevel = 0f;
            echo.room = Silent;
            echo.roomHF = -500f;
            echo.decayHFRatio = 0.7f;
            echo.reflectionsLevel = -700f;
            echo.reverbLevel = 150f;
            echo.reverbDelay = 0.02f;
            echo.diffusion = 100f;
            echo.density = 100f;
            echo.enabled = false;
            return echo;
        }
    }
}
