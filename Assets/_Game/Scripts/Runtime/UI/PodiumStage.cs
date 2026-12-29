using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.Players;
using UnityEngine;

namespace CarParty.UI
{
    /// <summary>Match-end ceremony in the sky: third, second, a drum roll, the champion with a trophy, then a wide shot the results panel
    /// sits beside. Everyone else is parked on the stage floor. Built on every machine from replicated scores.</summary>
    public partial class PodiumStage : MonoBehaviour
    {
        static readonly Vector3 StageAt = new(0f, 640f, 5200f);
        static readonly Color Gold = new(1f, 0.8f, 0.22f), Silver = new(0.8f, 0.83f, 0.9f), Bronze = new(0.85f, 0.5f, 0.26f);
        static readonly Color Brand = new(0.965f, 0.725f, 0.149f);
        static readonly Color Paper = new(0.96f, 0.96f, 0.94f);

        // place 1 in the middle, 2 on the left as the camera sees it, 3 on the right
        static readonly (float x, float height, Color color)[] Steps = { (0f, 2.4f, Gold), (-4.8f, 1.6f, Silver), (4.8f, 1.0f, Bronze) };

        // the ceremony's beats, seconds after the stage is up
        const float ThirdAt = 0.8f, SecondAt = 2.3f, DrumAt = 3.5f, ChampionAt = 5.35f, HeroAt = 7.7f;
        /// <summary>When the results panel may come in: the champion has had their moment.</summary>
        public const float ResultsAt = 8f;
        const float DropTime = 0.42f, DropHeight = 7f, RollTime = 1.1f;

        static PodiumStage live;
        /// <summary>The ceremony is still revealing: the results panel waits so it doesn't cover it.</summary>
        public static bool HoldsResults
        {
            get
            {
                var gm = GameManager.Instance;
                if (!live || !live.isActiveAndEnabled || !gm || !gm.IsSpawned || gm.State != GameState.MatchEnd) return false;
                // the stage goes up this frame
                if (!live.stage) return true;
                return live.champion != null && Time.time - live.shownAt < ResultsAt;
            }
        }
        /// <summary>Goes up by one per ceremony, so the results panel can tell a new one from the last.</summary>
        public static int Shows { get; private set; }

        class Seat
        {
            public NetworkPlayer player;
            public int place; // 0 for the crowd on the floor
            public Transform car;
            public Vector3 rest;
            public float yaw, height, length, landAt, hopAt = -9f, nextHop;
            public bool landed;
            public Light spot;
            public Vector3 nameAt;
            public float nameSize;
            public string name, titles = string.Empty;
            public int score, points;
        }

        Transform stage;
        float shownAt;
        readonly List<Seat> seats = new();
        readonly List<Seat> crowd = new();
        Seat champion;
        readonly List<Material> made = new();
        ParticleSystem confetti;
        Color winner = Brand;
        Color[] palette = { Brand, Paper };
        Transform trophy, halo;
        Material haloGlow;
        Light championLight;
        readonly Light[] headlights = new Light[2];
        bool drumPlayed, titlesRead;
        float nextFirework, nextHonk, nextCannons;

        void OnEnable() => live = this;

        void Update()
        {
            var gm = GameManager.Instance;
            bool want = gm && gm.IsSpawned && gm.State == GameState.MatchEnd;
            if (want && !stage) Build(gm);
            else if (!want && stage) Clear();
            if (!stage) return;
            Animate(gm, Time.time - shownAt);
        }

        /// <summary>The plates over the cars of the ceremony that is up, if any.</summary>
        public static void FillNames(List<PodiumNames.Entry> into)
        {
            if (!live || !live.stage) return;
            // the steps last, so theirs lie over the floor's
            foreach (var seat in live.crowd) into.Add(NameOf(seat));
            foreach (var seat in live.seats) into.Add(NameOf(seat));
        }

