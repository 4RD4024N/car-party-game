using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Where cars stir the water, for every water shader (WaterWake.hlsl): rings and foam left behind them, and the
    /// cars still in it for the bow wave. Each machine feeds it from the cars it draws, so nothing goes over the network</summary>
    public static class WaterWakes
    {
        public const int Count = 48, Cars = 8;
        const float Life = 3.2f;

        static readonly Vector4[] wakes = new Vector4[Count];
        static readonly Vector4[] cars = new Vector4[Cars];
        static readonly Object[] carOwners = new Object[Cars];
        static readonly float[] carSeen = new float[Cars];
        static int next;
        static int pushedFrame = -1;
        static bool dirty = true;

        static readonly int WakesId = Shader.PropertyToID("_WaterWakes"),
            CarsId = Shader.PropertyToID("_WaterWakeCars"),
            NowId = Shader.PropertyToID("_WaterWakeNow");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            System.Array.Clear(wakes, 0, Count);
            System.Array.Clear(cars, 0, Cars);
            System.Array.Clear(carOwners, 0, Cars);
            System.Array.Clear(carSeen, 0, Cars);
            next = 0;
            pushedFrame = -1;
            dirty = true;
        }

        /// <summary>A ring of waves and a patch of foam from this point on the water; strength about 0.3 (a slow roll) to 2 (a car dropping in)</summary>
        public static void Stir(Vector3 at, float strength)
        {
            wakes[next] = new Vector4(at.x, at.z, Time.time, Mathf.Clamp(strength, 0.05f, 2.5f));
            next = (next + 1) % Count;
            dirty = true;
        }

        /// <summary>This car is in the water this frame, moving so (its bow wave and wake arms)</summary>
        public static void InWater(Object owner, Vector3 at, Vector3 velocity)
        {
            int free = -1, oldest = 0;
            for (int i = 0; i < Cars; i++)
            {
                if (carOwners[i] == owner)
                {
                    free = i;
                    break;
                }
                if (free < 0 && (!carOwners[i] || Time.time - carSeen[i] > 0.25f)) free = i;
                if (carSeen[i] < carSeen[oldest]) oldest = i;
            }
            if (free < 0) free = oldest;
            carOwners[free] = owner;
            carSeen[free] = Time.time;
            cars[free] = new Vector4(at.x, at.z, velocity.x, velocity.z);
            dirty = true;
        }

        /// <summary>Once a frame, from any car: hand the shaders the clock and what changed</summary>
        public static void Push()
        {
            if (pushedFrame == Time.frameCount) return;
            pushedFrame = Time.frameCount;
            Shader.SetGlobalFloat(NowId, Time.time);
            // cars that left the water stop pushing a bow wave
            for (int i = 0; i < Cars; i++)
            {
                if (cars[i] == Vector4.zero || Time.time - carSeen[i] < 0.12f) continue;
                cars[i] = Vector4.zero;
                carOwners[i] = null;
                dirty = true;
            }
            for (int i = 0; i < Count; i++)
                if (wakes[i].w > 0f && Time.time - wakes[i].z > Life)
                {
                    wakes[i] = Vector4.zero;
                    dirty = true;
                }
            if (!dirty) return;
            dirty = false;
            Shader.SetGlobalVectorArray(WakesId, wakes);
            Shader.SetGlobalVectorArray(CarsId, cars);
        }
    }
}
