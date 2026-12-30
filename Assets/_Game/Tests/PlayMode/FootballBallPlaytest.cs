#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    /// <summary>How the football feels, in numbers: the host's car driven into the resting ball at set speeds (it brakes after the hit), the ball's exit speed, height and
    /// free run logged ("[FootballBall]"), then a drop for its bounce. FOOTBALL_BALL="mass,drag,angular drag,bounce[;...]" measures other balls after the map's own, to compare. Explicit only.</summary>
    [Explicit, Category("Playtest")]
    public class FootballBallPlaytest
    {
        const float RunUp = 18f, Watch = 3f;
        int fireShots;
        float ballStartX, rebound;
        // per hit: the car's speed at the ball, the ball's just after, whether it caught fire
        readonly List<(float car, float ball, bool boost, bool fire)> hits = new();

        [UnityTest, Timeout(600000)]
        public IEnumerator CarIntoBall()
        {
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Listen;
            try
            {
                yield return SceneManager.LoadSceneAsync("Playground");
                yield return null;
                SessionManager.Instance.HostLocal();
                yield return Wait(() => NetworkPlayer.Local && GameManager.Instance && GameManager.Instance.IsSpawned, 10f);
                var gm = GameManager.Instance;
                var player = NetworkPlayer.Local;
                int index = gm.Modes.ToList().FindIndex(m => m is FootballMode);
                Assert.GreaterOrEqual(index, 0, "No football mode");
                var football = (FootballMode)gm.Modes[index];
                string map = Environment.GetEnvironmentVariable("FOOTBALL_ONLY") is { Length: > 0 } only ? only : "Map_Pitch_Stadium";
                Private("onlyMap").SetValue(football, map);
                Private("goalsToWin").SetValue(football, 99);
                // driven from here, as a bot's keys are
                var isBot = typeof(NetworkPlayer).GetField("isBot", BindingFlags.Instance | BindingFlags.NonPublic);
                if (isBot?.GetValue(player) is NetworkVariable<bool> bot) bot.Value = true;
                player.GetComponent<CarInput>().enabled = false;

                gm.SelectMode(index);
                player.ToggleReady();
                yield return Wait(() => player.IsReady, 3f);
                gm.RequestStartMatch();
                yield return Wait(() => gm.State == GameState.Playing, 60f);
                Assert.AreEqual(GameState.Playing, gm.State);
                yield return new WaitForSeconds(0.5f);

                var field = football.Field;
                var ball = (Rigidbody)Private("ball").GetValue(football);
                ballStartX = -(football.GoalLine - 13f);
                yield return Measure(gm, football, player, field, ball, map + "'s ball");
                // a weighty ball: never much faster than the car that hit it, a boosted smash still a fire shot, no balloon bounce
                foreach (var hit in hits.Where(h => h.car > 8f))
                    Assert.That(hit.ball / hit.car, Is.InRange(1f, 1.45f), $"the ball's speed off a {hit.car:0} m/s car, as a share of the car's");
                Assert.IsTrue(hits.Where(h => h.boost && h.car > 25f).All(h => h.fire), "a boosted hit at full speed is a fire shot");
                Assert.IsFalse(hits.Any(h => !h.boost && h.fire), "no fire without boost");
                Assert.Less(rebound, 2.4f, "the bounce off the floor from 8 m");

                var collider = ball.GetComponent<Collider>();
                var own = collider.sharedMaterial;
                foreach (string set in (Environment.GetEnvironmentVariable("FOOTBALL_BALL") ?? string.Empty).Split(';').Where(t => t.Trim().Length > 0))
                {
                    float[] v = set.Split(',').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    ball.mass = v[0];
                    ball.linearDamping = v[1];
                    ball.angularDamping = v[2];
                    collider.sharedMaterial = new PhysicsMaterial("Tried")
                    {
                        bounciness = v[3], bounceCombine = own.bounceCombine, dynamicFriction = own.dynamicFriction, staticFriction = own.staticFriction,
                    };
                    yield return Measure(gm, football, player, field, ball, "tried ball");
                }
            }
            finally
            {
                Application.logMessageReceived -= Listen;
            }
        }

        IEnumerator Measure(GameManager gm, FootballMode football, NetworkPlayer player, Transform field, Rigidbody ball, string what)
        {
            var material = ball.GetComponent<Collider>().sharedMaterial;
            Debug.Log($"[FootballBall] {what}: mass {ball.mass:0.#} kg, drag {ball.linearDamping:0.##}, angular drag {ball.angularDamping:0.##}, " +
                      $"bounce {material.bounciness:0.##} ({material.bounceCombine}), friction {material.dynamicFriction:0.##}; car {player.Car.Body.mass:0} kg, " +
                      $"top speed {player.Car.TopSpeed:0.#} m/s; twist {gm.Mutator}; goal line {football.GoalLine:0.#} m");
            hits.Clear();
            foreach (var (speed, boost) in new[] { (4f, false), (10f, false), (20f, false), (20f, true), (30f, true) })
                yield return Hit(gm, football, player, field, ball, speed, boost);

            // the bounce: let go 8 m up, how high it comes back
            yield return Rest(field, ball, 0f, null);
            float floor = field.InverseTransformPoint(ball.position).y;
            Place(ball, field.TransformPoint(new Vector3(0f, floor + 8f, 12f)));
            rebound = 0f;
            bool landed = false;
            for (float t = 0f; t < 4f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                float y = field.InverseTransformPoint(ball.position).y - floor;
                if (!landed) landed = y < 0.3f && ball.linearVelocity.y > 0f;
                else if (ball.linearVelocity.y <= 0f && rebound == 0f) rebound = y;
            }
            Debug.Log($"[FootballBall] drop from 8.0 m: first bounce back up to {rebound:0.00} m");
        }

        IEnumerator Hit(GameManager gm, FootballMode football, NetworkPlayer player, Transform field, Rigidbody ball, float speed, bool boost)
        {
            var rest = new float[1];
            yield return Rest(field, ball, ballStartX, rest);
            var car = player.Car;
            Vector3 dir = field.TransformDirection(Vector3.right);
            player.Teleport(field.TransformPoint(new Vector3(ballStartX - RunUp, 0.6f, 0f)), Quaternion.LookRotation(dir, Vector3.up), true);
            player.SetInputEnabled(true);
            for (float t = 0f; t < 1.2f; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();

            int firesBefore = fireShots;
            float reach = ball.transform.lossyScale.x * 0.5f + 2.7f + speed * Time.fixedDeltaTime * 2f;
            float carBefore = 0f, carAfter = -1f, exit = 0f, exitUp = 0f, top = 0f, hitAt = -1f, run = 0f;
            bool nearGoal = false;
            // into the ball on the throttle, then the brakes: the ball's run is its own
            CarInputState drive = new(1f, 0f, false, boost), brake = new(-1f, 0f, true, false);
            for (float t = 0f; t < 8f; t += Time.fixedDeltaTime)
            {
                player.SetBotInput(hitAt >= 0f && t - hitAt > 0.15f ? brake : drive);
                Vector3 local = field.InverseTransformPoint(ball.position);
                if (hitAt < 0f)
                {
                    float gap = Vector3.Dot(ball.position - car.Body.position, dir);
                    if (gap > reach)
                    {
                        Vector3 v = car.Body.linearVelocity;
                        car.Body.linearVelocity = dir * speed + Vector3.up * v.y;
                        car.Body.angularVelocity = Vector3.zero;
                    }
                    if (ball.linearVelocity.magnitude > 0.5f) hitAt = t;
                    else carBefore = Vector3.Dot(car.Body.linearVelocity, dir);
                }
                else
                {
                    float since = t - hitAt;
                    if (since <= 0.3f && ball.linearVelocity.magnitude > exit)
                    {
                        exit = ball.linearVelocity.magnitude;
                        exitUp = ball.linearVelocity.y;
                    }
                    if (carAfter < 0f && since >= 0.15f) carAfter = Vector3.Dot(car.Body.linearVelocity, dir);
                    if (Mathf.Abs(local.x) > football.GoalLine - 3f || Mathf.Abs(local.z) > 20f) nearGoal = true;
                    if (!nearGoal)
                    {
                        top = Mathf.Max(top, local.y - rest[0]);
                        run = local.x - ballStartX;
                    }
                    if (since > Watch || gm.State != GameState.Playing) break;
                }
                yield return new WaitForFixedUpdate();
            }
            player.SetBotInput(default);
            hits.Add((carBefore, exit, boost, fireShots > firesBefore));
            Debug.Log($"[FootballBall] car at {speed:0} m/s{(boost ? " boosting" : "")}: car {carBefore:0.0} -> {carAfter:0.0} m/s, ball leaves at {exit:0.0} m/s " +
                      $"({exit / Mathf.Max(0.1f, carBefore):0.00}x, {exitUp:0.0} up), top {top:0.0} m, run {run:0.0} m in {Watch:0} s{(nearGoal ? " (to the end wall)" : "")}, " +
                      $"fire shot {(fireShots > firesBefore ? "yes" : "no")}");
            // a goal's kick-off pause
            yield return new WaitForSeconds(3.2f);
        }

        // the ball at rest on the floor at x along the pitch
        IEnumerator Rest(Transform field, Rigidbody ball, float x, float[] restHeight)
        {
            Place(ball, field.TransformPoint(new Vector3(x, 1.7f, 0f)));
            float still = 0f;
            for (float t = 0f; t < 4f && still < 0.4f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                if (ball.linearVelocity.magnitude > 0.05f)
                {
                    still = 0f;
                    // a floor is never quite level: hold it on its spot
                    Vector3 v = ball.linearVelocity;
                    ball.linearVelocity = new Vector3(0f, v.y, 0f);
                    ball.angularVelocity = Vector3.zero;
                }
                else still += Time.fixedDeltaTime;
            }
            if (restHeight != null) restHeight[0] = field.InverseTransformPoint(ball.position).y;
        }

        static void Place(Rigidbody ball, Vector3 position)
        {
            ball.linearVelocity = Vector3.zero;
            ball.angularVelocity = Vector3.zero;
            ball.position = position;
            ball.transform.position = position;
        }

        static FieldInfo Private(string name) => typeof(FootballMode).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);

        void Listen(string message, string stack, LogType type)
        {
            if (message.Contains("Football: fire shot")) fireShots++;
        }

        static IEnumerator Wait(Func<bool> condition, float realSeconds)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                yield return Wait(() => !NetworkManager.Singleton.IsListening, 5f);
            }
            SessionManager.LastError = null;
        }
    }
}
#endif