        static PodiumNames.Entry NameOf(Seat seat) => new()
        {
            At = seat.nameAt, Name = seat.name, Titles = seat.titles, Color = seat.player ? seat.player.Color : Color.white, Place = seat.place, Points = seat.points, Size = seat.nameSize,
        };

#if UNITY_EDITOR
        /// <summary>The UI gallery: the ceremony held at a moment after everyone has landed, moved into the gallery's own scene.</summary>
        internal void Preview(GameManager gm, CarModelLibrary library, UnityEngine.SceneManagement.Scene world, Camera eye, float t)
        {
            live = this;
            Build(gm, library);
            shownAt = Time.time - t;
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(stage.gameObject, world);
            foreach (var seat in seats.Concat(crowd))
            {
                seat.landed = true;
                seat.points = seat.score;
                seat.nameSize = 1f;
                if (seat.car) seat.car.gameObject.SetActive(true);
                if (seat.spot) seat.spot.intensity = 7f;
            }
            ReadTitles(gm);
            if (trophy) trophy.gameObject.SetActive(true);
            AnimateChampion(t);
            AnimateSet(t);
            var (at, look, fov) = shots[^1].pose(t);
            eye.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at));
            eye.fieldOfView = fov;
        }

        internal IReadOnlyList<Material> PreviewMade => made;
