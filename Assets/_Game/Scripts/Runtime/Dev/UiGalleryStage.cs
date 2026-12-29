#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Localization;
using CarParty.Modes;
using CarParty.Modes.Hud;
using CarParty.Networking;
using CarParty.Players;
using CarParty.UI;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace CarParty.Dev
{
    /// <summary>
    /// Editor only: the game's own interface built off screen with made-up players and drawn into a texture, without entering
    /// play mode. The objects are hidden, inactive but for the panel, and never saved; every static it borrows is put back on Dispose.
    /// </summary>
    public sealed class UiGalleryStage : IDisposable
    {
        public struct Options
        {
            public int Width, Height, Players;
            public string Language;
            public bool LongNames, Host;
            public Color Background;
        }

        const string PanelPath = "Assets/_Game/UI/CarPartyPanel.asset", CarPath = "Assets/_Game/Prefabs/Cars/Car.prefab", StylePath = "Assets/_Game/UI/CarParty.uss";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        static readonly string[] ShortNames = { "Vites", "Baran", "Egzoz", "Debriyaj", "Kriko", "Rampa", "Buji", "Turbo" };
        static readonly string[] LongNames =
        {
            "Şanzıman_Dağıtan_61", "ÇokUzunİsimliOyuncu", "WWWWWWWWWWWWWWWW", "Gümüşhaneli Ğ. Şoför", "Kırmızı Işık Tanımaz", "MMMMMMMMMMMMMMMMMM",
            "Yokuş Aşağı Frensiz", "Direksiyon_Sallayan",
        };

        readonly List<Object> made = new();
        readonly List<(FieldInfo field, object value)> borrowed = new();
        readonly List<NetworkPlayer> players = new();
        readonly string languageBefore;
        readonly GameMode[] realModes;
        readonly GameMode[] hudModes;
        GameManager gm;
        SessionManager session;
        GameUI ui;
        PanelSettings panelSettings;
        // the 3D garage stands in a scene of its own, with its own light: the open scene is neither seen nor touched
        Scene world;
        Camera camera;
        MenuGarage garage;
        CarVisuals car;
        RenderTexture cube;
        static MethodInfo update, repaint, render;

        public RenderTexture Texture { get; private set; }
        public VisualElement Root { get; private set; }

        public UiGalleryStage(Options options)
        {
            languageBefore = Loc.Language;
            try
            {
                // whatever subscribes while the interface is built is dropped again with it
                Borrow(typeof(Loc), "Changed");
                Borrow(typeof(Loc), "ActionText");
                Borrow(typeof(HudEvents), "Raised");
                Borrow(typeof(GameManager), "ChaosScored");
                Borrow(typeof(GameManager), "<Instance>k__BackingField");
                Borrow(typeof(SessionManager), "<Instance>k__BackingField");
                Borrow(typeof(NetworkPlayer), "<Local>k__BackingField");
                Borrow(typeof(Progression), "<MatchStartXp>k__BackingField");
                foreach (var (type, field) in new[]
                         {
                             (typeof(Progression), "Changed"), (typeof(PlayerStats), "Changed"), (typeof(Achievements), "Earned"),
                             (typeof(Achievements), "hooked"), (typeof(Achievements), "modeKeys"), (typeof(GameUI), "<DeviceRoot>k__BackingField"),
                         })
                    Borrow(type, field);
                ProfilePrefs.Trying = true;
                Loc.ActionText = InputGlyphs.Label;
                Loc.SetLanguage(options.Language, save: false);

                realModes = FindModes();
                var mode = Hidden("UiGallery Mode").AddComponent<UiGalleryMode>();
                HudMode = mode;
                hudModes = new GameMode[] { mode };
                MakeSession(options.Host);
                MakePlayers(options);
                MakePanel(options);
                ui.GalleryBuild(Root, UnityEditor.AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public UiGalleryMode HudMode { get; }
        public GameManager Game => gm;
        public SessionManager Session => session;
        public IReadOnlyList<GameMode> RealModes => realModes;

        public void Show(string screen, int variant) => ui.GalleryShow(this, screen, variant);

        /// <summary>The 3D garage is up: drawing costs a real frame, so not on every editor update.</summary>
        public bool HasWorld => world.IsValid();

        /// <summary>Per editor update while the picture is on screen.</summary>
        public void Tick(float delta)
        {
            UiClock.EditorDelta = Mathf.Clamp(delta, 0.001f, 0.1f);
            if (!HasWorld)
            {
                ui.GalleryTick();
                Draw(Root.panel);
                return;
            }
            InWorld(() =>
            {
                ui.GalleryTick();
                Draw(ui.GalleryDevice);
                if (!cube && garage) TakeReflections();
                var active = RenderTexture.active;
                camera.Render();
                RenderTexture.active = active;
            });
            Draw(Root.panel);
        }

        // the editor's player loop sleeps in the background and skips panels nobody looks at, so they are driven by hand
        static void Draw(IPanel panel)
        {
            if (panel == null) return;
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            update ??= panel.GetType().GetMethod("Update", all, null, Type.EmptyTypes, null);
            var utility = repaint == null ? typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility") : null;
            repaint ??= utility?.GetMethod("RepaintPanel", all);
            render ??= utility?.GetMethod("RenderPanel", all);
            if (update == null || repaint == null || render == null)
                throw new MissingMethodException("This Unity version draws panels another way: UiGalleryStage.Draw needs the new calls.");
            var active = RenderTexture.active;
            update.Invoke(panel, null);
            repaint.Invoke(null, new object[] { panel });
            render.Invoke(null, new object[] { panel, true });
            RenderTexture.active = active;
        }

        // ---- the garage ----

        void InWorld(Action act)
        {
            UnityEditor.Unsupported.SetOverrideLightingSettings(world);
            try { act(); }
            finally { UnityEditor.Unsupported.RestoreOverrideLightingSettings(); }
        }

        /// <summary>The menu's garage with the player's car, drawn behind the interface. No player is about, as on the title.</summary>
        internal (MenuGarage garage, Camera camera, CarVisuals car) MakeGarage()
        {
            SetStatic(typeof(NetworkPlayer), "<Local>k__BackingField", null);
            world = EditorSceneManager.NewPreviewScene();
            InWorld(() =>
            {
                garage = MenuGarage.Create();
                SceneManager.MoveGameObjectToScene(garage.gameObject, world);

                var body = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(CarPath));
                SceneManager.MoveGameObjectToScene(body, world);
                car = body.GetComponent<CarVisuals>();
                car.DressInEditor = true;
                // Awake does not run here; putting it on the lift asks for this
                SetField(body.GetComponent<CarController>(), "rb", body.GetComponent<Rigidbody>());

                camera = MakeCamera(120f, new Color(0.02f, 0.025f, 0.035f));
                MakeGrading();
            });
            panelSettings.clearColor = false;
            return (garage, camera, car);
        }

        /// <summary>The match-end ceremony behind the interface, everyone landed.</summary>
        internal Camera MakePodium()
        {
            world = EditorSceneManager.NewPreviewScene();
            InWorld(() =>
            {
                camera = MakeCamera(400f, new Color(0.36f, 0.6f, 0.86f));
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.64f);
                var sun = new GameObject("Sun").AddComponent<Light>();
                SceneManager.MoveGameObjectToScene(sun.gameObject, world);
                sun.type = LightType.Directional;
                sun.intensity = 1.1f;
                sun.transform.rotation = Quaternion.Euler(48f, -28f, 0f);
                var host = new GameObject("Ceremony");
                SceneManager.MoveGameObjectToScene(host, world);
                var podium = host.AddComponent<PodiumStage>();
                podium.Preview(gm, UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(CarPath).GetComponent<CarVisuals>().Library, world, camera, 12f);
                made.AddRange(podium.PreviewMade);
                MakeGrading();
            });
            panelSettings.clearColor = false;
            return camera;
        }

        Camera MakeCamera(float far, Color back)
        {
            var eye = new GameObject("Camera");
            SceneManager.MoveGameObjectToScene(eye, world);
            var made = eye.AddComponent<Camera>();
            made.scene = world;
            made.enabled = false;
            made.targetTexture = Texture;
            made.clearFlags = CameraClearFlags.SolidColor;
            made.backgroundColor = back;
            made.farClipPlane = far;
            made.allowHDR = true;
            var extra = eye.AddComponent<UniversalAdditionalCameraData>();
            extra.renderPostProcessing = true;
            extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            extra.volumeLayerMask = ~0;
            return made;
        }

        // the game's grade (Fx.ModeGrading), as a volume only this scene's camera sees
        void MakeGrading()
        {
            var go = new GameObject("Grading");
            SceneManager.MoveGameObjectToScene(go, world);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.HideAndDontSave;
            made.Add(profile);
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var colour = profile.Add<ColorAdjustments>();
            colour.postExposure.Override(PartyAtmosphere.BaseExposure);
            colour.contrast.Override(PartyAtmosphere.BaseContrast);
            colour.saturation.Override(PartyAtmosphere.BaseSaturation);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(PartyAtmosphere.BloomThreshold);
            bloom.intensity.Override(PartyAtmosphere.BloomIntensity);
            bloom.scatter.Override(PartyAtmosphere.BloomScatter);
            bloom.clamp.Override(PartyAtmosphere.BloomClamp);
            profile.Add<Vignette>().intensity.Override(PartyAtmosphere.BaseVignette);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1000f;
            volume.sharedProfile = profile;
        }

        void TakeReflections()
        {
            cube = new RenderTexture(128, 128, 16, RenderTextureFormat.DefaultHDR)
            {
                dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false, hideFlags = HideFlags.HideAndDontSave, name = "UiGallery Reflections",
            };
            made.Add(cube);
            garage.GalleryReflections(camera, cube);
            camera.targetTexture = Texture;
        }

        public void Hover(Vector2 at) => ui.GalleryHover(at);

        /// <summary>A click at a point of the picture; returns a line for the window when nothing can happen there.</summary>
        public string Press(Vector2 at)
        {
            string said = null;
            if (HasWorld) InWorld(() => said = ui.GalleryPress(at));
            else said = ui.GalleryPress(at);
            return said;
        }

        public void Turn(Vector2 by) => ui.GalleryTurn(by);

        public void Back()
        {
            if (HasWorld) InWorld(ui.GalleryBack);
        }

        /// <summary>Turns the list under a point of the picture (panel pixels).</summary>
        public void Scroll(Vector2 at, float delta) => ui.GalleryScrollAt(at, delta);

        /// <summary>The round the interface sees: its state, the seconds left in it, and which mode (null: the made-up one).</summary>
        public void Round(GameState state, float left, GameMode mode = null)
        {
            var modes = mode ? realModes : hudModes;
            SetField(gm, "modes", modes);
            SetVar(gm, "currentMode", mode ? Array.IndexOf(realModes, mode) : 0);
            SetVar(gm, "state", state);
            // the hidden network has no clock: its time stays 0, so an end is the time left
            SetVar(gm, "stateEndsAt", (double)left);
            SetVar(gm, "roundEndsAt", (double)left);
            SetVar(gm, "roundNumber", 3);
        }

        public void UseRealModes()
        {
            SetField(gm, "modes", realModes);
            // a handful picked, as in a real room
            int mask = 0;
            for (int i = 0; i < realModes.Length && i < 31; i++)
                if (i % 3 == 0) mask |= 1 << i;
            SetVar(gm, "modeMask", mask);
        }

        public GameMode RealMode(string typeName) => realModes.FirstOrDefault(m => m.GetType().Name == typeName) ?? realModes.FirstOrDefault();

        public void Scores(bool before)
        {
            for (int i = 0; i < players.Count; i++)
            {
                int score = Mathf.Max(0, 8 - i * 2 + (i == 2 ? 1 : 0));
                SetVar(players[i], "score", before ? score : score + (i == 0 ? 1 : i == 1 ? 3 : i == 2 ? 2 : 0));
            }
        }

        public void Mutator(RoundMutator twist) => SetVar(gm, "mutator", twist);

        public void Vote(RoundVote vote) => SetVar(gm, "vote", vote);

        public void RoundWinner(NetworkPlayer winner)
        {
            var list = (NetworkList<ulong>)FieldOf(typeof(GameManager), "roundWinnerIds").GetValue(gm);
            Quietly(() =>
            {
                list.Clear();
                list.Add(winner.NetworkObjectId);
            });
        }

        public void MatchOver(bool withXp)
        {
            Progression.MatchGains.Clear();
            SetStatic(typeof(Progression), "<MatchStartXp>k__BackingField", Progression.Xp - 240);
            if (withXp) Progression.MatchGains.AddRange(new[] { ("Maç bitti", 100), ("Tur galibiyeti", 80), ("Keskin Nişancı", 60) });
            var log = (NetworkList<FixedString128Bytes>)FieldOf(typeof(GameManager), "matchLog").GetValue(gm);
            var best = players.OrderByDescending(p => p.Score).First();
            SetVar(gm, "matchWinnerId", best.NetworkObjectId);
            Quietly(() =>
            {
                log.Clear();
                log.Add($"W{players[0].NetworkObjectId}");
                log.Add($"W{players[1].NetworkObjectId}");
                log.Add($"W{players[1].NetworkObjectId}");
                log.Add($"Afeat.race.gates\t{players[0].DisplayName}\t18 featunit.race.gates");
                log.Add($"Afeat.combat.hits\t{players[1].DisplayName}\t7 featunit.combat.hits");
            });
        }

        public void Rooms(IReadOnlyList<RoomInfo> rooms) => SetField(session, "<RoomList>k__BackingField", rooms);

        /// <summary>Sets a private field of an interface piece (to hold a timed show at one moment).</summary>
        public static void SetField(object target, string name, object value) => FieldOf(target.GetType(), name).SetValue(target, value);

        void MakeSession(bool host)
        {
            var go = Hidden("UiGallery Session");
            session = go.AddComponent<SessionManager>();
            var network = go.GetComponent<NetworkManager>();
            SetField(session, "network", network);
            SetField(session, "<Mode>k__BackingField", SessionMode.LocalTest);
            SetProperty(network.LocalClient, "IsClient", true);
            SetProperty(network.LocalClient, "IsServer", host);
            SetStatic(typeof(SessionManager), "<Instance>k__BackingField", session);

            gm = Hidden("UiGallery Game").AddComponent<GameManager>();
            SetField(gm, "m_NetworkManager", network);
            SetProperty(gm, "IsSpawned", true);
            SetField(gm, "roundWinnerIds", new NetworkList<ulong>());
            SetField(gm, "matchLog", new NetworkList<FixedString128Bytes>());
            SetStatic(typeof(GameManager), "<Instance>k__BackingField", gm);
        }

        void MakePlayers(Options options)
        {
            var all = (List<NetworkPlayer>)FieldOf(typeof(NetworkPlayer), "all").GetValue(null);
            all.Clear();
            var names = options.LongNames ? LongNames : ShortNames;
            for (int i = 0; i < Mathf.Clamp(options.Players, 3, 8); i++)
            {
                var p = Hidden("UiGallery Player " + i).AddComponent<NetworkPlayer>();
                SetProperty(p, "NetworkObjectId", (ulong)(100 + i));
                // the host is client 0: this machine's player (the second one) or the first
                SetProperty(p, "OwnerClientId", options.Host ? i == 1 ? 0UL : (ulong)(i + 10) : (ulong)i);
                SetVar(p, "displayName", new FixedString64Bytes(names[i]));
                SetVar(p, "slot", i);
                SetVar(p, "ready", i % 3 != 2);
                SetVar(p, "isBot", i == 3);
                SetVar(p, "ping", (ushort)(i == 2 ? 184 : 24 + i * 9));
                SetVar(p, "loadMark", new LoadMark { Token = 0, Percent = (byte)(i < 2 ? 100 : 85 - i * 9) });
                players.Add(p);
                all.Add(p);
            }
            SetStatic(typeof(NetworkPlayer), "<Local>k__BackingField", players[1]);
            Scores(before: false);
        }

        void MakePanel(Options options)
        {
            Texture = new RenderTexture(options.Width, options.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "UiGallery", hideFlags = HideFlags.HideAndDontSave,
            };
            Texture.Create();
            made.Add(Texture);
            var settings = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath));
            settings.name = "UiGallery Panel";
            settings.hideFlags = HideFlags.HideAndDontSave;
            settings.targetTexture = Texture;
            settings.clearColor = true;
            // the clear is not converted like the interface's own colours
            settings.colorClearValue = options.Background.linear;
            // one set of fonts for every screen shown: each new one costs megabytes
            if (texts) settings.textSettings = texts;
            else
            {
                UiIconFont.Attach(settings);
                texts = settings.textSettings;
            }
            made.Add(settings);
            panelSettings = settings;

            var go = Hidden("UiGallery Interface");
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = settings;
            ui = go.AddComponent<GameUI>();
            // only the panel wakes: GameUI has no edit mode life of its own
            go.SetActive(true);
            Root = document.rootVisualElement;
            if (Root == null) throw new InvalidOperationException("The gallery's panel has no root element.");
        }

        // the open scene's modes know their maps; without them, bare ones of every kind
        GameMode[] FindModes()
        {
            var scene = Object.FindAnyObjectByType<GameManager>(FindObjectsInactive.Include);
            if (scene)
            {
                var there = scene.Modes.Where(m => m).ToArray();
                if (there.Length > 0) return there;
            }
            var go = Hidden("UiGallery Modes");
            return UnityEditor.TypeCache.GetTypesDerivedFrom<GameMode>().Where(t => !t.IsAbstract && t != typeof(UiGalleryMode))
                .OrderBy(t => t.Name).Select(t => go.AddComponent(t) as GameMode).Where(m => m).ToArray();
        }

        GameObject Hidden(string name)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.SetActive(false);
            made.Add(go);
            return go;
        }

        void Borrow(Type type, string field)
        {
            var info = FieldOf(type, field);
            borrowed.Add((info, info.GetValue(null)));
        }

        static void SetStatic(Type type, string field, object value) => FieldOf(type, field).SetValue(null, value);

        static void SetProperty(object target, string name, object value) => SetField(target, $"<{name}>k__BackingField", value);

        // straight into the value: nothing is spawned, so nothing may be sent
        static void SetVar(object target, string name, object value)
        {
            object variable = FieldOf(target.GetType(), name).GetValue(target);
            FieldOf(variable.GetType(), "m_InternalValue").SetValue(variable, value);
        }

        static FieldInfo FieldOf(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
                if (t.GetField(name, Any) is { } field) return field;
            throw new MissingFieldException(type.Name, name);
        }

        // the lists warn that they belong to nobody yet, which is the point here
        static void Quietly(Action write)
        {
            var quiet = FieldOf(typeof(NetworkVariableBase), "IgnoreInitializeWarning");
            object was = quiet.GetValue(null);
            quiet.SetValue(null, true);
            try { write(); }
            finally { quiet.SetValue(null, was); }
        }

        static PanelTextSettings texts;

        /// <summary>The window closes: the fonts the gallery's panels made go too (nothing else would ever free them).</summary>
        public static void ForgetFonts()
        {
            if (!texts) return;
            var lookup = FieldOf(typeof(TextSettings), "m_FontLookup");
            var fonts = new HashSet<FontAsset>();
            if (lookup.GetValue(texts) is Dictionary<int, FontAsset> made) fonts.UnionWith(made.Values);
            if (texts.fallbackFontAssets != null) fonts.UnionWith(texts.fallbackFontAssets);
            // what the editor's own panels use stays
            var shared = FieldOf(typeof(PanelTextSettings), "s_DefaultPanelTextSettings").GetValue(null) as PanelTextSettings;
            if (shared && lookup.GetValue(shared) is Dictionary<int, FontAsset> kept) fonts.ExceptWith(kept.Values);
            if (shared && shared.fallbackFontAssets != null) fonts.ExceptWith(shared.fallbackFontAssets);
            Object.DestroyImmediate(texts);
            foreach (var font in fonts)
            {
                if (!font || UnityEditor.EditorUtility.IsPersistent(font)) continue;
                foreach (var atlas in font.atlasTextures)
                    if (atlas) Object.DestroyImmediate(atlas);
                if (font.material) Object.DestroyImmediate(font.material);
                Object.DestroyImmediate(font);
            }
        }

        public void Dispose()
        {
            if (gm)
            {
                (FieldOf(typeof(GameManager), "roundWinnerIds").GetValue(gm) as IDisposable)?.Dispose();
                (FieldOf(typeof(GameManager), "matchLog").GetValue(gm) as IDisposable)?.Dispose();
            }
            if (players.Count > 0) ((List<NetworkPlayer>)FieldOf(typeof(NetworkPlayer), "all").GetValue(null)).RemoveAll(players.Contains);
            players.Clear();
            RoomChat.Clear();
            Progression.MatchGains.Clear();
            if (ui) ui.GalleryDispose();
            // no OnDestroy in edit mode: the car's own copies of its materials go by hand
            if (car) typeof(CarVisuals).GetMethod("OnDestroy", Any).Invoke(car, null);
            if (world.IsValid()) EditorSceneManager.ClosePreviewScene(world);
            ProfilePrefs.Trying = false;
            for (int i = made.Count - 1; i >= 0; i--)
            {
                if (made[i] is RenderTexture texture && texture) texture.Release();
                if (made[i]) Object.DestroyImmediate(made[i]);
            }
            made.Clear();
            Loc.SetLanguage(languageBefore, save: false);
            foreach (var (field, value) in borrowed) field.SetValue(null, value);
            borrowed.Clear();
        }
    }
}
#endif
