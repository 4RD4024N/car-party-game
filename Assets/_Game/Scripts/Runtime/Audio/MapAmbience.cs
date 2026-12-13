using System.Collections.Generic;
using System.Threading.Tasks;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// The quiet background of the map being played on: a 2D bed of loops (wind, surf, hum...), calls now and then (gulls, creaks, birds)
    /// and a few positional loops on named things (oven, waterfall). Chosen by the map's key (<see cref="Beds"/>), made in code
    /// (<see cref="AmbienceSynth"/>) off the main thread, by the effects slider. Lives on its own from start-up; maps need nothing.
    /// </summary>
    public class MapAmbience : MonoBehaviour
    {
        enum Bed
        {
            None, Countryside, Garden, Forest, Open, Mountain, Sky, Snow, Sea, Ship, HarbourDay, HarbourNight, Pool, Jungle, Desert, Mars,
            City, CityCoast, CityRain, Rooftop, Hall, Workshop, Yard, Kitchen, Station, Electric, Volcano, Night, NightWater, Underwater, Hive,
        }

        readonly struct Layer
        {
            public readonly AmbienceLoop Kind;
            public readonly float Volume;
            public Layer(AmbienceLoop kind, float volume) { Kind = kind; Volume = volume; }
        }

        readonly struct Call
        {
            public readonly AmbienceCall Kind;
            public readonly float Volume, MinGap, MaxGap;
            public Call(AmbienceCall kind, float volume, float minGap, float maxGap) { Kind = kind; Volume = volume; MinGap = minGap; MaxGap = maxGap; }
        }

        /// <summary>A loop placed on scene objects whose name contains a word (lower case)</summary>
        readonly struct Anchor
        {
            public readonly string[] Words;
            public readonly AmbienceLoop Kind;
            public readonly float Volume, Near, Far;
            public Anchor(AmbienceLoop kind, float volume, float near, float far, params string[] words) { Kind = kind; Volume = volume; Near = near; Far = far; Words = words; }
        }

        sealed class BedDef
        {
            public Layer[] Layers = System.Array.Empty<Layer>();
            public Call[] Calls = System.Array.Empty<Call>();
            public Anchor[] Anchors = System.Array.Empty<Anchor>();
        }

        static Layer L(AmbienceLoop kind, float volume) => new(kind, volume);
        static Call C(AmbienceCall kind, float volume, float minGap, float maxGap) => new(kind, volume, minGap, maxGap);

        static readonly Anchor Waterfalls = new(AmbienceLoop.Waterfall, 0.55f, 40f, 420f, "waterfall", "clifffalls");

        // levels: loops are made at one rms, so these are what sits under the engines (the effects slider on top)
        static readonly Dictionary<Bed, BedDef> Defs = new()
        {
            [Bed.Countryside] = new() { Layers = new[] { L(AmbienceLoop.Wind, 0.3f), L(AmbienceLoop.Leaves, 0.1f) }, Calls = new[] { C(AmbienceCall.Songbird, 0.22f, 2f, 7f) } },
            [Bed.Garden] = new() { Layers = new[] { L(AmbienceLoop.Wind, 0.25f), L(AmbienceLoop.Bees, 0.08f) }, Calls = new[] { C(AmbienceCall.Songbird, 0.22f, 2f, 6f) } },
            [Bed.Forest] = new()
            {
                Layers = new[] { L(AmbienceLoop.Wind, 0.25f), L(AmbienceLoop.Leaves, 0.22f) },
                Calls = new[] { C(AmbienceCall.Songbird, 0.25f, 1.5f, 5f), C(AmbienceCall.Creak, 0.08f, 12f, 30f) }, Anchors = new[] { Waterfalls },
            },
            [Bed.Open] = new() { Layers = new[] { L(AmbienceLoop.Wind, 0.4f) }, Calls = new[] { C(AmbienceCall.Songbird, 0.1f, 8f, 20f), C(AmbienceCall.Hawk, 0.1f, 25f, 60f) } },
            [Bed.Mountain] = new() { Layers = new[] { L(AmbienceLoop.WindStrong, 0.4f) }, Calls = new[] { C(AmbienceCall.Hawk, 0.16f, 15f, 40f) } },
            [Bed.Sky] = new() { Layers = new[] { L(AmbienceLoop.WindStrong, 0.45f) } },
            [Bed.Snow] = new() { Layers = new[] { L(AmbienceLoop.WindStrong, 0.3f), L(AmbienceLoop.Wind, 0.15f) }, Calls = new[] { C(AmbienceCall.Crow, 0.06f, 30f, 70f) } },
            [Bed.Sea] = new() { Layers = new[] { L(AmbienceLoop.Surf, 0.4f), L(AmbienceLoop.Wind, 0.2f) }, Calls = new[] { C(AmbienceCall.Gull, 0.2f, 4f, 12f) } },
            [Bed.Ship] = new()
            {
                Layers = new[] { L(AmbienceLoop.Surf, 0.32f), L(AmbienceLoop.Wind, 0.25f) },
                Calls = new[] { C(AmbienceCall.Creak, 0.28f, 2f, 6f), C(AmbienceCall.Gull, 0.16f, 6f, 15f), C(AmbienceCall.Bell, 0.07f, 30f, 60f) },
            },
            [Bed.HarbourDay] = new()
            {
                Layers = new[] { L(AmbienceLoop.Lapping, 0.35f), L(AmbienceLoop.Wind, 0.18f) },
                Calls = new[] { C(AmbienceCall.Gull, 0.18f, 5f, 12f), C(AmbienceCall.Bell, 0.07f, 25f, 50f), C(AmbienceCall.Horn, 0.08f, 45f, 90f) },
            },
            [Bed.HarbourNight] = new()
            {
                Layers = new[] { L(AmbienceLoop.Lapping, 0.35f), L(AmbienceLoop.Wind, 0.12f), L(AmbienceLoop.Crickets, 0.05f) },
                Calls = new[] { C(AmbienceCall.Bell, 0.09f, 20f, 40f), C(AmbienceCall.Horn, 0.08f, 40f, 80f), C(AmbienceCall.Gull, 0.05f, 20f, 40f) },
            },
            [Bed.Pool] = new() { Layers = new[] { L(AmbienceLoop.Lapping, 0.28f), L(AmbienceLoop.Wind, 0.18f) }, Calls = new[] { C(AmbienceCall.Songbird, 0.12f, 6f, 15f) } },
            [Bed.Jungle] = new()
            {
                Layers = new[] { L(AmbienceLoop.Cicadas, 0.12f), L(AmbienceLoop.Leaves, 0.12f), L(AmbienceLoop.Wind, 0.1f) },
                Calls = new[] { C(AmbienceCall.JungleBird, 0.22f, 2f, 6f), C(AmbienceCall.Songbird, 0.1f, 5f, 12f) }, Anchors = new[] { Waterfalls },
            },
            [Bed.Desert] = new() { Layers = new[] { L(AmbienceLoop.Wind, 0.4f), L(AmbienceLoop.Cicadas, 0.04f) }, Calls = new[] { C(AmbienceCall.Hawk, 0.1f, 20f, 50f), C(AmbienceCall.Crow, 0.07f, 25f, 60f) } },
            [Bed.Mars] = new()
            {
                Layers = new[] { L(AmbienceLoop.Wind, 0.3f), L(AmbienceLoop.StationDrone, 0.12f) },
                Calls = new[] { C(AmbienceCall.Clank, 0.05f, 20f, 40f), C(AmbienceCall.VentHiss, 0.05f, 15f, 35f) },
            },
            [Bed.City] = new() { Layers = new[] { L(AmbienceLoop.Traffic, 0.4f), L(AmbienceLoop.Wind, 0.1f) }, Calls = new[] { C(AmbienceCall.Songbird, 0.05f, 10f, 25f), C(AmbienceCall.Clank, 0.04f, 20f, 45f) } },
            [Bed.CityCoast] = new() { Layers = new[] { L(AmbienceLoop.Traffic, 0.35f), L(AmbienceLoop.Wind, 0.14f) }, Calls = new[] { C(AmbienceCall.Gull, 0.13f, 8f, 20f) } },
            [Bed.CityRain] = new() { Layers = new[] { L(AmbienceLoop.Rain, 0.35f), L(AmbienceLoop.Traffic, 0.2f) }, Calls = new[] { C(AmbienceCall.Thunder, 0.14f, 35f, 80f) } },
            [Bed.Rooftop] = new() { Layers = new[] { L(AmbienceLoop.WindStrong, 0.4f), L(AmbienceLoop.Traffic, 0.12f) } },
            [Bed.Hall] = new() { Layers = new[] { L(AmbienceLoop.RoomTone, 0.3f), L(AmbienceLoop.Vent, 0.06f) }, Calls = new[] { C(AmbienceCall.Clank, 0.05f, 15f, 40f) } },
            [Bed.Workshop] = new()
            {
                Layers = new[] { L(AmbienceLoop.RoomTone, 0.3f), L(AmbienceLoop.Hum, 0.04f) },
                Calls = new[] { C(AmbienceCall.Clank, 0.1f, 6f, 18f), C(AmbienceCall.VentHiss, 0.05f, 20f, 40f) },
            },
            [Bed.Yard] = new() { Layers = new[] { L(AmbienceLoop.Wind, 0.32f) }, Calls = new[] { C(AmbienceCall.Clank, 0.1f, 8f, 20f), C(AmbienceCall.Crow, 0.06f, 20f, 50f) } },
            [Bed.Kitchen] = new()
            {
                Layers = new[] { L(AmbienceLoop.RoomTone, 0.26f), L(AmbienceLoop.FridgeBuzz, 0.03f) },
                Calls = new[] { C(AmbienceCall.Drip, 0.05f, 20f, 50f) },
                Anchors = new[]
                {
                    new Anchor(AmbienceLoop.OvenHum, 0.5f, 40f, 360f, "=oven"),
                    new Anchor(AmbienceLoop.FridgeBuzz, 0.35f, 40f, 420f, "=fridge"),
                },
            },
            [Bed.Station] = new()
            {
                Layers = new[] { L(AmbienceLoop.StationDrone, 0.3f), L(AmbienceLoop.Vent, 0.15f) },
                Calls = new[] { C(AmbienceCall.VentHiss, 0.1f, 8f, 20f), C(AmbienceCall.Clank, 0.07f, 10f, 30f), C(AmbienceCall.Bleep, 0.04f, 15f, 35f) },
            },
            [Bed.Electric] = new() { Layers = new[] { L(AmbienceLoop.Hum, 0.25f) }, Calls = new[] { C(AmbienceCall.Bleep, 0.07f, 6f, 15f) } },
            [Bed.Volcano] = new() { Layers = new[] { L(AmbienceLoop.Lava, 0.4f), L(AmbienceLoop.Wind, 0.18f) }, Calls = new[] { C(AmbienceCall.Grumble, 0.22f, 15f, 35f) } },
            [Bed.Night] = new() { Layers = new[] { L(AmbienceLoop.Crickets, 0.2f), L(AmbienceLoop.Wind, 0.1f) }, Calls = new[] { C(AmbienceCall.Owl, 0.18f, 12f, 30f) } },
            [Bed.NightWater] = new()
            {
                Layers = new[] { L(AmbienceLoop.Crickets, 0.16f), L(AmbienceLoop.Lapping, 0.26f) },
                Calls = new[] { C(AmbienceCall.Owl, 0.14f, 15f, 35f), C(AmbienceCall.Drip, 0.08f, 6f, 15f) },
            },
            [Bed.Underwater] = new() { Layers = new[] { L(AmbienceLoop.Underwater, 0.4f) }, Calls = new[] { C(AmbienceCall.Bubbles, 0.18f, 4f, 10f) } },
            [Bed.Hive] = new() { Layers = new[] { L(AmbienceLoop.Bees, 0.25f), L(AmbienceLoop.Wind, 0.08f) }, Calls = new[] { C(AmbienceCall.Songbird, 0.07f, 10f, 25f) } },
        };

        // map key (a scene's name, or the map name key of an arena built in code, or "lobby") to its bed; maps with a bed of their own
        // (the drift port's surf and gulls, the bayou's frogs) and the disco's music are left out
        static readonly Dictionary<string, Bed> Beds = new()
        {
            ["lobby"] = Bed.Countryside,
            ["Map_Race_Meadow"] = Bed.Countryside, ["Map_Race_Valley"] = Bed.Countryside, ["Map_Race_Summit"] = Bed.Mountain, ["Map_Race_Marina"] = Bed.HarbourNight,
            ["Map_Combat_Gen_Summit"] = Bed.Mountain, ["Map_Combat_Gen_Meadow"] = Bed.Countryside, ["Map_Combat_Gen_Military"] = Bed.Open,
            ["Map_Combat_Gen_Jungle"] = Bed.Jungle,
            ["Map_Hill_01"] = Bed.Hall, ["Map_Hill_02"] = Bed.Kitchen, ["Map_Hill_03"] = Bed.Open, ["Map_Hill_04"] = Bed.Sea,
            ["Map_Parking"] = Bed.City, ["Map_Park_Cinema"] = Bed.Night, ["Map_Park_03"] = Bed.Hall, ["Map_Park_Stop"] = Bed.City,
            ["Map_Park_Ferry"] = Bed.HarbourDay, ["Map_Park_Airport"] = Bed.City, ["Map_Park_Ski"] = Bed.Snow, ["Map_Park_Fair"] = Bed.Countryside,
            ["Map_Drift_Canyon"] = Bed.Desert, ["Map_Drift_Pass"] = Bed.Forest, ["Map_Drift_Airfield"] = Bed.Open,
            ["Map_Paint_Factory"] = Bed.Workshop, ["Map_Paint_IceLake"] = Bed.Snow, ["Map_Paint_Tulip"] = Bed.Garden, ["Map_Paint_Graffiti"] = Bed.City,
            ["Map_Football"] = Bed.Open, ["Map_Football_Beach"] = Bed.Sea, ["Map_Football_Street"] = Bed.City, ["Map_Football_Volcano"] = Bed.Volcano,
            ["Map_Football_Fjord"] = Bed.Snow,
            ["Map_Ctf_Golf"] = Bed.Countryside, ["Map_Ctf_Forest"] = Bed.Forest, ["Map_Ctf_Mars"] = Bed.Mars, ["Map_Ctf_Pirate"] = Bed.Sea,
            ["Map_City"] = Bed.CityCoast, ["Map_Cops_Capp"] = Bed.Desert, ["Map_Cops_West"] = Bed.Desert, ["Map_Cops_Prison"] = Bed.Sea,
            ["Map_Sumo_01_dohyo"] = Bed.Open, ["Map_Sumo_02_hexagon"] = Bed.Open, ["Map_Sumo_03_cross"] = Bed.Open, ["Map_Sumo_Pinball"] = Bed.Electric,
            ["Map_Sumo_Roof"] = Bed.Rooftop, ["Map_Sumo_Station"] = Bed.Station, ["Map_Sumo_05_tiers"] = Bed.Open, ["Map_Sumo_06_market"] = Bed.HarbourDay,
            ["Map_Sumo_06_islands"] = Bed.Sea,
            ["Map_Dyno"] = Bed.Workshop, ["Map_Bomb_Fisekhane"] = Bed.Open,
            ["map.stunt.0"] = Bed.Sky, ["map.stunt.1"] = Bed.Pool, ["map.stunt.2"] = Bed.City, ["map.stunt.3"] = Bed.Open, ["map.stunt.4"] = Bed.Garden,
            ["map.stunt.5"] = Bed.Sky,
            ["map.mine.0"] = Bed.Open, ["map.mine.1"] = Bed.Electric, ["map.mine.2"] = Bed.Desert, ["map.mine.3"] = Bed.Desert,
            ["map.redlight.0"] = Bed.Countryside, ["map.redlight.1"] = Bed.Garden, ["map.redlight.2"] = Bed.City, ["map.redlight.3"] = Bed.Hall,
            ["map.maze.0"] = Bed.Countryside, ["map.maze.1"] = Bed.Countryside, ["map.maze.2"] = Bed.Jungle, ["map.maze.3"] = Bed.Hall,
            ["map.derby.0"] = Bed.Open, ["map.derby.1"] = Bed.Countryside, ["map.derby.2"] = Bed.Desert, ["map.derby.3"] = Bed.City,
            ["map.king.0"] = Bed.Countryside, ["map.king.1"] = Bed.Desert, ["map.king.2"] = Bed.Hall, ["map.king.3"] = Bed.Underwater,
            ["map.night.0"] = Bed.Night, ["map.night.1"] = Bed.Night, ["map.night.2"] = Bed.Night, ["map.night.3"] = Bed.NightWater,
            ["map.traffic.0"] = Bed.City, ["map.traffic.1"] = Bed.CityCoast, ["map.traffic.2"] = Bed.City, ["map.traffic.3"] = Bed.CityRain,
            ["map.spleef.0"] = Bed.Ship, ["map.spleef.1"] = Bed.Station, ["map.spleef.2"] = Bed.Kitchen, ["map.spleef.3"] = Bed.Jungle,
            ["map.number.0"] = Bed.Hall, ["map.number.3"] = Bed.Hive,
            ["map.tron.0"] = Bed.Electric, ["map.tron.1"] = Bed.CityRain, ["map.tron.2"] = Bed.Volcano, ["map.tron.3"] = Bed.Station,
            ["map.bomb.0"] = Bed.Workshop, ["map.bomb.1"] = Bed.Yard, ["map.bomb.2"] = Bed.Desert, ["map.bomb.3"] = Bed.Hall,
            ["map.dyno.0"] = Bed.Workshop, ["map.dyno.1"] = Bed.Workshop, ["map.dyno.2"] = Bed.Workshop, ["map.dyno.3"] = Bed.Workshop,
        };

        const int CallTakes = 3;
        const float FadeIn = 2.5f, FadeOut = 0.8f;
        // under the engines (64), the tyres (150) and roll (160): the bed before the calls and spot loops
        const int BedPriority = 170, SpotPriority = 190, CallPriority = 210;

        static MapAmbience instance;

        readonly List<AudioSource> beds = new();
        readonly AudioSource[] callSources = new AudioSource[2];
        int nextCall;
        readonly List<(AudioSource source, float volume)> spots = new();
        float[] callDue = System.Array.Empty<float>();

        // what plays (key and bed), what is wanted, fade 0..1
        string playingKey;
        BedDef playing;
        float fade;
        Task<Built> building;
        string buildingKey;
        BedDef buildingDef;
        float scanAt = -1f;
        float effects = 1f;

        // generated clips by loop and call kind, kept while in use
        readonly Dictionary<AmbienceLoop, AudioClip> loopClips = new();
        readonly Dictionary<AmbienceCall, AudioClip[]> callClips = new();

        sealed class Built
        {
            public readonly Dictionary<AmbienceLoop, float[]> Loops = new();
            public readonly Dictionary<AmbienceCall, float[][]> Calls = new();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance) return;
            var go = new GameObject("MapAmbience");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MapAmbience>();
        }

        void Awake()
        {
            for (int i = 0; i < callSources.Length; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.priority = CallPriority;
                callSources[i] = source;
            }
            effects = GameSettings.EffectsVolume;
            GameSettings.Changed += OnSettingsChanged;
        }

        void OnDestroy()
        {
            GameSettings.Changed -= OnSettingsChanged;
            if (instance == this) instance = null;
        }

        void OnSettingsChanged() => effects = GameSettings.EffectsVolume;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            string want = WantedKey();
            var wantDef = want != null && Beds.TryGetValue(want, out var bed) && Defs.TryGetValue(bed, out var def) ? def : null;
            if (wantDef == null) want = null;

            if (want != playingKey)
            {
                // fade the old map out, then start the new one's build
                fade = Mathf.MoveTowards(fade, 0f, dt / FadeOut);
                if (fade <= 0f)
                {
                    StopAll();
                    playingKey = want;
                    playing = null;
                    if (want != null && buildingKey != want) StartBuild(want, wantDef);
                }
            }
            if (playing == null && building != null && building.IsCompleted && buildingKey == playingKey) FinishBuild();
            if (playing != null) fade = Mathf.MoveTowards(fade, want == playingKey ? 1f : 0f, dt / (want == playingKey ? FadeIn : FadeOut));
            if (playing == null) return;

            if (scanAt >= 0f && Time.unscaledTime >= scanAt)
            {
                scanAt = -1f;
                PlaceSpots(playing);
                Debug.Log($"[CarParty] Ambience: {Beds[playingKey]} for {playingKey} ({playing.Layers.Length} loops, {playing.Calls.Length} calls, {spots.Count} spot loops)");
            }

            float level = fade * effects;
            // sources past this bed's layers were stopped with the last map
            for (int i = 0; i < beds.Count && i < playing.Layers.Length; i++)
                if (beds[i]) beds[i].volume = playing.Layers[i].Volume * level;
            for (int i = spots.Count - 1; i >= 0; i--)
            {
                if (!spots[i].source)
                {
                    spots.RemoveAt(i);
                    continue;
                }
                spots[i].source.volume = spots[i].volume * level;
            }
            Calls(level);
        }

        // the map shown now: null while loading or with no map
        static string WantedKey()
        {
            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned) return null;
            var state = gm.State;
            if (state == GameState.Loading) return null;
            if (state == GameState.Lobby) return gm.LobbyLoading ? null : "lobby";
            var mode = gm.Mode;
            if (!mode) return null;
            string key = mode.MapKey;
            if (string.IsNullOrEmpty(key)) return null;
            if (!key.StartsWith("code:"))
                return UnityEngine.SceneManagement.SceneManager.GetSceneByName(key).isLoaded ? key : null;
            if (!mode.MapShown) return null;
            // "code:Mode#2~seed": the arena's number, named as the room's map list names it
            int hash = key.IndexOf('#'), layout = 0;
            if (hash >= 0)
            {
                int end = key.IndexOf('~', hash);
                int.TryParse(end < 0 ? key.Substring(hash + 1) : key.Substring(hash + 1, end - hash - 1), out layout);
            }
            return mode.MapOptionKey(layout);
        }

        void StartBuild(string key, BedDef def)
        {
            var loops = new List<AmbienceLoop>();
            foreach (var layer in def.Layers) loops.Add(layer.Kind);
            foreach (var anchor in def.Anchors) loops.Add(anchor.Kind);
            var calls = new List<AmbienceCall>();
            foreach (var call in def.Calls) calls.Add(call.Kind);
            // free what the last map used and this one does not
            Free(loops, calls);
            loops.RemoveAll(loopClips.ContainsKey);
            calls.RemoveAll(callClips.ContainsKey);
            int seed = key.GetHashCode();
            buildingKey = key;
            buildingDef = def;
            building = Task.Run(() =>
            {
                var built = new Built();
                foreach (var kind in loops)
                    if (!built.Loops.ContainsKey(kind)) built.Loops[kind] = AmbienceSynth.Loop(kind, seed ^ ((int)kind * 7919));
                foreach (var kind in calls)
                {
                    if (built.Calls.ContainsKey(kind)) continue;
                    var takes = new float[CallTakes][];
                    for (int t = 0; t < CallTakes; t++) takes[t] = AmbienceSynth.Call(kind, (int)kind * 101 + t * 7 + 3);
                    built.Calls[kind] = takes;
                }
                return built;
            });
        }

        void FinishBuild()
        {
            var task = building;
            building = null;
            buildingKey = null;
            if (task.IsFaulted)
            {
                // stays quiet on this map (playingKey kept, so it is not built again and again)
                Debug.LogWarning($"[CarParty] Ambience for {playingKey} failed: {task.Exception?.GetBaseException().Message}");
                return;
            }
            var built = task.Result;
            foreach (var pair in built.Loops) loopClips[pair.Key] = Clip("Ambience_" + pair.Key, pair.Value);
            foreach (var pair in built.Calls)
            {
                var clips = new AudioClip[pair.Value.Length];
                for (int t = 0; t < clips.Length; t++) clips[t] = Clip($"Ambience_{pair.Key}_{t + 1}", pair.Value[t]);
                callClips[pair.Key] = clips;
            }

            playing = buildingDef;
            buildingDef = null;
            fade = 0f;
            for (int i = 0; i < playing.Layers.Length; i++)
            {
                var source = BedSource(i);
                source.clip = loopClips[playing.Layers[i].Kind];
                source.volume = 0f;
                source.timeSamples = Random.Range(0, source.clip.samples);
                source.Play();
            }
            callDue = new float[playing.Calls.Length];
            for (int i = 0; i < callDue.Length; i++) callDue[i] = Time.unscaledTime + Random.Range(1f, playing.Calls[i].MaxGap);
            // arenas built in code are up by now; scene maps too
            scanAt = Time.unscaledTime + 1f;
        }

        AudioSource BedSource(int i)
        {
            while (beds.Count <= i)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                source.priority = BedPriority;
                beds.Add(source);
            }
            return beds[i];
        }

        void Calls(float level)
        {
            if (fade < 0.5f) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < callDue.Length; i++)
            {
                if (now < callDue[i]) continue;
                var call = playing.Calls[i];
                callDue[i] = now + Random.Range(call.MinGap, call.MaxGap);
                if (!callClips.TryGetValue(call.Kind, out var takes) || takes.Length == 0) continue;
                var source = callSources[nextCall];
                nextCall = (nextCall + 1) % callSources.Length;
                source.panStereo = Random.Range(-0.75f, 0.75f);
                source.pitch = Random.Range(0.93f, 1.07f);
                source.PlayOneShot(takes[Random.Range(0, takes.Length)], call.Volume * Random.Range(0.45f, 1f) * level);
            }
        }

        // a positional loop on each named thing of the map (at most two a kind), parented so it goes with the map
        void PlaceSpots(BedDef def)
        {
            if (def.Anchors.Length == 0) return;
            var all = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            foreach (var anchor in def.Anchors)
            {
                if (!loopClips.TryGetValue(anchor.Kind, out var clip)) continue;
                var found = new List<Transform>();
                foreach (var t in all)
                {
                    if (found.Count >= 2) break;
                    if (!t || !Named(t.name, anchor.Words)) continue;
                    bool inside = false;
                    foreach (var f in found) inside |= t.IsChildOf(f) || f.IsChildOf(t);
                    if (inside) continue;
                    found.Add(t);
                }
                foreach (var t in found)
                {
                    var go = new GameObject("AmbienceSpot_" + anchor.Kind);
                    go.transform.SetParent(t, false);
                    var source = go.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.loop = true;
                    source.clip = clip;
                    source.spatialBlend = 1f;
                    source.rolloffMode = AudioRolloffMode.Linear;
                    source.minDistance = anchor.Near;
                    source.maxDistance = anchor.Far;
                    source.dopplerLevel = 0f;
                    source.priority = SpotPriority;
                    source.volume = 0f;
                    source.timeSamples = Random.Range(0, clip.samples);
                    source.Play();
                    spots.Add((source, anchor.Volume));
                }
            }
        }

        // "=word" matches the whole name, "word" any part of it (case aside)
        static bool Named(string name, string[] words)
        {
            foreach (var word in words)
            {
                if (word[0] == '=')
                {
                    if (name.Length == word.Length - 1
                        && string.Compare(name, 0, word, 1, name.Length, System.StringComparison.OrdinalIgnoreCase) == 0) return true;
                }
                else if (name.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        void StopAll()
        {
            foreach (var source in beds)
                if (source)
                {
                    source.Stop();
                    source.clip = null;
                }
            foreach (var source in callSources)
                if (source) source.Stop();
            foreach (var (source, _) in spots)
                if (source) Destroy(source.gameObject);
            spots.Clear();
            callDue = System.Array.Empty<float>();
            scanAt = -1f;
        }

        void Free(List<AmbienceLoop> keepLoops, List<AmbienceCall> keepCalls)
        {
            var dropLoops = new List<AmbienceLoop>();
            foreach (var pair in loopClips)
                if (!keepLoops.Contains(pair.Key)) dropLoops.Add(pair.Key);
            foreach (var kind in dropLoops)
            {
                Destroy(loopClips[kind]);
                loopClips.Remove(kind);
            }
            var dropCalls = new List<AmbienceCall>();
            foreach (var pair in callClips)
                if (!keepCalls.Contains(pair.Key)) dropCalls.Add(pair.Key);
            foreach (var kind in dropCalls)
            {
                foreach (var clip in callClips[kind]) Destroy(clip);
                callClips.Remove(kind);
            }
        }

        static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, AmbienceSynth.Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return clip;
        }
    }
}
