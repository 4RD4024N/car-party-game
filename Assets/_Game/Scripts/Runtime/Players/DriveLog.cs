using CarParty.Cars;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>Counts the local car's driving into <see cref="PlayerStats"/>: distance, top speed, the longest jump,
    /// crashes, clean landings and time in rounds. Bots and other players' cars never count</summary>
    public class DriveLog : MonoBehaviour
    {
        const float FlushEvery = 20f;
        // a hit this hard (closing speed, m/s) is a crash
        const float CrashSpeed = 8f;
        // shorter hops are bumps in the road
        const float MinAir = 0.4f;

        CarController watched;
        Vector3 last;
        bool haveLast, inAir;
        float airSince, lastCrash = float.NegativeInfinity, metres, playing, nextFlush;
        Vector3 takeOff;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindAnyObjectByType<DriveLog>()) return;
            var go = new GameObject("DriveLog");
            DontDestroyOnLoad(go);
            go.AddComponent<DriveLog>();
        }

        void Update()
        {
            var local = NetworkPlayer.Local;
            var car = local && !local.IsBot ? local.Car : null;
            if (car != watched) Watch(car);
            if (Time.unscaledTime >= nextFlush) Flush();
            if (!car || !car.IsInWorld || !car.InputEnabled)
            {
                haveLast = inAir = false;
                return;
            }

            var gm = GameManager.Instance;
            if (gm && gm.IsSpawned && gm.State == GameState.Playing && local.IsInWorld) playing += Time.deltaTime;

            Vector3 at = car.transform.position;
            if (haveLast)
            {
                var step = at - last;
                step.y = 0f;
                float d = step.magnitude;
                // more than a car could cover: a respawn or a teleport, not driving
                if (d < 90f * Time.deltaTime + 0.5f) metres += d;
                else inAir = false;
            }
            last = at;
            haveLast = true;

            int grounded = car.GroundedWheelCount;
            if (grounded >= 3) PlayerStats.OfferTopSpeed(Mathf.RoundToInt(car.Velocity.magnitude * 3.6f));
            if (grounded == 0)
            {
                if (!inAir)
                {
                    inAir = true;
                    airSince = Time.time;
                    takeOff = at;
                }
            }
            else if (inAir && grounded >= 2)
            {
                inAir = false;
                float air = Time.time - airSince;
                var jump = at - takeOff;
                jump.y = 0f;
                if (air >= MinAir && air < 15f) PlayerStats.OfferAir(air, jump.magnitude);
            }
        }

        void Watch(CarController car)
        {
            if (watched)
            {
                watched.Bumped -= OnBumped;
                watched.CleanLanded -= OnCleanLanded;
            }
            watched = car;
            haveLast = inAir = false;
            if (!car) return;
            car.Bumped += OnBumped;
            car.CleanLanded += OnCleanLanded;
        }

        void OnBumped(CarController other, float impact)
        {
            if (impact < CrashSpeed || Time.time - lastCrash < 0.6f) return;
            lastCrash = Time.time;
            PlayerStats.AddCrash();
        }

        void OnCleanLanded(CarController car, float size) => PlayerStats.AddCleanLanding();

        void Flush()
        {
            nextFlush = Time.unscaledTime + FlushEvery;
            if (metres <= 0f && playing < 1f) return;
            PlayerStats.AddDistance(metres);
            metres = 0f;
            int whole = Mathf.FloorToInt(playing);
            PlayerStats.AddPlaySeconds(whole);
            playing -= whole;
            PlayerStats.Flush();
        }

        void OnApplicationQuit() => Flush();

        void OnDestroy() => Watch(null);
    }
}
