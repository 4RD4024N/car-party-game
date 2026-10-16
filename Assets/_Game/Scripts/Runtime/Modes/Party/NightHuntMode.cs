using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The night hunt: hunters and hiders in a cursed village, always at night, in fog. The hunters are players (the
    /// host's number of them, <see cref="MatchRules.Creatures"/>; a van stands in for their model), let loose from the
    /// chapel a little after the hiders scatter; a hunter touching a hider's car catches them, and the hider is out.
    /// Hiders who are still free when the time is up score; if every hider is caught, the hunters do.
    /// <para>
    /// The dark is the game: nobody sees far without their headlights, and headlights give a car away. So does noise:
    /// the throttle, speed, boost and horn make a hider heard - the engine itself, and on the hunters' screens a ring
    /// somewhere near a loud car. Holding Alt shuts a hider's exhaust: nearly silent, but held to 40 km/h and only
    /// for so long (<see cref="MatchRules.MuffleSeconds"/>, filling again in <see cref="MatchRules.MuffleRefill"/>).
    /// Held past empty, the exhaust bangs - PATTT - and the hunters see that car through every wall for a few seconds.
    /// </para>
    /// The village is built in code on every machine (art keys "Haunt*", see ArtSource/Party/HORROR_BLENDER_PROMPT.md);
    /// the night, the fog, the rings and the outlines are each machine's own, from replicated state (badges, the
    /// replicated input, <see cref="NetworkPlayer.RevealedFor"/>).
    /// </summary>
    public class NightHuntMode : GameMode
    {
        public const string HunterBadge = "YARATIK";
        public const string HiderBadge = "SAKLANAN";
        static readonly Color32 HunterPaint = new(28, 26, 30, 255);

        [Header("Village")]
        [SerializeField] Vector3 center = new(-1400f, 300f, 0f);
        [Tooltip("Half the village's width: the walls stand this far from the middle.")]
        [SerializeField] float half = 100f;

        [Header("Rules")]
        [Tooltip("Seconds the hiders get before the hunters are let out of the chapel.")]
        [SerializeField] float headStart = 12f;
        [Tooltip("How close (m) a hunter's hull must come to a hider's to catch it: a touch.")]
        [SerializeField] float catchReach = 0.45f;
        [SerializeField] float respawnCooldown = 5f;

        [Header("Night")]
        [SerializeField] Color fogColor = new(0.018f, 0.022f, 0.026f);
        [SerializeField] float fogDensity = 0.06f;
        [SerializeField] Color ambient = new(0.012f, 0.014f, 0.02f);
        [Tooltip("The hunters' eyes: a red-tinted, thinner night.")]
        [SerializeField] Color hunterFogColor = new(0.05f, 0.008f, 0.01f);
        [SerializeField] float hunterFogDensity = 0.035f;
        [SerializeField] Color hunterAmbient = new(0.07f, 0.02f, 0.025f);
        [Tooltip("Headlight beams' reach and brightness, times their usual, in the dark.")]
        [SerializeField] float beamScale = 2.4f;
        [Tooltip("Headlight beams' cone (degrees) in the dark.")]
        [SerializeField] float beamSpread = 62f;

        static readonly Color Mud = new(0.17f, 0.15f, 0.12f);
        static readonly Color Stone = new(0.27f, 0.27f, 0.29f);
        static readonly Color Wood = new(0.22f, 0.15f, 0.1f);
        static readonly Color DeadWood = new(0.12f, 0.1f, 0.09f);
        static readonly Color Rust = new(0.3f, 0.17f, 0.1f);
        static readonly Color Hay = new(0.42f, 0.36f, 0.2f);
        static readonly Color LampGlow = new(0.75f, 0.85f, 0.45f);

        // ---------------------------------------------------------------- state (host)

        readonly HashSet<NetworkPlayer> hunters = new();
        readonly List<NetworkPlayer> hiding = new();
        readonly List<NetworkPlayer> caught = new();
        readonly Dictionary<NetworkPlayer, float> lastRespawn = new();
        int roundNumber;
        float releaseAt;
        bool playing;
        // The round began with hunters (alone in the room there are none: the village is yours till the time is up).
        bool hadHunters;

        // ---------------------------------------------------------------- the village

        Transform root;
        readonly List<Vector3> hiderSpots = new();     // where hiders start, round the edge
        readonly List<Vector3> hunterSpots = new();    // in the chapel
        readonly List<Vector3> hidingPlaces = new();   // for hiding bots: in the sheds, behind the crypt...
        readonly List<Vector3> patrol = new();         // for hunting bots
        readonly List<(Light light, float seed, float level)> lamps = new();

        public override string DisplayName => "GECE AVI";
        public override string Instructions =>
            "Karanlıkta saklan, süre bitene kadar yakalanma! Gaz ve korna ses yapar; Alt ile egzozu kapat (40 km/s'yi geçemezsin). " +
            "Yaratıklar: saklananları bul, dokun ve yakala.";
        public override bool ShowNameTags => false;

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (playing && (hiding.Count == 0 || (hadHunters && hunters.Count(h => h) == 0)));

        public override string Status
        {
            get
            {
                float wait = releaseAt - Time.time;
                string release = playing && wait > 0f ? $"Yaratıklar {Mathf.CeilToInt(wait)} sn sonra salınıyor   ·   " : string.Empty;
                return $"{release}Saklanan {hiding.Count}/{hiding.Count + caught.Count}   ·   {Seconds(TimeRemaining)} sn";
            }
        }

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildVillage();

        protected override void ClearMap()
        {
            SetNight(false, false);
            foreach (var (shells, material) in outlines.Values)
            {
                foreach (var shell in shells) if (shell) Destroy(shell);
                if (material) Destroy(material);
            }
            outlines.Clear();
            foreach (var glow in glows.Values) if (glow) Destroy(glow.gameObject);
            glows.Clear();
            foreach (var (ring, material, _) in rings)
            {
                if (ring) Destroy(ring.gameObject);
                if (material) Destroy(material);
            }
            rings.Clear();
            if (root) Destroy(root.gameObject);
            root = null;
            hiderSpots.Clear();
            hunterSpots.Clear();
            hidingPlaces.Clear();
            patrol.Clear();
            lamps.Clear();
        }

        // ================= Roles =================

        /// <summary>Any machine: a hunter this round (from the badge the host gave).</summary>
        public static bool IsHunter(NetworkPlayer p) => p && p.Badge == HunterBadge;

        /// <summary>Any machine: a hider still free this round.</summary>
        public static bool IsHider(NetworkPlayer p) => p && p.Badge == HiderBadge && p.IsInWorld;

        public override bool AllowsMuffle(NetworkPlayer player) => IsHider(player);

        // Host, before anyone is placed: who hunts this round (the host's number, the turns going round the room).
        public override void PrepareRound()
        {
            hunters.Clear();
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int count = players.Count < 2 ? 0 : GameManager.Instance ? GameManager.Instance.Rules.CreatureCount(players.Count) : 1;
            for (int i = 0; i < players.Count; i++)
                if ((i + roundNumber) % players.Count < count) hunters.Add(players[i]);
            roundNumber++;
        }

        public override Pose GetSpawnPose(int slot)
        {
            var player = NetworkPlayer.All.FirstOrDefault(p => p.Slot == slot);
            bool hunter = player && hunters.Contains(player);
            var spots = hunter ? hunterSpots : hiderSpots;
            if (spots.Count == 0) return new Pose(center + Vector3.up * 0.6f, Quaternion.identity);
            var team = NetworkPlayer.All.Where(p => p && hunters.Contains(p) == hunter);
            int index = player ? Teams.IndexInTeam(team, player) : Mathf.Abs(slot);
            Vector3 spot = spots[index % spots.Count] + Vector3.up * 0.6f;
            // Hiders face the middle; hunters face out of the chapel's door (south).
            Quaternion facing = hunter ? Quaternion.LookRotation(Vector3.back) : ArenaKit.Flat(center - spot);
            if (index >= spots.Count) spot += facing * Vector3.back * 7f * (index / spots.Count);
            return new Pose(spot, facing);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            hiding.Clear();
            caught.Clear();
            lastRespawn.Clear();
            playing = false;
            hadHunters = hunters.Count > 0;
            int van = VanModel();
            foreach (var p in players)
            {
                if (hunters.Contains(p))
                {
                    p.SetBadge(HunterBadge);
                    p.SetTeamColor(HunterPaint);
                    if (van >= 0) p.SetModelOverride(van);
                }
                else
                {
                    p.SetBadge(HiderBadge);
                    hiding.Add(p);
                }
            }
        }

        /// <summary>
        /// The hunters' car: their own model ("creature", see ArtSource/Party/HORROR_BLENDER_PROMPT.md) once it is in the
        /// car library, the van until then.
        /// </summary>
        static int VanModel()
        {
            var visuals = FindAnyObjectByType<CarVisuals>();
            var library = visuals ? visuals.Library : null;
            if (!library) return -1;
            int van = -1;
            for (int i = 0; i < library.Count; i++)
            {
                if (!library[i].model) continue;
                if (library[i].model.name == "creature") return i;
                if (library[i].model.name is "van" or "mitsubishi-l300") van = i; // the L300 takes the van's slot
            }
            return van;
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            releaseAt = Time.time + headStart;
            // The hiders are off; the hunters wait in the chapel a little.
            foreach (var h in hunters) if (h) h.SetInputEnabled(false);
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            NetworkPlayer.CarsCollided += OnCarsCollided;
        }

        void OnDisable()
        {
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            SetNight(false, false);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            hiding.RemoveAll(p => !p);
            hunters.RemoveWhere(p => !p);
            if (!playing) return;

            if (Time.time >= releaseAt)
                foreach (var h in hunters)
                    if (h && !h.InputEnabled) h.SetInputEnabled(true);

            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                if (p.transform.position.y < center.y - 10f) PlaceAtSpawn(p);
            }

            // A touch catches: any hider car within reach of a hunter's hull.
            if (Time.time < releaseAt) return;
            foreach (var hunter in hunters)
            {
                if (!hunter || !hunter.IsInWorld) continue;
                foreach (var hider in Touching(hunter)) Catch(hider, hunter);
            }
        }

        static readonly Collider[] Near = new Collider[24];

        List<NetworkPlayer> Touching(NetworkPlayer hunter)
        {
            var found = new List<NetworkPlayer>();
            var hull = hunter.GetComponent<BoxCollider>();
            if (!hull) return found;
            var t = hull.transform;
            Vector3 middle = t.TransformPoint(hull.center);
            Vector3 extents = Vector3.Scale(hull.size * 0.5f, t.lossyScale) + Vector3.one * catchReach;
            int count = Physics.OverlapBoxNonAlloc(middle, extents, Near, t.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var body = Near[i].attachedRigidbody;
                var p = body ? body.GetComponent<NetworkPlayer>() : null;
                if (p && p != hunter && hiding.Contains(p) && p.IsInWorld && !found.Contains(p)) found.Add(p);
            }
            return found;
        }

        // A crash reported between a hunter and a hider is a catch too, however soft.
        void OnCarsCollided(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            var gm = GameManager.Instance;
            if (!playing || !gm || gm.Mode != this || gm.State != GameState.Playing || Time.time < releaseAt) return;
            if (hunters.Contains(by) && hiding.Contains(victim)) Catch(victim, by);
            else if (hunters.Contains(victim) && hiding.Contains(by)) Catch(by, victim);
        }

        void Catch(NetworkPlayer hider, NetworkPlayer hunter)
        {
            if (!hiding.Remove(hider)) return;
            caught.Add(hider);
            hider.PlayCaught();
            hider.SetInWorld(false);
            hunter.SetModeValue(hunter.ModeValue + 1);
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (!playing || !player.IsInWorld) return;
            if (lastRespawn.TryGetValue(player, out float last) && Time.time - last < respawnCooldown) return;
            lastRespawn[player] = Time.time;
            PlaceAtSpawn(player);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            hunters.Remove(player);
            hiding.Remove(player);
            caught.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            // Free hiders at the end score; with none left, the hunters do.
            var winners = hiding.Count > 0 ? hiding.Where(p => p).ToList() : hunters.Where(p => p).ToList();
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p))
            {
                p.SetBadge(string.Empty);
                p.SetTeamColor();
                p.SetModelOverride();
                if (!p.IsInWorld) p.SetInWorld(true);
            }
            hiding.Clear();
            caught.Clear();
            return winners;
        }

        // ================= Bots =================

        // A hiding bot makes for its hiding place, quietly once a hunter is near, and runs for the place furthest from
        // a hunter that comes close. A hunting bot goes for a hider it can find - given away, noisy, lit up or near -
        // and walks the village otherwise.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing || hidingPlaces.Count == 0) return BotGoal.None;
            Vector3 position = bot.transform.position;
            if (hunters.Contains(bot))
            {
                if (Time.time < releaseAt) return BotGoal.None;
                NetworkPlayer target = null;
                float best = float.MaxValue;
                foreach (var h in hiding)
                {
                    if (!h || !h.IsInWorld) continue;
                    float d = Vector3.Distance(h.transform.position, position);
                    bool found = h.RevealedFor > 0f || d < 15f || (Noise(h) > 0.5f && d < 60f) || (h.InputState.Headlights && d < 55f);
                    if (found && d < best)
                    {
                        best = d;
                        target = h;
                    }
                }
                if (target) return BotGoal.DriveTo(target.transform.position, 30f, boost: best < 25f);
                var spot = patrol[(bot.Slot * 7 + (int)(Time.time / 9f)) % patrol.Count];
                return BotGoal.DriveTo(spot, 12f);
            }
            if (!IsHider(bot)) return BotGoal.None;
            var near = hunters.Where(h => h && h.IsInWorld && h.InputEnabled)
                .OrderBy(h => Vector3.Distance(h.transform.position, position)).FirstOrDefault();
            float danger = near ? Vector3.Distance(near.transform.position, position) : float.MaxValue;
            bool quiet = danger < 40f && bot.Car && bot.Car.MuffleNormalized > 0.25f;
            Vector3 place = hidingPlaces[Mathf.Abs(bot.Slot * 3 + 1) % hidingPlaces.Count];
            if (danger < 22f)
                place = hidingPlaces.OrderByDescending(p => Vector3.Distance(p, near.transform.position)).First();
            return BotGoal.DriveTo(place, danger < 22f ? 20f : 9f, boost: danger < 12f, muffle: quiet && danger >= 12f);
        }

        /// <summary>
        /// Any machine: how much noise a car makes now, 0 silent .. 1: its throttle and speed, a boost or the horn at
        /// full; a shut exhaust takes it down to a whisper (the horn still sounds).
        /// </summary>
        public static float Noise(NetworkPlayer p)
        {
            if (!p || !p.IsInWorld) return 0f;
            var input = p.InputState;
            float speed = p.Car ? Mathf.Abs(p.Car.ForwardSpeed) : 0f;
            float engine = Mathf.Clamp01(Mathf.Abs(input.Throttle) * 0.75f + Mathf.Clamp01(speed / 22f) * 0.35f);
            if (p.IsBoosting) engine = 1f;
            if (input.Muffle) engine *= 0.15f;
            return input.Horn ? 1f : engine;
        }

        // ================= HUD =================

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            if (IsHunter(player))
            {
                if (HuntersWaiting) return "Şapeldesin. Saklananlar dağılıyor...";
                bool given = NetworkPlayer.All.Any(p => IsHider(p) && p.RevealedFor > 0f);
                return given ? "PATTT! Biri yerini belli etti: kırmızı görünen arabaya git!"
                    : "Saklananları bul ve dokun!   ·   Gürültü halkalarını ve far ışıklarını takip et";
            }
            if (player.Badge != HiderBadge) return string.Empty;
            if (!player.IsInWorld) return "Yakalandın! Kalanları izliyorsun.";
            float noise = Noise(player);
            string meter = new string('▮', Mathf.RoundToInt(noise * 5f)) + new string('▯', 5 - Mathf.RoundToInt(noise * 5f));
            string exhaust = string.Empty;
            var car = player.Car;
            var gm = GameManager.Instance;
            if (car && gm)
            {
                float seconds = car.MuffleNormalized * gm.Rules.MuffleSecondsValue;
                exhaust = car.IsMuffled ? $"   ·   EGZOZ KAPALI {Mathf.CeilToInt(seconds)} sn (max 40 km/s)"
                    : $"   ·   Egzoz (Alt): {Mathf.FloorToInt(seconds)} sn";
            }
            return $"Gürültün {meter}{exhaust}   ·   Far: H";
        }

        // Any machine (clients have no releaseAt): the hunters' wait is in the replicated status line.
        static bool HuntersWaiting
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.State == GameState.Playing && gm.ModeStatus.StartsWith("Yaratıklar");
            }
        }

        public override (string main, string sub) CenterText(NetworkPlayer local)
        {
            if (!local || !HuntersWaiting) return (string.Empty, string.Empty);
            if (IsHunter(local)) return ("BEKLE...", "Saklananlar saklanıyor");
            if (IsHider(local)) return ("SAKLAN!", "Yaratıklar birazdan salınacak");
            return (string.Empty, string.Empty);
        }

        // ================= The night, the rings, the outlines (every machine) =================

        bool nightOn, nightHunter;
        bool savedFog;
        FogMode savedFogMode;
        Color savedFogColor, savedAmbient;
        float savedFogDensity, savedReflections;
        UnityEngine.Rendering.AmbientMode savedAmbientMode;
        Material savedSkybox;
        Camera savedCamera;
        CameraClearFlags savedClear;
        Color savedBackground;
        readonly List<(Light light, float intensity)> savedSuns = new();

        static Material revealTemplate;
        // A given-away car's outline: a shell under each of its parts, and their material.
        readonly Dictionary<NetworkPlayer, (List<GameObject> shells, Material material)> outlines = new();
        readonly Dictionary<NetworkPlayer, Light> glows = new();
        readonly Dictionary<NetworkPlayer, float> nextRing = new();
        readonly List<(Transform ring, Material material, float born)> rings = new();
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int OutlineId = Shader.PropertyToID("_Outline");

        void Update()
        {
            var gm = GameManager.Instance;
            var camera = Camera.main;
            bool round = gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            bool here = camera && InVillage(camera.transform.position);
            var local = NetworkPlayer.Local;
            SetNight(round && here, IsHunter(local));
            FlickerLamps();

            UpdateHunterGlows(round);
            bool hunterView = round && IsHunter(local);
            UpdateOutlines(hunterView);
            UpdateRings(hunterView);
        }

        bool InVillage(Vector3 p)
        {
            Vector3 d = p - center;
            return Mathf.Abs(d.x) < half + 40f && Mathf.Abs(d.z) < half + 40f && d.y > -60f && d.y < 120f;
        }

        void SetNight(bool on, bool hunter)
        {
            if (on == nightOn && (!on || hunter == nightHunter)) return;
            if (on && !nightOn)
            {
                savedFog = RenderSettings.fog;
                savedFogMode = RenderSettings.fogMode;
                savedFogColor = RenderSettings.fogColor;
                savedFogDensity = RenderSettings.fogDensity;
                savedAmbientMode = RenderSettings.ambientMode;
                savedAmbient = RenderSettings.ambientLight;
                savedReflections = RenderSettings.reflectionIntensity;
                savedSkybox = RenderSettings.skybox;
                savedSuns.Clear();
                foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.type == LightType.Directional && light.enabled)
                    {
                        savedSuns.Add((light, light.intensity));
                        light.intensity = 0f;
                    }
                savedCamera = Camera.main;
                if (savedCamera)
                {
                    savedClear = savedCamera.clearFlags;
                    savedBackground = savedCamera.backgroundColor;
                    savedCamera.clearFlags = CameraClearFlags.SolidColor;
                }
            }
            nightOn = on;
            nightHunter = hunter;
            if (on)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = hunter ? hunterFogColor : fogColor;
                RenderSettings.fogDensity = hunter ? hunterFogDensity : fogDensity;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = hunter ? hunterAmbient : ambient;
                RenderSettings.reflectionIntensity = 0.05f;
                RenderSettings.skybox = null;
                if (savedCamera) savedCamera.backgroundColor = RenderSettings.fogColor;
                CarLights.BeamScale = beamScale;
                CarLights.BeamSpread = beamSpread;
                return;
            }
            RenderSettings.fog = savedFog;
            RenderSettings.fogMode = savedFogMode;
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogDensity = savedFogDensity;
            RenderSettings.ambientMode = savedAmbientMode;
            RenderSettings.ambientLight = savedAmbient;
            RenderSettings.reflectionIntensity = savedReflections;
            RenderSettings.skybox = savedSkybox;
            foreach (var (light, intensity) in savedSuns) if (light) light.intensity = intensity;
            savedSuns.Clear();
            if (savedCamera)
            {
                savedCamera.clearFlags = savedClear;
                savedCamera.backgroundColor = savedBackground;
            }
            CarLights.BeamScale = 1f;
            CarLights.BeamSpread = CarLights.DefaultBeamSpread;
        }

        void FlickerLamps()
        {
            float t = Time.time;
            foreach (var (light, seed, level) in lamps)
            {
                if (!light) continue;
                float n = Mathf.PerlinNoise(t * 3.1f, seed);
                // Now and then a lamp dies for a moment.
                bool dead = Mathf.PerlinNoise(t * 0.7f, seed + 11f) < 0.22f;
                light.intensity = dead ? 0f : level * Mathf.Lerp(0.35f, 1.1f, n);
            }
        }

        // Every hunter carries a dull red glow: the hiders see one coming (and the hunter sees a little round itself).
        void UpdateHunterGlows(bool round)
        {
            foreach (var p in NetworkPlayer.All)
            {
                bool want = round && IsHunter(p) && p.IsInWorld;
                glows.TryGetValue(p, out var glow);
                if (want && !glow)
                {
                    var go = new GameObject("HunterGlow");
                    go.transform.SetParent(p.transform, false);
                    go.transform.localPosition = new Vector3(0f, 1.6f, 1.2f);
                    glow = go.AddComponent<Light>();
                    glow.type = LightType.Point;
                    glow.color = new Color(1f, 0.12f, 0.08f);
                    glow.range = 11f;
                    glow.intensity = 2.2f;
                    glow.shadows = LightShadows.None;
                    glows[p] = glow;
                }
                else if (!want && glow)
                {
                    Destroy(glow.gameObject);
                    glows.Remove(p);
                }
                if (glow) glow.intensity = 1.8f + Mathf.Sin(Time.time * 2.3f + p.Slot) * 0.5f;
            }
            foreach (var gone in glows.Keys.Where(k => !k).ToList()) glows.Remove(gone);
        }

        static Material Reveal(Color color, float outline)
        {
            if (!revealTemplate)
            {
                var shader = Resources.Load<Shader>("Shaders/Reveal");
                if (!shader) return null;
                revealTemplate = new Material(shader) { name = "Reveal" };
            }
            var material = new Material(revealTemplate);
            material.SetColor(ColorId, color);
            material.SetFloat(OutlineId, outline);
            return material;
        }

        // A hider whose exhaust banged: the hunters see its car through everything, pulsing red, for a few seconds.
        void UpdateOutlines(bool hunterView)
        {
            float pulse = 0.45f + 0.25f * Mathf.Sin(Time.time * 9f);
            foreach (var p in NetworkPlayer.All)
            {
                bool want = hunterView && IsHider(p) && p.RevealedFor > 0f;
                bool has = outlines.TryGetValue(p, out var outline);
                if (want && !has) outlines[p] = outline = BuildOutline(p);
                else if (!want && has)
                {
                    DestroyOutline(outline);
                    outlines.Remove(p);
                    continue;
                }
                if (want && outline.material) outline.material.SetColor(ColorId, new Color(1f, 0.12f, 0.08f, pulse));
            }
            foreach (var gone in outlines.Keys.Where(k => !k).ToList())
            {
                DestroyOutline(outlines[gone]);
                outlines.Remove(gone);
            }
        }

        // A shell over every visible part of the car (a body swapped later keeps none: the outline is rebuilt each bang).
        static (List<GameObject>, Material) BuildOutline(NetworkPlayer p)
        {
            var shells = new List<GameObject>();
            var material = Reveal(new Color(1f, 0.12f, 0.08f, 0.55f), 0.07f);
            if (!material) return (shells, null);
            var body = p.transform.Find("Body");
            foreach (var filter in (body ? body : p.transform).GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!filter.sharedMesh || !renderer || !renderer.enabled) continue;
                var copy = new GameObject("RevealShell");
                copy.transform.SetParent(filter.transform, false);
                copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var shell = copy.AddComponent<MeshRenderer>();
                shell.sharedMaterial = material;
                shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shell.receiveShadows = false;
                shells.Add(copy);
            }
            return (shells, material);
        }

        static void DestroyOutline((List<GameObject> shells, Material material) outline)
        {
            foreach (var shell in outline.shells) if (shell) Destroy(shell);
            if (outline.material) Destroy(outline.material);
        }

        // A loud hider: rings spread on the hunters' screens somewhere near it - the louder, the nearer the mark.
        void UpdateRings(bool hunterView)
        {
            float now = Time.time;
            if (hunterView)
                foreach (var p in NetworkPlayer.All)
                {
                    if (!IsHider(p)) continue;
                    float noise = Noise(p);
                    if (noise < 0.5f) continue;
                    if (nextRing.TryGetValue(p, out float at) && now < at) continue;
                    nextRing[p] = now + Mathf.Lerp(0.9f, 0.35f, noise);
                    Vector2 off = Random.insideUnitCircle * Mathf.Lerp(9f, 2f, noise);
                    SpawnRing(p.transform.position + new Vector3(off.x, 0.3f, off.y), noise);
                }
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var (ring, material, born) = rings[i];
                float age = (now - born) / 1.3f;
                if (!ring || age >= 1f || !hunterView)
                {
                    if (ring) Destroy(ring.gameObject);
                    if (material) Destroy(material);
                    rings.RemoveAt(i);
                    continue;
                }
                float size = Mathf.Lerp(1.5f, 9f, age);
                ring.localScale = new Vector3(size, 0.02f, size);
                material.SetColor(ColorId, new Color(1f, 0.85f, 0.5f, (1f - age) * 0.35f));
            }
        }

        void SpawnRing(Vector3 position, float noise)
        {
            var material = Reveal(new Color(1f, 0.85f, 0.5f, 0.35f), 0f);
            if (!material || !root) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(go.GetComponent<Collider>()); // not even for a frame: cars drive through the rings
            go.name = "NoiseRing";
            go.transform.SetParent(root, false);
            go.transform.position = position;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rings.Add((go.transform, material, Time.time));
        }

        // ================= The village (every machine) =================

        Vector3 At(float x, float z, float y = 0f) => center + new Vector3(x, y, z);

        void BuildVillage()
        {
            root = ArenaKit.Root("NightHuntVillage");
            var random = new System.Random(6661);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

            // The ground, and a wall all round (the village is closed: no way out in the dark).
            float span = half * 2f;
            ArenaKit.Box(root, "Ground", At(0f, 0f, -0.5f), new Vector3(span + 4f, 1f, span + 4f), Mud, art: "HauntFloor");
            for (int side = 0; side < 4; side++)
            {
                Vector3 normal = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                Vector3 along = Vector3.Cross(Vector3.up, normal);
                Vector3 size = Abs(along * (span + 2f) + normal * 1.2f + Vector3.up * 5f);
                ArenaKit.LongBox(root, "Wall", center + normal * (half + 0.6f) + Vector3.up * 2.5f, size, Stone, "HauntWall");
            }

            // Hiders start round the edge, facing in (nothing random is put on these spots).
            foreach (var (x, z) in new[] { (-85f, -85f), (85f, 85f), (85f, -85f), (-85f, 85f), (0f, -88f), (0f, 88f), (-88f, 0f), (88f, 0f) })
                hiderSpots.Add(At(x, z));

            BuildChapel();
            BuildGraveyard(R);
            BuildForest(R);
            BuildHamlet(R);
            BuildFarm(R);
            BuildLamps();

            // The hunters wait in the chapel; the bots walk a grid.
            foreach (var (x, z) in new[] { (-3.5f, -2f), (3.5f, -2f), (-3.5f, 6f), (3.5f, 6f) })
                hunterSpots.Add(At(x, z));
            for (int x = -80; x <= 80; x += 40)
                for (int z = -80; z <= 80; z += 40)
                    patrol.Add(At(x, z));
        }

        static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>A random piece may go at (x, z): not on a hider's start (a car must fit there, with room round it).</summary>
        bool Free(float x, float z, float room = 7f)
        {
            Vector3 p = At(x, z);
            foreach (var spot in hiderSpots)
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(spot.x, spot.z)) < room) return false;
            return true;
        }

        /// <summary>A modelled piece where there is a model for <paramref name="key"/>, nothing otherwise (decoration only).</summary>
        GameObject ArtOnly(string name, Vector3 middle, Vector3 size, string key, Quaternion? rotation = null)
        {
            var go = ArenaKit.Box(root, name, middle, size, Color.black, rotation, collider: false);
            if (ArenaKit.Dress(go, key)) return go;
            Destroy(go);
            return null;
        }

        static bool HasArt(string key) => PartyArt.Instance && PartyArt.Instance.Get(key);

        /// <summary>
        /// Something to bump into whose model is wider than what stops a car (a cross's arms, a lamp's arm, a tree's
        /// branches): a collider of <paramref name="solid"/> size, and the model in its own box of
        /// <paramref name="look"/> size. Without a model the plain collider box shows.
        /// </summary>
        void Solid(string name, Vector3 middle, Vector3 solid, Vector3 look, Color color, string key, Quaternion? rotation = null)
        {
            var box = ArenaKit.Box(root, name, middle, solid, color, rotation);
            if (!HasArt(key)) return;
            box.GetComponent<Renderer>().enabled = false;
            ArtOnly(name + "Look", middle, look, key, rotation);
        }

        /// <summary>
        /// A wall of a building turned <paramref name="turn"/>: built along its own Z (the wall models' length axis),
        /// as <see cref="ArenaKit.LongBox"/> does for walls that are not turned.
        /// </summary>
        GameObject TurnedWall(string name, Vector3 middle, Vector3 size, Color color, string key, Quaternion turn, bool collider = true)
        {
            if (size.x > size.z)
            {
                size = new Vector3(size.z, size.y, size.x);
                turn *= Quaternion.Euler(0f, 90f, 0f);
            }
            return ArenaKit.Box(root, name, middle, size, color, turn, collider, key);
        }

        // The chapel in the middle: the hunters' den. A nave with a wide door south and a narrow one north, pews, an
        // altar, a bell tower at the back; hiders who dare can slip in and out.
        void BuildChapel()
        {
            float w = 22f, l = 30f, h = 8f, t = 1f;
            var wall = new Color(0.3f, 0.29f, 0.3f);
            void Wall(string name, float x, float z, float sx, float sz) =>
                ArenaKit.LongBox(root, name, At(x, z, h * 0.5f), new Vector3(sx, h, sz), wall, "HauntChapelWall");
            Wall("ChapelWall_W", -w * 0.5f, 0f, t, l);
            Wall("ChapelWall_E", w * 0.5f, 0f, t, l);
            // South front: a 7 m door in the middle; north back: a 4 m door.
            Wall("ChapelWall_SW", -w * 0.25f - 1.75f, -l * 0.5f, w * 0.5f - 3.5f, t);
            Wall("ChapelWall_SE", w * 0.25f + 1.75f, -l * 0.5f, w * 0.5f - 3.5f, t);
            Wall("ChapelWall_NW", -w * 0.25f - 1f, l * 0.5f, w * 0.5f - 2f, t);
            Wall("ChapelWall_NE", w * 0.25f + 1f, l * 0.5f, w * 0.5f - 2f, t);
            ArenaKit.Box(root, "ChapelRoof", At(0f, 0f, h + 1.5f), new Vector3(w + 2f, 3f, l + 2f), new Color(0.16f, 0.15f, 0.16f),
                collider: false, art: "HauntChapelRoof");
            ArenaKit.Box(root, "BellTower", At(0f, l * 0.5f + 3.5f, 9f), new Vector3(6f, 18f, 6f), wall, art: "HauntSteeple");
            ArenaKit.Box(root, "Altar", At(0f, l * 0.5f - 4f, 0.6f), new Vector3(5f, 1.2f, 2f), Stone, art: "HauntAltar");
            for (int row = 0; row < 3; row++)
                for (int s = -1; s <= 1; s += 2)
                    ArenaKit.Box(root, "Pew", At(s * 5.5f, 2f + row * 4.5f, 0.5f), new Vector3(6f, 1f, 1.2f), Wood, art: "HauntPew");
            hidingPlaces.Add(At(-8f, 11f));
            hidingPlaces.Add(At(8f, 11f));
        }

        // East: the graveyard - crooked rows of stones and crosses, a crypt at the far end to hide behind.
        void BuildGraveyard(System.Func<float, float, float> R)
        {
            for (int row = 0; row < 7; row++)
                for (int col = 0; col < 6; col++)
                {
                    float x = 28f + col * 7f + R(-1.2f, 1.2f), z = -30f + row * 9f + R(-1.5f, 1.5f);
                    var tilt = Quaternion.Euler(R(-12f, 12f), R(-25f, 25f), R(-10f, 10f));
                    bool cross = (row * 7 + col) % 4 == 0;
                    if (cross) Solid("Cross", At(x, z, 1.1f), new Vector3(0.3f, 2.2f, 0.3f), new Vector3(1.2f, 2.2f, 0.25f), Stone, "HauntCross", tilt);
                    else ArenaKit.Box(root, "Grave", At(x, z, 0.7f), new Vector3(1f, 1.4f, 0.35f), Stone, tilt, art: "HauntGrave");
                }
            ArenaKit.Box(root, "Crypt", At(72f, 0f, 2.5f), new Vector3(10f, 5f, 8f), Stone, art: "HauntCrypt");
            ArenaKit.LongBox(root, "GraveFence_W", At(24f, 0f, 0.6f), new Vector3(0.3f, 1.2f, 66f), Rust, "HauntFence");
            ArenaKit.LongBox(root, "GraveFence_N", At(52f, 33f, 0.6f), new Vector3(56f, 1.2f, 0.3f), Rust, "HauntFence");
            ArenaKit.LongBox(root, "GraveFence_S", At(52f, -33f, 0.6f), new Vector3(56f, 1.2f, 0.3f), Rust, "HauntFence");
            hidingPlaces.Add(At(81f, 0f));
            hidingPlaces.Add(At(70f, 9f));
        }

        // West: the dead forest - bare trunks close together, a few twisted branches, scarecrows between them.
        void BuildForest(System.Func<float, float, float> R)
        {
            bool modelled = HasArt("HauntTree");
            for (int i = 0; i < 80; i++)
            {
                float x = R(-95f, -22f), z = R(-95f, 95f);
                if (Mathf.Abs(z) < 6f && x > -40f) continue; // a path into the village
                if (!Free(x, z)) continue;
                float height = R(7f, 12f);
                var trunk = ArenaKit.Cylinder(root, "Trunk", At(x, z, height * 0.5f), R(0.6f, 1f), height, DeadWood, collider: true);
                if (modelled)
                {
                    trunk.GetComponent<Renderer>().enabled = false;
                    ArtOnly("Tree", At(x, z, height * 0.5f), new Vector3(5f, height, 5f), "HauntTree", Quaternion.Euler(0f, R(0f, 360f), 0f));
                    continue;
                }
                // Plain shapes: two bare branches reaching out.
                for (int b = 0; b < 2; b++)
                {
                    float yaw = R(0f, 360f), up = R(30f, 55f), at = height * R(0.55f, 0.85f);
                    var turn = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(up, 0f, 0f);
                    ArenaKit.Box(root, "Branch", At(x, z, at) + turn * Vector3.forward * 1.3f, new Vector3(0.25f, 0.25f, 2.8f), DeadWood, turn, collider: false);
                }
            }
            for (int i = 0; i < 5; i++)
                Scarecrow(At(R(-80f, -30f), R(-80f, 80f)), R(0f, 360f));
            hidingPlaces.Add(At(-70f, -40f));
            hidingPlaces.Add(At(-60f, 55f));
        }

        void Scarecrow(Vector3 foot, float yaw)
        {
            if (ArtOnly("Scarecrow", foot + Vector3.up * 1.4f, new Vector3(1.6f, 2.8f, 0.5f), "HauntScarecrow", Quaternion.Euler(0f, yaw, 0f))) return;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            ArenaKit.Box(root, "ScarecrowPost", foot + Vector3.up * 1.3f, new Vector3(0.18f, 2.6f, 0.18f), Wood, turn, collider: false);
            ArenaKit.Box(root, "ScarecrowArms", foot + Vector3.up * 2f, new Vector3(1.6f, 0.15f, 0.15f), Wood, turn, collider: false);
            ArenaKit.Box(root, "ScarecrowBody", foot + Vector3.up * 1.7f, new Vector3(0.7f, 0.9f, 0.35f), Hay, turn, collider: false);
            ArenaKit.Box(root, "ScarecrowHead", foot + Vector3.up * 2.45f, new Vector3(0.45f, 0.45f, 0.45f), new Color(0.35f, 0.25f, 0.12f), turn, collider: false);
        }

        // South: the abandoned hamlet - sheds open on one side (a car fits inside, lights off), rusting wrecks, crates,
        // and an old well in the square.
        void BuildHamlet(System.Func<float, float, float> R)
        {
            var sheds = new[] { (-60f, -65f, 0f), (-25f, -72f, 0f), (25f, -70f, 180f), (60f, -62f, 90f), (0f, -40f, 270f) };
            foreach (var (x, z, yaw) in sheds) Shed(At(x, z), yaw);
            ArenaKit.Cylinder(root, "Well", At(0f, -62f, 0.6f), 3f, 1.2f, Stone, collider: true, art: "HauntWell");
            for (int i = 0; i < 7; i++)
            {
                float x = R(-80f, 80f), z = R(-92f, -45f);
                if (!Free(x, z)) continue;
                ArenaKit.Box(root, "Wreck", At(x, z, 0.8f), new Vector3(2f, 1.6f, 4.4f), Rust, Quaternion.Euler(R(-4f, 4f), R(0f, 360f), R(-6f, 6f)), art: "HauntWreck");
            }
            for (int i = 0; i < 10; i++)
            {
                float x = R(-85f, 85f), z = R(-90f, -30f), s = R(1.1f, 1.6f);
                if (!Free(x, z)) continue;
                ArenaKit.Box(root, "Crate", At(x, z, s * 0.5f), Vector3.one * s, Wood, Quaternion.Euler(0f, R(0f, 90f), 0f), art: "HauntCrate");
            }
        }

        // A shed, its open side toward yaw: three walls and a sagging roof over a car-sized floor.
        void Shed(Vector3 middle, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            float w = 7f, d = 8f, h = 3.6f;
            TurnedWall("ShedBack", middle + turn * new Vector3(0f, h * 0.5f, d * 0.5f), new Vector3(w, h, 0.4f), Wood, "HauntShedWall", turn);
            TurnedWall("ShedSide", middle + turn * new Vector3(-w * 0.5f, h * 0.5f, 0f), new Vector3(0.4f, h, d), Wood, "HauntShedWall", turn);
            TurnedWall("ShedSide", middle + turn * new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(0.4f, h, d), Wood, "HauntShedWall", turn);
            ArenaKit.Box(root, "ShedRoof", middle + turn * new Vector3(0f, h + 0.25f, 0f), new Vector3(w + 0.8f, 0.4f, d + 0.8f),
                new Color(0.18f, 0.12f, 0.08f), turn, collider: false, art: "HauntShedRoof");
            hidingPlaces.Add(middle + turn * new Vector3(0f, 0f, 1f));
        }

        // North: a burnt farm - broken walls of the house, a barn's ribs, hay bales.
        void BuildFarm(System.Func<float, float, float> R)
        {
            var burnt = new Color(0.14f, 0.12f, 0.11f);
            (float x, float z, float sx, float sz)[] walls =
            {
                (-30f, 55f, 18f, 0.8f), (-39f, 64f, 0.8f, 18f), (-30f, 73f, 10f, 0.8f), (-21f, 60f, 0.8f, 9f),
                (25f, 50f, 0.8f, 26f), (45f, 50f, 0.8f, 26f), (35f, 63f, 20f, 0.8f),
            };
            foreach (var (x, z, sx, sz) in walls)
            {
                float height = R(1.8f, 5f);
                ArenaKit.LongBox(root, "RuinWall", At(x, z, height * 0.5f), new Vector3(sx, height, sz), burnt, "HauntRuinWall");
            }
            for (int i = 0; i < 8; i++)
            {
                float x = R(-10f, 70f), z = R(40f, 90f);
                if (!Free(x, z)) continue;
                ArenaKit.Box(root, "Hay", At(x, z, 1f), new Vector3(3f, 2f, 3f), Hay, Quaternion.Euler(0f, R(0f, 90f), 0f), art: "HauntHay");
            }
            Scarecrow(At(0f, 70f), 180f);
            hidingPlaces.Add(At(-30f, 65f));
            hidingPlaces.Add(At(35f, 55f));
        }

        // Lamp posts along the paths, their sick light flickering and now and then dying.
        void BuildLamps()
        {
            var posts = new[] { (0f, -20f), (0f, -50f), (-20f, 0f), (-45f, 3f), (20f, 22f), (14f, -28f), (40f, -40f), (-40f, -40f), (0f, 40f), (-15f, 80f), (60f, 40f) };
            int i = 0;
            foreach (var (x, z) in posts)
            {
                Solid("LampPost", At(x, z, 2.5f), new Vector3(0.35f, 5f, 0.35f), new Vector3(1.4f, 5.2f, 1.4f), Rust, "HauntLamp");
                var go = new GameObject("LampLight");
                go.transform.SetParent(root, false);
                go.transform.position = At(x, z, 4.8f);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = LampGlow;
                light.range = 13f;
                light.shadows = LightShadows.None;
                lamps.Add((light, i++ * 3.7f, 1.6f));
            }
        }
    }
}
