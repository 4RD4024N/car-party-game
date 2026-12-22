#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Players;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    // TRAILER_SEGMENTS=hunt: two cars hide in a shed of the night hunt's village, the big one goes to look and only its hat is found.
    // They talk with their turn signals. TRAILER_SCENES (wide, small, big, leave, watch, alone, out, right, left, find, hat, sad, back, leap) films only some of it
    public partial class TrailerCapture
    {
        const int SmallCar = 23, BigCar = 15; // Misket, L300
        const sbyte Cowboy = 1, Propeller = 9;

        IEnumerator Hunt()
        {
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 40f);
            int index = gm.Modes.ToList().FindIndex(m => m is NightHuntMode);
            var mode = (NightHuntMode)gm.Modes[index];
            SetField(mode, "onlyArena", 0);
            SetField(mode, "roundNumber", 1); // the third car is the creature
            SetField(mode, "headStart", 100000f); // which never comes out by itself
            SetField(mode, "roundTimeLimit", 900f);
            // the game's own night is too dark for a phone
            SetField(mode, "ambient", new Color(0.11f, 0.12f, 0.145f));
            SetField(mode, "fogColor", new Color(0.20f, 0.235f, 0.27f));

            var players = NetworkPlayer.All.OrderBy(p => p.Slot).ToList();
            NetworkPlayer small = players[0], big = players[1], beast = players[2];
            SetCarModel(small, SmallCar);
            SetCarModel(big, BigCar);
            Dress(small, 2, Propeller);
            Dress(big, 1, Cowboy);
            ShowTheMapsLook();
            gm.SelectMode(index);
            yield return null;
            gm.RequestStartMatch();
            yield return Wait(() => gm.State == GameState.Playing, 120f);
            if (PartyModeNet.Instance) PartyModeNet.Instance.ResetCells(0); // no work rings
            SetField(mode, "taskCount", 0);
            Debug.Log($"[Trailer] hunt: creature is {(NightHuntMode.IsHunter(beast) ? "the third car" : "SOMEONE ELSE")}, {gm.RoundTimeRemaining:0} s");

            var actors = new List<HuntActor>();
            foreach (var p in players)
            {
                p.GetComponent<BotDriver>().enabled = false;
                var actor = p.gameObject.AddComponent<HuntActor>();
                actor.player = p;
                actors.Add(actor);
            }
            HuntActor s = actors[0], b = actors[1], c = actors[2];
            beast.SetInWorld(false);

            var root = (Transform)typeof(NightHuntMode).GetField("root", Fields).GetValue(mode);
            var center = (Vector3)typeof(NightHuntMode).GetField("center", Fields).GetValue(mode);
            var (hut, turn) = ClearShed(root, center);
            // the shed's own space: its open side is at z -4, the cars look out that way
            Vector3 At(float x, float y, float z) => hut + turn * new Vector3(x, y, z);
            void Put(HuntActor who, float x, float z, float yaw)
            {
                who.Stop();
                who.player.Teleport(Floor(At(x, 0f, z)) + Vector3.up * 0.2f, turn * Quaternion.Euler(0f, yaw, 0f), true);
            }
            List<Vector3> Road(float radius, params (float x, float z)[] points) =>
                HuntActor.Round(points.Select(p => At(p.x, 0f, p.z)).ToList(), radius);

            Light Lamp(LightType type, Vector3 at, Color color, float range, float intensity)
            {
                var light = new GameObject("FilmLight").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.position = at;
                light.type = type;
                light.color = color;
                light.range = range;
                light.intensity = intensity;
                return light;
            }
            // a bulb under the shed's roof, and a moon to tell shapes by
            var bulb = Lamp(LightType.Point, At(0f, 3.1f, -1.2f), new Color(1f, 0.72f, 0.42f), 9f, 0.9f);
            var lantern = Lamp(LightType.Spot, At(0.4f, 3.4f, -8.5f), new Color(1f, 0.8f, 0.56f), 16f, 75f);
            lantern.spotAngle = 85f;
            lantern.innerSpotAngle = 40f;
            lantern.transform.LookAt(At(0f, 0.4f, -1f));
            var moon = Lamp(LightType.Spot, At(-9f, 13f, -17f), new Color(0.7f, 0.8f, 1f), 45f, 420f);
            moon.spotAngle = 75f;
            moon.innerSpotAngle = 40f;
            moon.shadows = LightShadows.Soft;
            moon.transform.LookAt(At(0f, 0f, 0f));
            void MoonFrom(float x, float y, float z, float at)
            {
                moon.transform.position = At(x, y, z);
                moon.transform.LookAt(At(0f, 0f, at));
            }

            // no firefly right in front of the lens
            foreach (var dust in Object.FindObjectsByType<ParticleSystemRenderer>())
                if (dust.transform.root.name == "MapLook") dust.maxParticleSize = 0.006f;

            bulb.shadows = LightShadows.Soft;
            float flickerAt = float.MaxValue;
            var (lensVolume, focus) = FilmLens();
            Vector3? sharp = null; // what is in focus; else what the lens looks at

            // a held lens breathes a little; the bulb swings in the draught
            Shot Take(float seconds, Func<float, (Vector3, Vector3, float)> place, params HuntActor[] cast) => new()
            {
                style = Style.Placed, seconds = seconds, hero = small,
                place = time =>
                {
                    foreach (var actor in cast) actor.Clock = time;
                    bulb.transform.position = At(0.35f * Mathf.Sin(Time.time * 1.9f), 3.1f, -1.2f + 0.15f * Mathf.Sin(Time.time * 1.3f));
                    float dip = time >= flickerAt && time < flickerAt + 1.1f ? Mathf.PerlinNoise(time * 17f, 3f) > 0.5f ? 1f : 0.08f : 1f;
                    bulb.intensity = 1.5f * dip;
                    lantern.intensity = 62f * dip;
                    var (at, look, tall) = place(time);
                    Vector3 sway = new(Mathf.PerlinNoise(time * 0.45f, 1f) - 0.5f, Mathf.PerlinNoise(time * 0.45f, 7f) - 0.5f, 0f);
                    at += turn * sway * 0.05f;
                    focus.focusDistance.Override(Mathf.Max(0.5f, Vector3.Dot((sharp ?? look) - at, (look - at).normalized)));
                    return (at, look, tall);
                },
            };
            Vector3 Push(Vector3 from, Vector3 to, float time, float seconds) => Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, time / seconds));

            const float SmallX = 1.65f, BigX = -1.6f;
            Put(s, SmallX, 0.2f, 180f);
            Put(b, BigX, 0.2f, 180f);
            yield return PlayFor(3f);

            if (Scene_("wide"))
            {
                s.scared = true;
                yield return Film(Take(4.2f, time => (Push(At(5.6f, 0.55f, -23f), At(4.9f, 0.55f, -20.8f), time, 4.2f), At(0f, 2.3f, 0f), 40f), s, b));
            }
            if (Scene_("small"))
            {
                s.scared = true;
                float done = s.Say("LRLRH", 0.6f);
                Debug.Log($"[Trailer] captions small: 0.60-{done:0.00}");
                yield return Film(Take(done + 0.5f, time => (Push(At(2.9f, 0.8f, -8.2f), At(2.6f, 0.8f, -7.3f), time, 4f), At(SmallX - 0.05f, 0.85f, -1.2f), 40f), s, b));
            }
            if (Scene_("big"))
            {
                s.scared = true;
                float done = b.Say("RRLH-HH", 0.4f);
                Debug.Log($"[Trailer] captions big: 0.40-{done:0.00}");
                yield return Film(Take(done + 0.4f, time => (Push(At(-3.3f, 0.5f, -9.2f), At(-3.0f, 0.5f, -8.2f), time, 5f), At(BigX + 0.1f, 1.15f, -1.6f), 42f), s, b));
            }
            if (Scene_("leave"))
            {
                Put(s, SmallX, 0.2f, 180f);
                Put(b, BigX, 0.2f, 180f);
                b.lights = true;
                yield return PlayFor(1.5f);
                b.Drive(Road(4.5f, (BigX, 0.2f), (BigX, -8.2f), (-24f, -8.2f)), 0.4f, 2.9f);
                b.Say("RRR", 1.4f);
                yield return Film(Take(6f, time =>
                {
                    // the lens turns after the van a little way, then lets it go
                    Vector3 van = big.transform.position;
                    float x = Mathf.Max(-3.1f, (Quaternion.Inverse(turn) * (van - hut)).x);
                    sharp = Vector3.Lerp(van, small.transform.position, Mathf.SmoothStep(0f, 1f, (time - 4.4f) / 0.9f));
                    return (At(1.3f, 0.4f, -14f), At(x + 0.7f, 1.35f, -5f), 52f);
                }, s, b));
                sharp = null;
            }
            if (Scene_("watch"))
            {
                Put(s, SmallX, -0.6f, 180f);
                Put(b, -3.2f, -8.6f, 262f);
                b.lights = true;
                yield return PlayFor(1.2f);
                s.scared = true;
                b.Drive(Road(3f, (-3.2f, -8.6f), (-12f, -9.8f), (-26f, -11f)), 0f, 2.6f);
                var rim = Lamp(LightType.Point, At(3.2f, 2.5f, 2.6f), new Color(1f, 0.72f, 0.42f), 7f, 3.5f);
                yield return Film(Take(4f, time =>
                {
                    sharp = Vector3.Lerp(big.transform.position, small.transform.position, Mathf.SmoothStep(0f, 1f, (time - 2.4f) / 0.8f));
                    return (Push(At(3.3f, 2.15f, 3.7f), At(3.2f, 2.1f, 3.45f), time, 4f), At(-2.2f, 0.85f, -6.5f), 58f);
                }, s, b));
                sharp = null;
                Object.Destroy(rim.gameObject);
            }
            big.SetInWorld(false);

            if (Scene_("alone"))
            {
                Put(s, SmallX, 0.2f, 180f);
                yield return PlayFor(1.5f);
                s.scared = true;
                s.jumpAt = 3.1f;
                s.Say("HHHH", 3.6f);
                flickerAt = 3f;
                Debug.Log("[Trailer] scream at 3.00 of the alone take");
                yield return Film(Take(6.4f, time => (Push(At(0.7f, 0.95f, -10f), At(1.3f, 0.9f, -7f), time, 6f), At(SmallX, 0.95f, -1f), 40f), s));
                flickerAt = float.MaxValue;
            }
            if (Scene_("out"))
            {
                Put(s, SmallX, 0.2f, 180f);
                s.lights = true;
                yield return PlayFor(1.5f);
                s.scared = true;
                s.Drive(Road(3f, (SmallX, 0.2f), (SmallX, -5.6f)), 0f, 1.5f);
                float done = s.Say("LRLRHH", 4.2f);
                Debug.Log($"[Trailer] captions out: small 4.20-{done:0.00}");
                yield return Film(Take(done + 0.5f, time =>
                {
                    sharp = small.transform.position;
                    return (Push(At(0.1f, 0.5f, -12.4f), At(0.2f, 0.5f, -13.6f), time, 6f), small.transform.position + Vector3.up * 0.9f, 42f);
                }, s));
                sharp = null;
            }
            // from behind its shoulder: only mist where it looks
            (Vector3, Vector3, float) Behind(float back, float high)
            {
                Vector3 at = small.transform.position, on = Vector3.ProjectOnPlane(small.transform.forward, Vector3.up).normalized;
                behind = Vector3.Slerp(behind, on, 1f - Mathf.Exp(-Time.deltaTime * 2.2f));
                return (at - behind * back + Vector3.up * high, at + behind * 4f + Vector3.up * 0.95f, 54f);
            }
            foreach (var (name, side) in new[] { ("right", -1f), ("left", 1f) })
            {
                if (!Scene_(name)) continue;
                Put(s, SmallX, -5.6f, 180f);
                s.lights = true;
                yield return PlayFor(1.5f);
                s.scared = true;
                behind = turn * Vector3.back;
                s.Drive(Road(3f, (SmallX, -5.6f), (SmallX, -9f), (SmallX + side * 5.6f, -9.3f)), 0.2f, 2.1f);
                s.Say(side < 0f ? "RRRRR" : "LLLLL", 0.2f);
                // the other way it comes round to the lens, nothing but night behind it
                yield return Film(Take(4.8f, time =>
                {
                    sharp = small.transform.position;
                    return side < 0f ? Behind(5.8f, 1.75f)
                        : (Push(At(14.2f, 0.5f, -11f), At(13.4f, 0.5f, -10.8f), time, 4.8f), Vector3.Lerp(At(3.4f, 1.1f, -9f), small.transform.position + Vector3.up * 0.9f, 0.88f), 34f);
                }, s));
                sharp = null;
            }

            var hat = Object.Instantiate(Resources.Load<GameObject>("Hats/" + CarVisuals.HatIds[Cowboy]), root);
            foreach (var col in hat.GetComponentsInChildren<Collider>()) Object.Destroy(col);
            hat.transform.SetPositionAndRotation(Floor(At(0f, 0f, 8f)) + Vector3.up * 0.1f, turn * Quaternion.Euler(14f, 60f, -16f));
            hat.transform.localScale *= 1.25f;
            var hatLight = Lamp(LightType.Spot, At(-3.2f, 2.6f, 10.4f), new Color(1f, 0.82f, 0.6f), 8f, 26f);
            hatLight.spotAngle = 34f;
            hatLight.transform.LookAt(At(0f, 0.2f, 8f));
            MoonFrom(-9f, 12f, 19f, 7f);
            if (Scene_("find"))
            {
                Put(s, 6.4f, 0.9f, 0f);
                s.lights = true;
                yield return PlayFor(1.5f);
                s.Drive(Road(3.6f, (6.4f, 0.9f), (6.4f, 8f), (4.2f, 8f)), 0f, 2.7f);
                yield return Film(Take(5.4f, time =>
                {
                    sharp = Vector3.Lerp(small.transform.position, At(0f, 0.3f, 8f), Mathf.SmoothStep(0f, 1f, (time - 3.4f) / 0.8f));
                    return (Push(At(-3.1f, 0.42f, 8.9f), At(-2.7f, 0.42f, 8.85f), time, 5f), At(1.9f, 0.95f, 7.9f), 46f);
                }, s));
                sharp = null;
            }
            if (Scene_("hat"))
            {
                Put(s, 4.4f, 8f, 270f);
                s.lights = true;
                yield return PlayFor(1.5f);
                yield return Film(Take(3f, time => (Push(At(1.1f, 1.25f, 10.2f), At(0.85f, 1.1f, 9.75f), time, 3f), At(0f, 0.2f, 8f), 42f), s));
            }
            if (Scene_("sad"))
            {
                Put(s, 4.4f, 8f, 270f);
                s.lights = true;
                yield return PlayFor(1.5f);
                hat.SetActive(false);
                s.darkAt = 2.9f;
                float done = s.Say("H-H-H", 0.7f);
                Debug.Log($"[Trailer] captions sad: small 0.70-{done:0.00}");
                yield return Film(Take(done + 0.9f, time => (Push(At(-2.4f, 0.5f, 9.5f), At(-1.5f, 0.5f, 9.2f), time, 4.5f), At(3.6f, 0.9f, 7.95f), 43f), s));
            }
            hat.SetActive(false);
            hatLight.enabled = false;

            // home again, lamps out, and the bulb in there is out too
            MoonFrom(-9f, 13f, -17f, -5f);
            bulb.enabled = lantern.enabled = false;
            if (Scene_("back"))
            {
                Put(s, 5.6f, -9.6f, 270f);
                yield return PlayFor(1.5f);
                behind = turn * Vector3.left;
                s.Drive(Road(3.8f, (5.6f, -9.6f), (1.05f, -9.6f), (1.05f, -3.2f)), 0f, 1.9f);
                yield return Film(Take(5f, _ =>
                {
                    sharp = small.transform.position;
                    return Behind(5.6f, 1.6f);
                }, s));
                sharp = null;
            }
            if (Scene_("leap"))
            {
                Put(s, 1.5f, -5.4f, 0f);
                yield return PlayFor(1.5f);
                s.Drive(Road(3f, (1.5f, -5.4f), (1.5f, -3.9f)), 0f, 0.9f);
                beast.SetInWorld(true);
                beast.SetInputEnabled(true);
                Put(c, -0.75f, 1.1f, 180f);
                c.lunge = 1000f; // no bodies in its way
                c.hidden = true;
                var face = Lamp(LightType.Spot, At(-1.6f, 0.5f, -9f), new Color(1f, 0.80f, 0.62f), 14f, 0f);
                face.spotAngle = 60f;
                face.transform.LookAt(At(-0.75f, 1.1f, -1f));
                yield return PlayFor(0.6f);
                const float Opens = 1.85f, Leaps = 1.9f; // seen and already coming
                yield return Film(Take(Leaps + 0.8f, time =>
                {
                    c.hidden = time < Opens;
                    c.lights = time >= Leaps;
                    c.eyes = 0.03f * Mathf.Clamp01((time - Opens) / 0.5f) + 0.42f * Mathf.Clamp01((time - Leaps + 0.1f) / 0.15f);
                    face.intensity = 95f * Mathf.Clamp01((time - Leaps) / 0.12f);
                    c.lunge = time < Leaps ? 1000f : Leaps;
                    sharp = beast.transform.position + turn * Vector3.back * 2.3f;
                    Vector3 shake = time < Leaps ? Vector3.zero : UnityEngine.Random.insideUnitSphere * 0.06f;
                    return (Push(At(-0.55f, 0.8f, -11.4f), At(-0.6f, 0.8f, -10.3f), time, Leaps) + shake, At(-0.3f, 1.0f, -2f) + shake, 44f);
                }, s, c));
            }
            Object.Destroy(lensVolume);

            foreach (var actor in actors) Object.Destroy(actor);
            yield return EndMatch();
        }

        Vector3 behind;

        // shallow focus and a harder, less blue night
        static (GameObject, DepthOfField) FilmLens()
        {
            var volume = new GameObject("FilmLens").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1000f;
            var focus = volume.profile.Add<DepthOfField>(true);
            focus.mode.Override(DepthOfFieldMode.Bokeh);
            focus.focalLength.Override(70f);
            focus.aperture.Override(2.8f);
            var colour = volume.profile.Add<ColorAdjustments>(false);
            colour.contrast.Override(24f);
            colour.saturation.Override(-20f);
            colour.postExposure.Override(0.3f);
            return (volume.gameObject, focus);
        }

        static void Dress(NetworkPlayer player, sbyte paint, sbyte hat)
        {
            Dress(player, paint);
            if (typeof(NetworkPlayer).GetField("hat", Fields)?.GetValue(player) is Unity.Netcode.NetworkVariable<sbyte> worn) worn.Value = hat;
        }

        // the shed with the most room round it; what still stands where the cars go is put away
        static (Vector3 middle, Quaternion turn) ClearShed(Transform root, Vector3 center)
        {
            var sheds = new[]
            {
                (-60f, -65f, 0f), (-25f, -72f, 0f), (25f, -70f, 180f), (60f, -62f, 90f), (0f, -40f, 270f),
                (-15f, -118f, 0f), (20f, -125f, 180f), (55f, -112f, 270f), (90f, -95f, 90f), (-20f, -95f, 90f), (85f, -135f, 0f),
            };
            List<Transform> InTheWay(Vector3 middle, Quaternion turn)
            {
                var found = new List<Transform>();
                foreach (Transform child in root)
                {
                    var r = child.GetComponentInChildren<Renderer>(true);
                    Vector3 at = r ? r.bounds.center : child.position;
                    if (r && Mathf.Max(r.bounds.size.x, r.bounds.size.z) > 30f) continue;
                    Vector3 d = Quaternion.Inverse(turn) * (at - middle);
                    if (child.name.StartsWith("Shed") && Mathf.Abs(d.x) < 4.5f && Mathf.Abs(d.z) < 5f) continue;
                    if (Mathf.Abs(d.x) < 12f && d.z > -18f && d.z < 13f) found.Add(child);
                }
                return found;
            }
            Vector3 best = default;
            Quaternion bestTurn = Quaternion.identity;
            List<Transform> least = null;
            foreach (var (x, z, yaw) in sheds)
            {
                Vector3 middle = center + new Vector3(x, 0f, z);
                var turn = Quaternion.Euler(0f, yaw, 0f);
                var way = InTheWay(middle, turn);
                if (least != null && way.Count >= least.Count) continue;
                (best, bestTurn, least) = (middle, turn, way);
            }
            Debug.Log($"[Trailer] shed at {best - center}, put away: {string.Join(", ", least.Select(t => t.name))}");
            foreach (var t in least) t.gameObject.SetActive(false);
            return (best, bestTurn);
        }
    }

    /// <summary>A car on cue in the night: talks with its turn signals, follows a road slowly, trembles; or leaps straight out.</summary>
    [DefaultExecutionOrder(-200)] // LateUpdate before CarLights'
    public class HuntActor : MonoBehaviour
    {
        const float BlinksPerSecond = 1.7f; // CarLights' flasher

        public NetworkPlayer player;
        public float Clock;
        public bool lights, scared, hidden;
        public float darkAt = float.MaxValue, jumpAt = float.MaxValue, lunge = float.MaxValue, eyes;

        string words;
        float from;
        List<Vector3> road;
        float roadFrom, top, speed;
        int near;
        bool jumped, braking;
        Light amber, glare;

        /// <summary>One letter a blink: L, R, H (both sides), - a breath. Returns when the line ends.</summary>
        public float Say(string value, float at)
        {
            words = value;
            from = at;
            return at + value.Length / BlinksPerSecond;
        }

        public void Drive(List<Vector3> value, float at, float metresPerSecond)
        {
            road = value;
            roadFrom = at;
            top = metresPerSecond;
            near = 0;
        }

        public void Stop()
        {
            road = null;
            words = null;
            lights = scared = hidden = jumped = braking = false;
            speed = Clock = eyes = 0f;
            darkAt = jumpAt = lunge = float.MaxValue;
        }

        /// <summary>The way through these points, its corners rounded, a point every 15 cm.</summary>
        public static List<Vector3> Round(List<Vector3> points, float radius)
        {
            var dense = new List<Vector3>();
            Vector3 last = points[0];
            void Line(Vector3 to)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(last, to) / 0.15f));
                for (int i = 0; i < n; i++) dense.Add(Vector3.Lerp(last, to, i / (float)n));
                last = to;
            }
            for (int i = 1; i < points.Count - 1; i++)
            {
                Vector3 p = points[i], a = points[i - 1] - p, b = points[i + 1] - p;
                Vector3 enter = p + a.normalized * Mathf.Min(radius, a.magnitude), leave = p + b.normalized * Mathf.Min(radius, b.magnitude);
                Line(enter);
                for (int k = 1; k <= 12; k++)
                {
                    float u = k / 12f;
                    Line(Vector3.Lerp(Vector3.Lerp(enter, p, u), Vector3.Lerp(p, leave, u), u));
                }
            }
            Line(points[^1]);
            dense.Add(points[^1]);
            return dense;
        }

        void Update()
        {
            var signal = CarTurnSignal.Off;
            bool flash = Mathf.Repeat(Time.time * BlinksPerSecond, 1f) < 0.5f;
            if (words != null && Clock >= from)
            {
                // letters change while the lamps are dark
                int i = Mathf.FloorToInt((Clock - from) * BlinksPerSecond);
                if (letterAt != i && !flash || letterAt < 0) letterAt = i;
                if (letterAt < words.Length && i < words.Length)
                    signal = words[letterAt] switch { 'L' => CarTurnSignal.Left, 'R' => CarTurnSignal.Right, 'H' => CarTurnSignal.Hazards, _ => CarTurnSignal.Off };
            }
            else letterAt = -1;
            bool moving = speed > 0.2f;
            float throttle = lunge < 999f && Clock >= lunge ? 1f : !moving ? 0f : braking ? -0.3f : 0.18f;
            player.SetBotInput(new CarInputState(throttle, steer, !moving && throttle <= 0f, false, false, lights && Clock < darkAt, signal));

            // the lamps throw a little orange round them
            if (!amber) amber = Glow(new Color(1f, 0.45f, 0.06f), 6f);
            var box = player.Car.BodyBounds;
            float side = signal == CarTurnSignal.Left ? -1f : signal == CarTurnSignal.Right ? 1f : 0f;
            amber.transform.localPosition = new Vector3(side * (box.extents.x + 0.15f), box.min.y + 0.55f, box.max.z + 0.35f);
            amber.intensity = Mathf.MoveTowards(amber.intensity, signal != CarTurnSignal.Off && flash ? 7f : 0f, Time.deltaTime * 70f);
            Bulbs(signal);
            if (eyes <= 0f && !glare) return;
            if (!glare) glare = Glow(new Color(1f, 0.1f, 0.05f), 9f);
            glare.transform.localPosition = new Vector3(0f, 1.3f, box.max.z + 0.7f);
            glare.intensity = eyes * 7f;
        }

        readonly GameObject[] bulbs = new GameObject[2];

        // the front signals' lenses, burning bright enough to read from across the yard
        void Bulbs(CarTurnSignal signal)
        {
            if (!TryGetComponent(out CarLights lamps)) return;
            if (typeof(CarLights).GetField("frontSignals", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?.GetValue(lamps) is not Renderer[] lenses) return;
            for (int i = 0; i < 2 && i < lenses.Length; i++)
            {
                if (!lenses[i]) continue;
                if (!bulbs[i])
                {
                    bulbs[i] = new GameObject("FilmBulb");
                    bulbs[i].transform.SetParent(transform, false);
                    var halo = bulbs[i].AddComponent<SpriteRenderer>();
                    halo.sprite = Halo();
                    halo.color = new Color(1f, 0.42f, 0.02f);
                }
                bulbs[i].transform.position = lenses[i].bounds.center + transform.forward * 0.2f;
                // the same size on a phone from near and far
                Vector3 eye = Camera.main.transform.position;
                bulbs[i].transform.rotation = Quaternion.LookRotation(bulbs[i].transform.position - eye);
                bulbs[i].transform.localScale = Vector3.one * Mathf.Clamp(Vector3.Distance(eye, bulbs[i].transform.position) * 0.085f, 0.5f, 1.1f);
                bulbs[i].SetActive(amber.intensity > 2.5f && !hidden
                    && (signal == CarTurnSignal.Hazards || signal == (i == 0 ? CarTurnSignal.Left : CarTurnSignal.Right)));
            }
        }

        static Sprite haloSprite;

        // one metre across: a bright heart in a soft glow
        static Sprite Halo()
        {
            if (haloSprite) return haloSprite;
            const int n = 128;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Clamp01(new Vector2(x - n * 0.5f + 0.5f, y - n * 0.5f + 0.5f).magnitude / (n * 0.5f));
                    float glow = (1f - d) * (1f - d) * 0.55f, heart = Mathf.Clamp01((0.24f - d) / 0.08f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Max(glow, heart)));
                }
            texture.Apply();
            return haloSprite = Sprite.Create(texture, new Rect(0, 0, n, n), Vector2.one * 0.5f, n);
        }

        bool gone;
        int letterAt = -1;
        float steer;

        Light Glow(Color color, float range)
        {
            var light = new GameObject("FilmGlow").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = 0f;
            return light;
        }

        // a bot's lamps come on by themselves in the dark; these are on cue
        void LateUpdate()
        {
            if (TryGetComponent(out CarLights lamps)) lamps.AutoHeadlights = false;
            if (hidden) foreach (var l in GetComponentsInChildren<Light>()) l.enabled = false;
            if (TryGetComponent(out CarContactShadow patch)) patch.enabled = !hidden; // drawn apart from the car's renderers
            if (hidden == gone) return;
            gone = hidden;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.forceRenderingOff = hidden;
            foreach (var l in GetComponentsInChildren<Light>()) l.enabled = !hidden;
        }

        void FixedUpdate()
        {
            var body = player.Car.Body;
            if (body.isKinematic) return;
            float dt = Time.fixedDeltaTime;
            body.detectCollisions = lunge > 10000f;
            Vector3 on = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            float curve = 0f;
            if (lunge < 999f && Clock >= lunge)
            {
                speed = Mathf.MoveTowards(speed, 15f, dt * 75f);
            }
            else if (road != null && Clock >= roadFrom)
            {
                Vector3 at = body.position;
                float Gap(int i) => Vector3.ProjectOnPlane(road[i] - at, Vector3.up).magnitude;
                while (near < road.Count - 1 && Gap(near + 1) <= Gap(near)) near++;
                float left = (road.Count - 1 - near) * 0.15f;
                float want = Mathf.Min(top, Mathf.Sqrt(2f * 1.1f * left));
                braking = want < top - 0.05f && left < 3f;
                speed = left < 0.1f ? 0f : Mathf.MoveTowards(speed, want, dt * (want < speed ? 6f : 1.3f));
                Vector3 aim = road[Mathf.Min(near + 10, road.Count - 1)] - at;
                aim.y = 0f;
                float off = Vector3.SignedAngle(on, aim, Vector3.up) * Mathf.Deg2Rad;
                if (aim.magnitude > 0.6f) curve = Mathf.Clamp(2f * Mathf.Sin(off) / Mathf.Max(1f, aim.magnitude), -0.45f, 0.45f);
            }
            else speed = Mathf.MoveTowards(speed, 0f, dt * 4f);
            steer = Mathf.MoveTowards(steer, Mathf.Clamp(curve / 0.3f, -1f, 1f), dt * 4f);
            Vector3 v = on * speed;
            float rise = body.linearVelocity.y;
            if (!jumped && Clock >= jumpAt)
            {
                jumped = true;
                rise += 1.5f;
            }
            body.linearVelocity = new Vector3(v.x, rise, v.z);
            var spin = body.angularVelocity;
            spin.y = curve * speed;
            if (scared)
            {
                float hard = jumped ? 1f : 0.55f;
                spin += transform.forward * (Mathf.Sin(Clock * 58f) * 0.32f * hard);
            }
            body.angularVelocity = spin;
        }
    }
}
#endif
