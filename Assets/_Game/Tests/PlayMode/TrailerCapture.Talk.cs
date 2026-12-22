#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Dev;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.Players;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    // TRAILER_SEGMENTS=talk: two parked cars talk with their lamps, then the small hatchback bobs round the track (the F7 show) and
    // spins on the spot. Captions are put on afterwards. TRAILER_TRACK, TRAILER_HOUR choose where and when;
    // TRAILER_SCENES (lamps, drive, spin) films only some of it
    public partial class TrailerCapture
    {
        const int TalkerA = 11, TalkerB = 12, Hatchback = 23; // W124, Niva, Misket

        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        static void SetField(object on, string name, object value)
        {
            var type = on.GetType();
            FieldInfo field = null;
            while (type != null && field == null)
            {
                field = type.GetField(name, Fields | BindingFlags.DeclaredOnly);
                type = type.BaseType;
            }
            if (field == null) Debug.LogWarning($"[Trailer] no field {name}");
            else field.SetValue(on, value);
        }

        static bool Scene_(string name) =>
            Environment.GetEnvironmentVariable("TRAILER_SCENES") is not { Length: > 0 } some || some.Split(',').Contains(name);

        IEnumerator Talk()
        {
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 40f);
            int index = gm.Modes.ToList().FindIndex(m => m is RaceMode);
            var race = (RaceMode)gm.Modes[index];
            SetField(race, "onlyTrack", Environment.GetEnvironmentVariable("TRAILER_TRACK") is { Length: > 0 } t ? t : "Map_Race_Valley");
            var rules = gm.Rules;
            rules.RaceLaps = MatchRules.MaxLaps;
            gm.SetRules(rules);

            var players = NetworkPlayer.All.OrderBy(p => p.Slot).ToList();
            NetworkPlayer a = players[0], b = players[1], star = players[2];
            SetCarModel(a, TalkerA);
            SetCarModel(b, TalkerB);
            SetCarModel(star, Hatchback);
            Dress(a, 11);
            Dress(b, 1);
            Dress(star, 2);
            ShowTheMapsLook();
            gm.SelectMode(index);
            yield return null;
            gm.RequestStartMatch();
            yield return Wait(() => gm.State == GameState.Playing, 120f);
            Debug.Log($"[Trailer] talk on {race.MapKey}, track {(race.Track != null ? race.Track.name : "none")}");
            if (Enum.TryParse(Environment.GetEnvironmentVariable("TRAILER_HOUR"), out MapHour hour)) MapHours.Shown = hour;
            else MapHours.Shown = MapHour.Sunset;

            var path = race.Track.path;
            int n = path.Length;
            float step = race.Track.PathStep;
            int Ahead(int from, float metres) => ((from + Mathf.RoundToInt(metres / step)) % n + n) % n;
            Vector3 Way(int i) => Vector3.ProjectOnPlane(path[Ahead(i, 6f)] - path[Ahead(i, -6f)], Vector3.up).normalized;
            float Turn(int i) => Vector3.Angle(Way(Ahead(i, -18f)), Way(Ahead(i, 18f)));

            var actors = new List<TalkActor>();
            foreach (var p in players)
            {
                p.GetComponent<BotDriver>().enabled = false;
                var actor = p.gameObject.AddComponent<TalkActor>();
                actor.player = p;
                actors.Add(actor);
            }
            Pose starSpawn = new(star.transform.position, star.transform.rotation);

            // the two of them, just past the start arch, the lens looking back at it
            int spot = Ahead(race.Track.gatePathIndex[0], 13f);
            Vector3 f = Way(spot), side = Vector3.Cross(Vector3.up, f);
            Vector3 middle = Floor(path[spot] + side * 3.2f);
            star.Teleport(Floor(path[Ahead(spot, 70f)]) + Vector3.up * 0.3f, Quaternion.LookRotation(f), true);
            a.Teleport(Floor(middle + side * 1.4f) + Vector3.up * 0.25f, Quaternion.LookRotation(Quaternion.Euler(0f, -10f, 0f) * f), true);
            b.Teleport(Floor(middle - side * 1.4f) + Vector3.up * 0.25f, Quaternion.LookRotation(Quaternion.Euler(0f, 10f, 0f) * f), true);
            yield return PlayFor(3f);

            const float Starts = 0.8f;
            float replies = actors[0].Say("2 2 3 4 4 2", Starts, CarTurnSignal.Left) + 0.6f;
            float quiet = actors[1].Say("2, 1 2, 4 2 2", replies, CarTurnSignal.Right);
            Debug.Log($"[Trailer] captions: A {Starts:0.00}-{replies - 0.6f:0.00}, B {replies:0.00}-{quiet:0.00}");
            if (Scene_("lamps")) yield return Film(new Shot
            {
                style = Style.Placed, seconds = quiet + 1.1f, hero = a,
                place = time =>
                {
                    actors[0].Clock = actors[1].Clock = time;
                    return (middle + f * 10.5f + Vector3.up * 1.15f, middle + Vector3.up * 0.45f, 54f);
                },
            });

            // the hatchback has the road to itself
            a.Teleport(starSpawn.position - f * 45f + side * 2f, starSpawn.rotation, true);
            b.Teleport(starSpawn.position - f * 45f - side * 2f, starSpawn.rotation, true);
            star.Teleport(starSpawn.position, starSpawn.rotation, true);
            var bounce = new GameObject("CarBounceShow").AddComponent<CarBounceShow>();
            SetField(bounce, "on", true);
            actors[2].enabled = false;
            var bot = star.GetComponent<BotDriver>();
            SetField(bot, "skill", 1f);
            SetField(bot, "aggression", 1f);
            bot.enabled = true;

            int Here()
            {
                int best = 0;
                for (int i = 1; i < n; i++)
                    if ((path[i] - star.transform.position).sqrMagnitude < (path[best] - star.transform.position).sqrMagnitude) best = i;
                return best;
            }

            bool drive = Scene_("drive");
            if (drive) yield return Wait(() => star.Car.ForwardSpeed > 20f, 60f);
            if (drive) yield return Film(new Shot
            {
                style = Style.Placed, seconds = 2.8f, hero = star,
                place = _ =>
                {
                    Vector3 at = star.transform.position, on = Vector3.ProjectOnPlane(star.Car.Velocity, Vector3.up).normalized;
                    return (at + Vector3.Cross(Vector3.up, on) * 6.6f + on * 1.6f + Vector3.up * 1f, at + Vector3.up * 0.6f, 62f);
                },
            });
            for (int corner = 0; drive && corner < 2; corner++)
            {
                int from = Here(), apex = -1;
                for (float m = 90f; m < 1500f && apex < 0; m += 4f)
                {
                    int i = Ahead(from, m);
                    if (Turn(i) > 38f && Turn(i) >= Turn(Ahead(i, 8f)) && Planted(path, i, Ahead, Way, out _)) apex = i;
                }
                if (apex < 0) { Debug.LogWarning("[Trailer] no corner"); break; }
                Planted(path, apex, Ahead, Way, out Vector3 tripod);
                int cue = Ahead(apex, -32f);
                Debug.Log($"[Trailer] corner {corner}: turns {Turn(apex):0} at {path[apex]}, lens {tripod}");
                yield return Wait(() => (star.transform.position - path[cue]).sqrMagnitude < 100f, 240f);
                Vector3 look = star.transform.position;
                yield return Film(new Shot
                {
                    style = Style.Placed, seconds = 3.6f, hero = star,
                    place = time =>
                    {
                        Vector3 at = star.transform.position + Vector3.up * 0.6f;
                        look = time <= 0f ? at : Vector3.Lerp(look, at, 1f - Mathf.Exp(-Time.deltaTime * 14f));
                        float far = Mathf.Max(1f, Vector3.Distance(tripod, at));
                        return (tripod, look, Mathf.Clamp(2f * Mathf.Atan(4.2f / far * 16f / 9f) * Mathf.Rad2Deg, 24f, 68f));
                    },
                });
                if (corner == 0) yield return Film(new Shot { style = Style.Chase, seconds = 4f, hero = star });
            }

            // last: round and round where it stands, on the flattest open bit of road
            bot.enabled = false;
            actors[2].enabled = true;
            int open = 0;
            float flattest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                float rough = Turn(i) * 0.05f;
                Vector3 c = Floor(path[i]);
                for (int k = 0; k < 12; k++)
                {
                    Vector3 way = Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward;
                    if (Physics.Raycast(c + Vector3.up * 0.8f, way, 7f, ~0, QueryTriggerInteraction.Ignore)) rough += 4f;
                    rough += Mathf.Abs(Floor(c + way * 5.5f).y - c.y) * 3f;
                }
                if (rough < flattest) { flattest = rough; open = i; }
            }
            Vector3 hub = Floor(path[open]), along = Way(open);
            Debug.Log($"[Trailer] donut at {hub}, roughness {flattest:0.00}");
            star.Teleport(hub + Vector3.up * 0.25f + Vector3.forward * TalkActor.Radius, Quaternion.LookRotation(Vector3.right), true);
            if (!Scene_("spin")) { yield return EndMatch(); yield break; }
            yield return PlayFor(1f);
            actors[2].hub = hub;
            actors[2].spinning = true;
            yield return PlayFor(1.6f);
            Vector3 stand = hub - along * 12.5f + Vector3.Cross(Vector3.up, along) * 2f;
            stand = Floor(stand) + Vector3.up * 2.9f;
            yield return Film(new Shot { style = Style.Placed, seconds = 6f, hero = star, place = _ => (stand, hub + Vector3.up * 0.6f, 60f) });

            actors[2].spinning = false;
            Object.Destroy(bounce.gameObject);
            foreach (var actor in actors) Object.Destroy(actor);
            yield return EndMatch();
        }

        // plain cars: a paint of the garage's, nothing from the local player's profile
        static void Dress(NetworkPlayer player, sbyte paint)
        {
            void Set<T>(string name, T value)
            {
                if (typeof(NetworkPlayer).GetField(name, Fields)?.GetValue(player) is Unity.Netcode.NetworkVariable<T> v) v.Value = value;
                else Debug.LogWarning($"[Trailer] no {name}");
            }
            Set("colorIndex", paint);
            Set("paintFinish", (byte)0);
            Set("rimColor", (sbyte)-1);
            Set("hat", (sbyte)-1);
            Set("pearlColor", (sbyte)-1);
            Set("kit", 0);
            // its string type is not among this assembly's references
            object fitted = typeof(NetworkPlayer).GetField("parts", Fields)?.GetValue(player);
            var value_ = fitted?.GetType().GetProperty("Value");
            value_?.SetValue(fitted, Activator.CreateInstance(value_.PropertyType));
        }

        static Vector3 Floor(Vector3 p)
        {
            float best = float.MaxValue;
            Vector3 at = p;
            foreach (var hit in Physics.RaycastAll(p + Vector3.up * 4f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.attachedRigidbody && hit.distance < best) { best = hit.distance; at = hit.point; }
            return at;
        }

        // a spot beside the bend that sees the car all the way through it
        static bool Planted(Vector3[] path, int apex, Func<int, float, int> ahead, Func<int, Vector3> way, out Vector3 tripod)
        {
            tripod = default;
            Vector3 side = Vector3.Cross(Vector3.up, way(apex));
            int most = 0;
            foreach (float lateral in new[] { 10f, -10f, 13f, -13f, 17f, -17f })
            {
                Vector3 p = path[apex] + side * lateral;
                Vector3 ground = Floor(p);
                if (Mathf.Abs(ground.y - path[apex].y) > 3.5f) continue;
                p = ground + Vector3.up * 1.9f;
                if (Physics.CheckSphere(p, 0.8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                int seen = 0;
                for (float m = -32f; m <= 32f; m += 4f)
                {
                    Vector3 to = path[ahead(apex, m)] + Vector3.up * 0.9f;
                    if (Vector3.Distance(to, p) > 6f
                        && !Physics.Linecast(p, to, out var hit, ~0, QueryTriggerInteraction.Ignore) | (hit.collider && hit.collider.attachedRigidbody)) seen++;
                }
                if (seen <= most) continue;
                most = seen;
                tripod = p;
            }
            return most >= 12;
        }
    }

    /// <summary>A car on cue: held still and talking with its lamps, or turning tight circles round a point.</summary>
    [DefaultExecutionOrder(-200)] // LateUpdate before CarLights'
    public class TalkActor : MonoBehaviour
    {
        public const float Radius = 2.1f;
        const float Syllable = 0.2f, Lit = 0.12f, WordGap = 0.09f, Pause = 0.35f;

        public NetworkPlayer player;
        public float Clock = -1f;
        public bool spinning;
        public Vector3 hub;

        readonly List<(float from, float to)> lit = new();
        CarTurnSignal toward;
        float from, until, spin;

        /// <summary>Syllables of each word, a comma for a breath; returns when the line ends.</summary>
        public float Say(string words, float at, CarTurnSignal side)
        {
            toward = side;
            from = at;
            foreach (string word in words.Split(' '))
            {
                int syllables = word[0] - '0';
                for (int i = 0; i < syllables; i++, at += Syllable) lit.Add((at, at + Lit));
                at += word.EndsWith(",") ? Pause : WordGap;
            }
            return until = at;
        }

        void Update()
        {
            if (spinning)
            {
                player.SetBotInput(new CarInputState(1f, 1f, false, false));
                return;
            }
            bool on = lit.Any(l => Clock >= l.from && Clock < l.to);
            bool talking = Clock >= from && Clock < until && until > 0f;
            player.SetBotInput(new CarInputState(0f, 0f, true, false, false, on, talking ? toward : CarTurnSignal.Off));
        }

        // a bot's lamps come on by themselves at dusk; these speak
        void LateUpdate()
        {
            if (!spinning && TryGetComponent(out CarLights lights)) lights.AutoHeadlights = false;
        }

        void FixedUpdate()
        {
            if (!spinning) { spin = 0f; return; }
            var body = player.Car.Body;
            spin = Mathf.MoveTowards(spin, 3.6f, Time.fixedDeltaTime * 3f);
            Vector3 out_ = Vector3.ProjectOnPlane(body.position - hub, Vector3.up);
            Vector3 dir = out_.sqrMagnitude > 0.01f ? out_.normalized : Vector3.forward;
            Vector3 round = Vector3.Cross(Vector3.up, dir);
            Vector3 v = round * (spin * Radius) + dir * ((Radius - out_.magnitude) * 4f);
            body.linearVelocity = new Vector3(v.x, body.linearVelocity.y, v.z);
            // nose tucked in, tail hung out
            float want = Mathf.Atan2(round.x, round.z) * Mathf.Rad2Deg + 38f;
            float off = Mathf.DeltaAngle(body.rotation.eulerAngles.y, want) * Mathf.Deg2Rad;
            var w = body.angularVelocity;
            w.y = spin + off * 5f;
            body.angularVelocity = w;
        }
    }
}
#endif