#endif

        void ReadTitles(GameManager gm)
        {
            var awards = gm.Awards.ToList();
            foreach (var seat in seats.Concat(crowd))
                seat.titles = string.Join("  ·  ", awards.Where(a => a.who == seat.name).Select(a => a.title).Take(2));
        }

        void Build(GameManager gm, CarModelLibrary library = null)
        {
            Shows++;
            shownAt = Time.time;
            drumPlayed = titlesRead = confettiRunning = false;
            var ranked = gm.Players.Where(p => p).OrderByDescending(p => p.Score).ThenBy(p => p.Slot).ToList();
            winner = ranked.Count > 0 ? ranked[0].Color : Brand;
            palette = new[] { winner, winner, Brand, Paper, new Color(0.9f, 0.22f, 0.27f) };
            stage = new GameObject("PodiumStage").transform;
            stage.position = StageAt;
            BuildSet();

            if (!library) library = FindAnyObjectByType<CarVisuals>()?.Library;
            for (int i = 0; i < ranked.Count; i++)
            {
                var player = ranked[i];
                var seat = new Seat { player = player, place = i < 3 ? i + 1 : 0, name = player.DisplayName, score = player.Score };
                if (seat.place > 0)
                {
                    var (x, height, color) = Steps[i];
                    seat.rest = StageAt + new Vector3(x, FloorTop + height, 0f);
                    seat.yaw = 196f - x * 2f;
                    seat.landAt = seat.place == 1 ? ChampionAt : seat.place == 2 ? SecondAt : ThirdAt;
                    seat.spot = StepSpot(seat.rest, seat.place == 1 ? Color.Lerp(winner, Color.white, 0.55f) : Color.Lerp(color, Color.white, 0.6f));
                    seats.Add(seat);
                }
                else
                {
                    // the rest park in a fan on the floor in front, alternating sides from the middle out
                    int k = crowd.Count;
                    int side = k % 2 == 0 ? 1 : -1, row = k / 10, along = k % 10 / 2;
                    float angle = side * (34f + along * 13f + row * 6f);
                    float radius = 10.2f + row * 2.6f;
                    seat.rest = StageAt + Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, -radius) + Vector3.up * FloorTop;
                    seat.yaw = 180f + angle * 0.55f;
                    seat.landed = true;
                    seat.nextHop = Random.Range(0.6f, 3f);
                    crowd.Add(seat);
                }
                if (library) seat.car = SpawnCar(library, seat);
                // over the trophy, over the roof
                seat.nameAt = seat.rest + Vector3.up * (seat.height + (seat.place == 1 ? 3.6f : 0.7f));
                seat.nameSize = seat.place > 0 ? 0f : 1f;
                if (seat.place > 0 && seat.car) seat.car.gameObject.SetActive(false);
                if (seat.place == 1) champion = seat;
            }

            if (champion != null)
            {
                trophy = Trophy(stage);
                trophy.gameObject.SetActive(false);
                championLight = new GameObject("ChampionLight").AddComponent<Light>();
                championLight.transform.SetParent(stage, false);
                championLight.transform.position = champion.rest + new Vector3(0f, 3.5f, -2.5f);
                championLight.type = LightType.Point;
                championLight.range = 16f;
                championLight.color = winner;
                championLight.intensity = 0f;
                championLight.shadows = LightShadows.None;
                if (champion.car)
                    for (int s = 0; s < 2; s++)
                    {
                        var lamp = new GameObject("Headlight").AddComponent<Light>();
                        lamp.transform.SetParent(champion.car, false);
                        lamp.transform.localPosition = new Vector3((s == 0 ? -0.6f : 0.6f), 0.65f, champion.length * 0.5f);
                        lamp.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
                        lamp.type = LightType.Spot;
                        lamp.spotAngle = 60f;
                        lamp.range = 14f;
                        lamp.color = new Color(1f, 0.96f, 0.86f);
                        lamp.intensity = 0f;
                        lamp.shadows = LightShadows.None;
                        headlights[s] = lamp;
                    }
            }

            confetti = Confetti(stage, StageAt + Vector3.up * 14f, winner);
            BuildShots();
        }

        Transform SpawnCar(CarModelLibrary library, Seat seat)
        {
            var root = new GameObject($"PodiumCar_{seat.name}").transform;
            root.SetParent(stage, false);
            root.SetPositionAndRotation(seat.rest, Quaternion.Euler(0f, seat.yaw, 0f));
            int model = Mathf.Clamp(seat.player.DrivenModel, 0, library.Count - 1);
            CarVisuals.SpawnShowBody(library, model, seat.player.Color, root, out _, out var paint, seat.player.Finish, seat.player.Plate);
            if (paint) made.Add(paint);
            if (root.Find(CarVisuals.BodyName) is { } shown &&
                CarDriver.Sit(shown, library[model], seat.player.Color) is { } driver) driver.Cheers = seat.place == 1;
            var bounds = new Bounds(root.position, Vector3.zero);
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!any) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
                any = true;
            }
            // the body sits on the root's floor; the root is what the ceremony moves
            if (any)
            {
                foreach (Transform child in root) child.position += Vector3.up * (seat.rest.y - bounds.min.y);
                seat.height = bounds.size.y;
                seat.length = Mathf.Max(bounds.size.x, bounds.size.z);
            }
            else (seat.height, seat.length) = (1.4f, 4.2f);
            return root;
        }

        void Animate(GameManager gm, float t)
        {
            // titles come in the match log, which can land a moment after the state
            if (!titlesRead && t > 0.5f)
            {
                titlesRead = true;
                ReadTitles(gm);
            }

            foreach (var seat in seats) AnimateSeat(seat, t);
            foreach (var seat in crowd) AnimateCrowd(seat, t);

            if (!drumPlayed && t >= DrumAt && champion != null)
            {
                drumPlayed = true;
                SoundBank.Play2D(PodiumSounds.DrumRoll, 0.75f);
            }

            AnimateChampion(t);
            AnimateSet(t);
            Film(t);

            if (t < ChampionAt || champion == null) return;
            if (t >= nextCannons)
            {
                nextCannons = t + 4f;
                confetti.Emit(140);
                Cannons();
            }
            if (t >= nextFirework)
            {
                nextFirework = t + Random.Range(0.4f, 1f);
                var colour = palette[Random.Range(0, palette.Length)];
                var from = StageAt + new Vector3(Random.Range(-17f, 17f), 1f, Random.Range(9f, 15f));
                float rise = Random.Range(10f, 17f);
                if (FxBursts.Firework(from, rise, Color.Lerp(colour, Color.white, 0.15f)))
                    FxBursts.After(FxBursts.FireworkClimb, () => SoundBank.PlayBig(SoundBank.Firework, from + Vector3.up * rise, 0.5f, 20f, 120f));
            }
            if (crowd.Count > 0 && t >= nextHonk)
            {
                nextHonk = t + Random.Range(1.6f, 3.6f);
                Honk(crowd[Random.Range(0, crowd.Count)], t);
            }
        }

        void AnimateSeat(Seat seat, float t)
        {
            float since = t - seat.landAt;
            if (since < -DropTime) return;
            if (seat.car && !seat.car.gameObject.activeSelf) seat.car.gameObject.SetActive(true);
            float lift;
            if (since < 0f)
            {
                // falls in, gathering speed
                float s = 1f + since / DropTime;
                lift = DropHeight * (1f - s * s);
            }
            else
            {
                if (!seat.landed) Land(seat, t);
                // a couple of settling bounces, then the champion's victory hops
                lift = 0.45f * Mathf.Abs(Mathf.Sin(since * 9f)) * Mathf.Exp(-since * 4.5f);
                if (seat.place == 1) lift += Hop(t, seat.hopAt, 0.9f, 0.6f);
            }
            if (seat.car)
            {
                float yaw = seat.yaw;
                // the champion turns on the spot, with a full spin on each hop
                if (seat.place == 1 && since > 0f)
                {
                    yaw += since * 22f;
                    float h = Mathf.Clamp01((t - seat.hopAt) / 0.6f);
                    if (h > 0f && h < 1f) yaw += Mathf.SmoothStep(0f, 360f, h);
                }
                seat.car.SetPositionAndRotation(seat.rest + Vector3.up * lift, Quaternion.Euler(0f, yaw, 0f));
            }
            if (since < 0f) return;
            if (seat.place == 1 && seat.hopAt < t - 2.6f && since > 1.4f) seat.hopAt = t;

            float rolled = Mathf.Clamp01((since - 0.25f) / RollTime);
            rolled = 1f - (1f - rolled) * (1f - rolled) * (1f - rolled);
            seat.points = Mathf.RoundToInt(seat.score * rolled);
            // the name pops in a beat after the car
            float pop = Mathf.Clamp01((since - 0.1f) / 0.3f);
            seat.nameSize = pop <= 0f ? 0f : 1f + 0.35f * Mathf.Sin(pop * Mathf.PI) * (1f - pop * 0.5f);
            if (seat.spot)
            {
                float flash = Mathf.Exp(-since * 3f);
                seat.spot.intensity = 7f + 14f * flash;
            }
        }

        void Land(Seat seat, float t)
        {
            seat.landed = true;
            var step = Steps[seat.place - 1];
            Vector3 foot = seat.rest;
            FxBursts.DustRing(foot + Vector3.up * 0.05f, 2.4f, Color.Lerp(step.color, Color.white, 0.4f));
            FxBursts.Burst(foot + Vector3.up * 0.6f, seat.place == 1 ? 3f : 1.6f, seat.place == 1 ? winner : step.color, seat.place == 1 ? 90 : 36);
            SoundBank.PlayAt(SoundBank.Thud, foot, 1f);
            SoundBank.Play2D(SoundBank.Celebrate, seat.place == 1 ? 0.85f : 0.4f);
            foreach (var other in crowd) other.hopAt = t + Random.Range(0.05f, 0.4f);
            if (seat.place != 1) return;

            FxBursts.Pop(foot + Vector3.up * 1.2f, 3.4f, winner);
            SoundBank.Play2D(SoundBank.Fanfare, 0.85f);
            confetti.Emit(420);
            Cannons();
            nextCannons = t + 4f;
            nextFirework = t + 0.15f;
            nextHonk = t + 1.8f;
            foreach (var other in crowd) Honk(other, t + Random.Range(0.1f, 0.7f));
            if (trophy) trophy.gameObject.SetActive(true);
        }

        void AnimateCrowd(Seat seat, float t)
        {
            if (t >= seat.nextHop)
            {
                seat.hopAt = t;
                seat.nextHop = t + Random.Range(2.2f, 4.5f);
            }
            float lift = Hop(t, seat.hopAt, 0.45f, 0.42f);
            if (seat.car)
            {
                // a little nose-up wiggle on each hop
                float tilt = lift * -14f;
                seat.car.SetPositionAndRotation(seat.rest + Vector3.up * lift, Quaternion.Euler(tilt, seat.yaw, 0f));
            }
            seat.points = Mathf.RoundToInt(seat.score * Mathf.Clamp01((t - 0.6f) / RollTime));
        }

        // a single hop of the height and length starting at the time
        static float Hop(float t, float at, float height, float length)
        {
            float h = (t - at) / length;
            return h > 0f && h < 1f ? height * Mathf.Sin(h * Mathf.PI) : 0f;
        }

        void Honk(Seat seat, float at)
        {
            if (!seat.car) return;
            Vector3 where = seat.rest + Vector3.up;
            float delay = Mathf.Max(0f, at - (Time.time - shownAt));
            if (delay <= 0f || !FxBursts.After(delay, () => { if (stage) SoundBank.PlayAt(SoundBank.Horn, where, 0.55f); }))
                SoundBank.PlayAt(SoundBank.Horn, where, 0.55f);
            seat.hopAt = Mathf.Max(seat.hopAt, at);
        }

        void AnimateChampion(float t)
        {
            if (champion == null) return;
            float since = t - ChampionAt;
            if (championLight) championLight.intensity = since < 0f ? 0f : 4f + 26f * Mathf.Exp(-since * 2.2f) + Mathf.Sin(t * 3f);
            for (int s = 0; s < 2; s++)
            {
                if (!headlights[s]) continue;
                // flashes as it lands, then a double flash now and then
                bool on = since >= 0f && (since < 1.6f ? Mathf.Repeat(since, 0.3f) < 0.15f : Mathf.Repeat(since, 3f) is < 0.12f or (> 0.24f and < 0.36f));
                headlights[s].intensity = on ? 9f : 0f;
            }
            if (trophy && since >= 0f)
            {
                Vector3 top = champion.rest + Vector3.up * (champion.height + 0.55f);
                float drop = Mathf.Clamp01((since - 0.15f) / 0.5f);
                drop = 1f - (1f - drop) * (1f - drop);
                float bob = Mathf.Sin(t * 2.2f) * 0.08f;
                trophy.SetPositionAndRotation(top + Vector3.up * ((1f - drop) * 6f + bob + Hop(t, champion.hopAt, 0.9f, 0.6f)),
                    Quaternion.Euler(0f, t * 70f, 0f));
                float grow = Mathf.Clamp01((since - 0.15f) / 0.35f);
                trophy.localScale = Vector3.one * (grow + 0.15f * Mathf.Sin(grow * Mathf.PI));
            }
        }

        void Cannons()
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var from = StageAt + new Vector3(side * 8.15f, 1.7f, 3.6f); // out of the modelled cannons
                for (int i = 0; i < 80; i++)
                {
                    var colour = palette[Random.Range(0, palette.Length)];
                    var velocity = new Vector3(-side * Random.Range(2f, 6.5f), Random.Range(12f, 18f), Random.Range(-3f, 1.5f));
                    if (!FxBursts.Confetti(from, velocity, 0.4f, colour)) return;
                }
            }
        }

        void Clear()
        {
            if (stage) Destroy(stage.gameObject);
            stage = null;
            foreach (var m in made) if (m) Destroy(m);
            made.Clear();
            seats.Clear();
            crowd.Clear();
            shots.Clear();
            champion = null;
            confetti = null;
            trophy = halo = null;
            haloGlow = winnerPaint = lampGlow = null;
            championLight = null;
            headlights[0] = headlights[1] = null;
            sweeps[0] = sweeps[1] = null;
        }

        void OnDestroy()
        {
            Clear();
            if (live == this) live = null;
        }
    }
}
