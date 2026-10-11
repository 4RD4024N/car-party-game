using System;
using System.Collections;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Dev
{
    /// <summary>
    /// Two-process multiplayer smoke test over the local transport, for builds launched with
    /// <c>-smoketest host</c> or <c>-smoketest client</c> (add <c>-nosteam</c>). Both sides drive, ready up and
    /// start a match; checks are logged as "[Smoke] PASS/FAIL ..." and the process quits with exit code 0/1.
    /// With <c>-smokemode football</c> the match is football and the client kicks the ball instead of the sumo crash.
    /// Does nothing without the flag.
    /// </summary>
    [DefaultExecutionOrder(100)] // after NetworkPlayer, so the scripted input wins
    public class SmokeTest : MonoBehaviour
    {
        string role;
        bool football;
        float throttle;
        Transform aimAt;
        int failures;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-smoketest");
            if (index < 0 || index + 1 >= args.Length) return;
            var go = new GameObject("SmokeTest");
            DontDestroyOnLoad(go);
            var test = go.AddComponent<SmokeTest>();
            test.role = args[index + 1];
            test.football = Array.IndexOf(args, "football") >= 0;
        }

        IEnumerator Start()
        {
            Log($"Starting as {role}");
            yield return Wait(() => SessionManager.Instance, 10f, "session manager");

            if (role == "host") SessionManager.Instance.HostLocal();
            else
            {
                yield return new WaitForSeconds(3f); // let the host open the port
                SessionManager.Instance.JoinLocal("127.0.0.1");
            }

            yield return Wait(() => NetworkPlayer.Local && GameManager.Instance && GameManager.Instance.IsSpawned, 20f, "own player");
            yield return Wait(() => NetworkPlayer.All.Count == 2, 20f, "both players");
            var me = NetworkPlayer.Local;
            var other = NetworkPlayer.All.First(p => p != me);
            Check(me.Car.Simulate, "own car is simulated locally");
            Check(!other.Car.Simulate && other.Car.Body.isKinematic, "remote car is a kinematic proxy");

            // Drive: own car must respond immediately, the other one must be seen moving.
            yield return new WaitForSeconds(1f);
            Vector3 myStart = me.transform.position, otherStart = other.transform.position;
            throttle = 1f;
            yield return new WaitForSeconds(0.25f);
            Check(me.Car.ForwardSpeed > 1f, $"own car reacts within 0.25 s (speed {me.Car.ForwardSpeed:0.0})");
            yield return new WaitForSeconds(1.75f);
            throttle = 0f;
            Check(Vector3.Distance(me.transform.position, myStart) > 5f, "own car drove");
            yield return new WaitForSeconds(0.5f);
            Check(Vector3.Distance(other.transform.position, otherStart) > 5f,
                $"remote car seen moving ({Vector3.Distance(other.transform.position, otherStart):0.0} m)");
            Check(other.Car.Velocity.magnitude < 30f, "proxy velocity estimate is sane");

            // The client picks another car and paint in the room; everyone must see it.
            if (role == "client") me.ChangeLook(3, 5);
            var lookOf = role == "client" ? me : other;
            yield return Wait(() => lookOf.CarModel == 3 && lookOf.ColorChoice == 5, 5f, "look change");
            var body = lookOf.GetComponent<CarParty.Cars.CarVisuals>();
            Check(body.Model == 3 && body.Color == NetworkPlayer.SlotColors[5], "client's new car and paint shown");

            // Ready up; the host starts and both cars must be teleported to the arena by their owners.
            me.ToggleReady();
            var gm = GameManager.Instance;
            if (role == "host" && football) gm.SelectMode(gm.Modes.ToList().FindIndex(m => m is FootballMode));
            yield return Wait(() => gm.AllPlayersReady, 10f, "everyone ready");
            if (role == "host") gm.RequestStartMatch();
            yield return Wait(() => gm.State == GameState.Countdown, 10f, "countdown");
            Check(!me.Car.InputEnabled, "input locked during countdown");
            yield return new WaitForSeconds(1f);
            Check(Vector3.Distance(me.transform.position, gm.GetArenaSpawnPose(me.Slot).position) < 2f, "own car teleported to arena");
            Check(Vector3.Distance(other.transform.position, gm.GetArenaSpawnPose(other.Slot).position) < 2f, "remote car seen in arena");
            yield return Wait(() => gm.State == GameState.Playing, 10f, "playing");
            Check(me.Car.InputEnabled, "input unlocked when playing");
            yield return new WaitForSeconds(1f);
            Check(me.IsInWorld && other.IsInWorld, "nobody eliminated by stale positions");

            if (football)
            {
                // Only the client drives at the ball: its proxy on the host must kick the host-simulated ball.
                var ball = GameObject.Find("Ball").transform;
                Vector3 ballStart = ball.position;
                aimAt = ball;
                throttle = role == "client" ? 1f : 0f;
                yield return new WaitForSeconds(3f);
                throttle = 0f;
                yield return new WaitForSeconds(0.5f);
                Check(Vector3.Distance(ball.position, ballStart) > 2f,
                    $"client's car kicked the ball ({Vector3.Distance(ball.position, ballStart):0.0} m)");
                Finish();
                yield break;
            }

            // Both cars face the arena centre: drive in and collide. Each owner must feel the hit.
            float strongestHit = 0f;
            me.Car.Bumped += (by, impact) => strongestHit = Mathf.Max(strongestHit, impact);
            throttle = 1f;
            yield return new WaitForSeconds(3f);
            throttle = 0f;
            Check(strongestHit > 0f, $"own car got bumped by the other (impact {strongestHit:0.0})");

            Finish();
        }

        void Finish()
        {
            Log(failures == 0 ? "ALL PASSED" : $"{failures} FAILED");
            StartCoroutine(QuitSoon());
        }

        IEnumerator QuitSoon()
        {
            yield return new WaitForSeconds(role == "host" ? 3f : 1f); // host leaves last
            Application.Quit(failures == 0 ? 0 : 1);
        }

        void Update()
        {
            var me = NetworkPlayer.Local;
            if (!me) return;
            float steer = 0f;
            if (aimAt)
            {
                Vector3 to = Vector3.ProjectOnPlane(aimAt.position - me.transform.position, Vector3.up);
                steer = Mathf.Clamp(Vector3.SignedAngle(me.transform.forward, to, Vector3.up) / 25f, -1f, 1f);
            }
            me.Car.SetInput(throttle, steer, false, false);
        }

        IEnumerator Wait(Func<bool> condition, float timeout, string what)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end)
                {
                    Check(false, "timed out waiting for " + what);
                    Log($"{failures} FAILED");
                    Application.Quit(1);
                    yield break;
                }
                yield return null;
            }
        }

        void Check(bool ok, string what)
        {
            if (!ok) failures++;
            Log((ok ? "PASS " : "FAIL ") + what);
        }

        void Log(string message) => Debug.Log($"[Smoke] [{role}] {message}");
    }
}
