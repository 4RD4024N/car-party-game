#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CarParty.Cars;
using CarParty.Fx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    /// <summary>
    /// Car feel off its wheels: righting a car lying over with A/D (ground recovery), the clean landing (dust ring and
    /// the driver's small reward) against a bad one, and how often rocket and mine blasts leave a car drivable.
    /// </summary>
    public class CarRecoveryTests
    {
        static readonly Vector3 Origin = new(600f, 0f, 0f);

        [UnitySetUp]
        public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("SumoArena");
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                LogAssert.ignoreFailingMessages = true;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "RecoveryTestFloor";
            floor.transform.position = Origin + Vector3.down * .5f;
            floor.transform.localScale = new Vector3(600f, 1f, 600f);
            floor.AddComponent<TireSurface>();
        }

        static CarController Spawn(Vector3 at, Quaternion rotation)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            var car = Object.Instantiate(prefab).GetComponent<CarController>();
            car.GetComponent<CarInput>().enabled = false;
            var driver = car.GetComponent<LocalCarDriver>();
            if (driver) driver.enabled = false;
            car.SetDrivingVersion(DrivingVersion.V1);
            // The auto-flip would right it by itself: these tests see what the car and its driver do.
            typeof(CarController).GetField("autoFlipDelay", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(car, 1000f);
            car.Teleport(at, rotation);
            car.SetInput(0f, 0f, false, false);
            return car;
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
        }

        static bool Upright(CarController car) => Vector3.Dot(car.transform.up, Vector3.up) > 0.8f && car.GroundedWheelCount >= 3;

        // The key a driver would press to roll it back: away from the side it lies on (D rolls it to the right).
        static float RightingSteer(CarController car) => car.transform.right.y < 0f ? -1f : 1f;

        [UnityTest]
        public IEnumerator OnItsSide_SteerRocksItBackOntoItsWheels()
        {
            var cars = new List<(CarController car, float steer)>();
            // Each side, and the roof; each held one way (the side it lies on decides which).
            var poses = new[] { Quaternion.Euler(0f, 0f, 90f), Quaternion.Euler(0f, 0f, -90f), Quaternion.Euler(0f, 30f, 180f) };
            for (int i = 0; i < poses.Length; i++) cars.Add((Spawn(Origin + new Vector3(i * 15f, 1.2f, 0f), poses[i]), 0f));
            var idle = Spawn(Origin + new Vector3(60f, 1.2f, 0f), Quaternion.Euler(0f, 0f, 90f));
            yield return Wait(1.5f);
            foreach (var (car, _) in cars)
            {
                Assert.IsFalse(Upright(car), car.name + " lies over to start with");
                Assert.IsTrue(car.CanRecover, "lying on the ground and slow: recovery available");
            }
            float[] rightedAt = { -1f, -1f, -1f };
            for (float t = 0f; t < 4f; t += Time.fixedDeltaTime)
            {
                for (int i = 0; i < cars.Count; i++)
                {
                    var car = cars[i].car;
                    if (rightedAt[i] < 0f && Upright(car)) rightedAt[i] = t;
                    car.SetInput(0f, rightedAt[i] < 0f ? RightingSteer(car) : 0f, false, false);
                }
                yield return new WaitForFixedUpdate();
            }
            for (int i = 0; i < cars.Count; i++)
            {
                Debug.Log($"[Recovery] pose {i}: righted after {rightedAt[i]:0.00} s");
                Assert.Greater(rightedAt[i], 0f, $"pose {i} righted by steering within 4 s");
                Assert.IsTrue(Upright(cars[i].car), $"pose {i} stays on its wheels");
            }
            Assert.IsFalse(Upright(idle), "no steering: it stays over (the auto-flip is the fallback)");
        }

        [UnityTest]
        public IEnumerator Upright_SteeringNeverRollsTheCar()
        {
            var still = Spawn(Origin + new Vector3(0f, .6f, 40f), Quaternion.identity);
            var moving = Spawn(Origin + new Vector3(20f, .6f, 40f), Quaternion.identity);
            yield return Wait(1f);
            float lowestUp = 1f;
            for (float t = 0f; t < 3f; t += Time.fixedDeltaTime)
            {
                float steer = Mathf.Sign(Mathf.Sin(t * 4f));
                still.SetInput(0f, steer, false, false);
                moving.SetInput(1f, steer, false, false);
                Assert.IsFalse(still.CanRecover || moving.CanRecover, "no recovery push on the wheels");
                lowestUp = Mathf.Min(lowestUp, Vector3.Dot(still.transform.up, Vector3.up), Vector3.Dot(moving.transform.up, Vector3.up));
                yield return new WaitForFixedUpdate();
            }
            Assert.Greater(lowestUp, 0.85f, "slaloming on the wheels never tips the car");
        }

        [UnityTest]
        public IEnumerator Landing_CleanGetsRingAndReward_BadGetsNothing()
        {
            var clean = Spawn(Origin + new Vector3(0f, 4.5f, -80f), Quaternion.identity);
            var side = Spawn(Origin + new Vector3(30f, 4.5f, -80f), Quaternion.Euler(0f, 0f, 80f));
            var nose = Spawn(Origin + new Vector3(60f, 5.5f, -80f), Quaternion.Euler(60f, 0f, 0f));
            // Coasting on the ground from the same speed, from the moment the clean one touches down: what it would
            // lose anyway, without any landing.
            var coast = Spawn(Origin + new Vector3(-30f, .6f, -80f), Quaternion.identity);
            yield return new WaitForFixedUpdate();
            var all = new[] { clean, side, nose };
            int rings = 0;
            clean.CleanLanded += (_, strength) =>
            {
                rings++;
                Debug.Log($"[Landing] clean landing, strength {strength:0.00}");
            };
            foreach (var car in all)
            {
                car.AddBoost(-1f);
                car.Body.linearVelocity = car == clean ? Vector3.forward * 14f : Vector3.forward * 8f;
                car.Body.angularVelocity = Vector3.zero;
            }
            static float Flat(CarController car) => new Vector2(car.Body.linearVelocity.x, car.Body.linearVelocity.z).magnitude;
            // Its speed the moment before touching down, and 0.4 s after the landing is judged (the tyres settled).
            float before = 0f, after = -1f, coastAfter = -1f, judgedAt = 0f;
            bool touched = false;
            var trace = new System.Text.StringBuilder();
            for (float t = 0f; t < 2.5f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                float flat = Flat(clean);
                if (!touched && clean.GroundedWheelCount == 0) before = flat;
                else if (!touched)
                {
                    touched = true;
                    coast.Body.linearVelocity = Vector3.forward * before;
                }
                if (touched && trace.Length < 400) trace.Append($" {flat:0.00}/{Flat(coast):0.00}");
                if (clean.CleanLandings > 0 && (judgedAt += Time.fixedDeltaTime) >= 0.4f && after < 0f)
                {
                    after = flat;
                    coastAfter = Flat(coast);
                }
            }
            Debug.Log($"[Landing] speed after touchdown (landed/coasting):{trace}");
            var fx = clean.GetComponent<CarFx>();
            Debug.Log($"[Landing] clean {clean.CleanLandings}/{clean.BadLandings}, side {side.CleanLandings}/{side.BadLandings}, " +
                      $"nose {nose.CleanLandings}/{nose.BadLandings}; boost {clean.BoostNormalized:0.000} vs {side.BoostNormalized:0.000}; " +
                      $"speed {before:0.00} -> {after:0.00} (coasting {coastAfter:0.00}); rings {(fx ? fx.CleanLandingRings : -1)} (library {(FxLibrary.Instance != null)})");
            Assert.AreEqual(1, clean.CleanLandings, "a flat drop is one clean landing");
            Assert.AreEqual(0, clean.BadLandings);
            Assert.AreEqual(1, rings, "the ring's event fires once");
            if (FxLibrary.Instance) Assert.AreEqual(1, fx.CleanLandingRings, "the dust ring went up");
            // All three emptied at once and refill alike; the clean one has the landing's share on top.
            Assert.AreEqual(CarController.CleanLandingBoost, clean.BoostNormalized - side.BoostNormalized, 0.02f, "a small boost top-up");
            Assert.AreEqual(side.BoostNormalized, nose.BoostNormalized, 0.01f, "neither bad landing got one");
            Assert.GreaterOrEqual(after, coastAfter - 0.2f, "the landing cost no more speed than rolling on would have");
            foreach (var bad in new[] { side, nose })
            {
                Assert.AreEqual(0, bad.CleanLandings, bad == side ? "on its side: no clean landing" : "nose first: no clean landing");
                Assert.AreEqual(0, bad.GetComponent<CarFx>().CleanLandingRings, "no ring");
            }
        }

        enum BlastKind { CombatMine, CombatRocket, MineRaceMine }

        [UnityTest]
        public IEnumerator Blasts_MostlyLeaveTheCarDrivableOrRecoverable()
        {
            const int PerKind = 30;
            var random = new System.Random(1234);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var trials = new List<(CarController car, BlastKind kind)>();
            int n = 0;
            foreach (BlastKind kind in System.Enum.GetValues(typeof(BlastKind)))
                for (int i = 0; i < PerKind; i++, n++)
                {
                    var at = Origin + new Vector3(-250f + (n % 10) * 50f, .6f, -250f + (n / 10) * 50f);
                    trials.Add((Spawn(at, Quaternion.Euler(0f, R(0f, 360f), 0f)), kind));
                }
            yield return Wait(1f);
            foreach (var (car, kind) in trials)
            {
                car.Body.linearVelocity = car.transform.forward * R(6f, 16f);
                Vector3 com = car.Body.worldCenterOfMass;
                Vector3 from, travel = Vector3.zero;
                float push, lift, keep;
                if (kind == BlastKind.CombatRocket)
                {
                    // Flying in level-ish from any side, meeting the hull where it faces the rocket.
                    float a = R(0f, Mathf.PI * 2f);
                    var dir = new Vector3(Mathf.Cos(a), R(-0.1f, 0.4f), Mathf.Sin(a)).normalized;
                    Vector3 hit = car.ClosestBodyPoint(com + dir * 5f);
                    travel = -new Vector3(dir.x, 0f, dir.z);
                    from = hit - travel.normalized * 2.5f;
                    (push, lift, keep) = (6f, 7f, 0.5f);
                }
                else
                {
                    // A mine under or beside the body, on the ground.
                    from = car.transform.TransformPoint(new Vector3(R(-1.6f, 1.6f), 0f, R(-2.8f, 2.8f)));
                    from.y = Origin.y + 0.1f;
                    (push, lift, keep) = kind == BlastKind.CombatMine ? (3f, 9f, 0.45f) : (6f, 9f, 0.15f);
                }
                Strike(car, from, push, lift, keep, travel);
                if (kind == BlastKind.MineRaceMine) car.SettleAfterMine();
            }

            // Let them come down and settle, nobody touching the keys.
            yield return Wait(4.5f);
            var stats = new Dictionary<BlastKind, (int upright, int recovered, int stuck)>();
            var over = new List<(CarController car, BlastKind kind)>();
            foreach (var (car, kind) in trials)
            {
                stats.TryGetValue(kind, out var s);
                if (Upright(car)) s.upright++;
                else over.Add((car, kind));
                stats[kind] = s;
            }
            // The ones left over: their driver rocks them back (the key away from the side they lie on).
            for (float t = 0f; t < 5f; t += Time.fixedDeltaTime)
            {
                foreach (var (car, _) in over) car.SetInput(0f, Upright(car) ? 0f : RightingSteer(car), false, false);
                yield return new WaitForFixedUpdate();
            }
            foreach (var (car, kind) in over)
            {
                var s = stats[kind];
                if (Upright(car)) s.recovered++;
                else s.stuck++;
                stats[kind] = s;
            }
            int upright = 0, recovered = 0;
            foreach (var pair in stats)
            {
                upright += pair.Value.upright;
                recovered += pair.Value.recovered;
                Debug.Log($"[Blasts] {pair.Key}: upright {pair.Value.upright}/{PerKind}, recovered by steering {pair.Value.recovered}, stuck {pair.Value.stuck}");
            }
            int total = trials.Count;
            Debug.Log($"[Blasts] all: upright {upright}/{total} ({100f * upright / total:0}%), upright or recovered {upright + recovered}/{total} " +
                      $"({100f * (upright + recovered) / total:0}%)");
            Assert.GreaterOrEqual(upright + recovered, total * 0.9f, "nearly every blasted car drives on, at once or after rocking it back");
        }

        // As Modes.Blasts.Strike does it, without a network player.
        static void Strike(CarController car, Vector3 from, float push, float lift, float keep, Vector3 travel)
        {
            Vector3 point = car.ClosestBodyPoint(from);
            Vector3 middle = car.Body.worldCenterOfMass;
            Vector3 away = middle - from;
            away.y = 0f;
            away = away.sqrMagnitude > 0.04f ? away.normalized : Vector3.zero;
            if (travel.sqrMagnitude > 0.01f) away += travel.normalized * 1.5f;
            if (away.sqrMagnitude < 0.01f) away = -Vector3.ProjectOnPlane(car.transform.forward, Vector3.up);
            car.ApplyBlast(car.transform.InverseTransformPoint(point), away.normalized * push + Vector3.up * lift, keep);
        }
    }
}
#endif
