using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cars;
using CarParty.Fx;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Cameras.Studio
{
    /// <summary>
    /// The stage, for making videos in practice: the player's drive is recorded (F8) and played again (F6) by any car, beside others
    /// recorded before it or parked around; the map's hour changes under the same drives. Each map keeps its own scenes on this
    /// machine. Its panel is GameUI.Stage (F10), its camera the studio (F5)
    /// </summary>
    [DefaultExecutionOrder(-90)] // after StudioCam's keys, before CarController places the wheels
    public class StageDirector : MonoBehaviour
    {
        public static StageDirector Instance { get; private set; }

        /// <summary>Only alone: nothing on the stage goes over the network.</summary>
        public static bool Allowed
        {
            get
            {
                var session = SessionManager.Instance;
                var local = NetworkPlayer.Local;
                return session && session.IsPractice && local && local.IsSpawned && local.Car;
            }
        }

        /// <summary>The panel is up and wants the pointer (the studio lets go of the mouse).</summary>
        public static bool HasMouse => Instance && Instance.PanelOpen && !(StudioCam.Active && StudioCam.Instance.Clean);

        readonly List<StageActor> actors = new();
        readonly List<StageSample> samples = new();
        string map;
        bool loaded, used, ownHidden;
        float recordFrom, mapCheckAt;

        public const int MaxScenes = 8;
        readonly List<int> scenes = new() { 1 };
        /// <summary>The scenes kept for this map, by number, and the one that is up.</summary>
        public IReadOnlyList<int> Scenes => scenes;
        public int Scene { get; private set; } = 1;

        public IReadOnlyList<StageActor> Actors => actors;
        public bool PanelOpen { get; private set; }
        public bool Playing { get; private set; }
        public bool Recording { get; private set; }
        public bool Loop { get; set; } = true;
        /// <summary>The player's own car is out of the picture while the studio films the stage.</summary>
        public bool HideOwn { get; set; } = true;
        public float Clock { get; private set; }
        public float Length { get; private set; }
        public bool Full => actors.Count >= StageFile.MaxParts;
        /// <summary>Goes up with every change to the cars (the panel builds its rows again).</summary>
        public int Revision { get; private set; }
        public string Note { get; private set; } = string.Empty;
        public float NoteAt { get; private set; } = float.NegativeInfinity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindAnyObjectByType<StageDirector>()) return;
            var go = new GameObject("StageDirector");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<StageDirector>();
        }

        // ---- what the studio may film

        public static bool Has(NetworkPlayer player) => player && Instance && Instance.actors.Exists(a => a.Player == player);

        public static bool Hides(NetworkPlayer player) => player && Instance && Instance.ownHidden && player == NetworkPlayer.Local;

        /// <summary>Every car in the picture: the players in the world and the stage's own.</summary>
        public static List<NetworkPlayer> Cars()
        {
            var cars = NetworkPlayer.All.Where(p => p && p.IsInWorld && !Hides(p)).ToList();
            if (Instance)
                foreach (var actor in Instance.actors)
                    if (actor.Player) cars.Add(actor.Player);
            return cars;
        }

        public static string NameOf(NetworkPlayer player)
        {
            int at = Instance ? Instance.actors.FindIndex(a => a.Player == player) : -1;
            return at < 0 ? player.DisplayName : $"{at + 1} · {Instance.ModelName(at)}";
        }

        public string ModelName(int index)
        {
            var car = actors[index].Car;
            var library = car && car.TryGetComponent(out CarVisuals visuals) ? visuals.Library : null;
            return library ? CarModelLibrary.ShownName(library[actors[index].Part.Look.model].displayName) : string.Empty;
        }

        // ---- every frame

        void Update()
        {
            if (!Allowed)
            {
                if (map != null) Clear();
                PanelOpen = used = false;
                return;
            }
            WatchMap();
            ReadKeys();
            HideOwnCar();

            if (Recording) Clock = Time.time - recordFrom;
            else if (Playing)
            {
                Clock += Time.deltaTime;
                if (Clock >= Length)
                {
                    if (Loop && Length > 0f) Clock = 0f;
                    else
                    {
                        Clock = Length;
                        Playing = false;
                    }
                }
            }
            foreach (var actor in actors) actor.Show(Clock, Playing || Recording);
        }

        // the driving camera and the studio lock the pointer; the panel's buttons need it
        void LateUpdate()
        {
            if (!HasMouse || !Application.isFocused || Mouse.current != null && Mouse.current.rightButton.isPressed) return;
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }

        void FixedUpdate()
        {
            if (!Recording || !Allowed) return;
            float time = Time.fixedTime - recordFrom;
            if (time < 0f) return;
            var local = NetworkPlayer.Local;
            var car = local.Car;
            samples.Add(new StageSample
            {
                Time = time, Position = car.Body.position, Rotation = car.Body.rotation, Velocity = car.Velocity,
                Input = local.InputState, Boosting = (byte)(car.IsBoosting ? 1 : 0), Drivetrain = CarDrivetrainState.Capture(car),
            });
            if (samples.Count >= StageTake.MaxSamples) StopRecording();
        }

        void ReadKeys()
        {
            var keys = Keyboard.current;
            if (keys == null || UI.GameUI.KeyboardTaken) return;
            if (keys.f10Key.wasPressedThisFrame)
            {
                // open but behind the studio's clean screen: shown again
                if (HasMouse) ClosePanel();
                else OpenPanel();
            }
            if (keys.f8Key.wasPressedThisFrame) ToggleRecording();
            if (keys.f6Key.wasPressedThisFrame) TogglePlay();
        }

        // another map: its own stage, read when it is first asked for
        void WatchMap()
        {
            if (map != null && Time.unscaledTime < mapCheckAt) return;
            mapCheckAt = Time.unscaledTime + 0.5f;
            string now = PartyAtmosphere.MapKey ?? string.Empty;
            if (now == map) return;
            Clear();
            map = now;
            ListScenes();
            Scene = PlayerPrefs.GetInt(SceneKey, scenes[0]);
            if (!scenes.Contains(Scene)) Scene = scenes[0];
            // a new round reloads the same map: the stage comes back with it
            if (used) EnsureLoaded();
        }

        void Clear()
        {
            Empty();
            Recording = loaded = false;
            map = null;
            ShowOwnCar();
        }

        void Empty()
        {
            foreach (var actor in actors) actor.Remove();
            actors.Clear();
            samples.Clear();
            Playing = false;
            Clock = 0f;
            Changed();
        }

        void HideOwnCar()
        {
            var local = NetworkPlayer.Local;
            if (!(HideOwn && StudioCam.Active && actors.Count > 0 && !Recording))
            {
                ShowOwnCar();
                return;
            }
            ownHidden = true;
            if (local.Car.IsInWorld) local.Car.SetInWorld(false);
        }

        void ShowOwnCar()
        {
            if (!ownHidden) return;
            ownHidden = false;
            var local = NetworkPlayer.Local;
            if (local && local.Car) local.Car.SetInWorld(local.IsInWorld);
        }

        // ---- the operator's buttons

        public void OpenPanel()
        {
            if (!Allowed) return;
            PanelOpen = true;
            // asked for by name: not left behind the studio's clean screen
            if (StudioCam.Active) StudioCam.Instance.Clean = false;
            EnsureLoaded();
        }

        public void ClosePanel() => PanelOpen = false;

        public void ToggleRecording()
        {
            if (Recording) StopRecording();
            else StartRecording();
        }

        void StartRecording()
        {
            EnsureLoaded();
            if (Full)
            {
                Say(Loc.T("stage.note.full", ("a", StageFile.MaxParts)));
                return;
            }
            // the studio has the keys: driving needs them back
            if (StudioCam.Active) StudioCam.Instance.Close();
            ShowOwnCar();
            samples.Clear();
            recordFrom = Time.time;
            Clock = 0f;
            Playing = false;
            Recording = true;
            Say(Loc.T("stage.note.recording"));
        }

        void StopRecording()
        {
            Recording = false;
            Clock = 0f;
            var car = NetworkPlayer.Local ? NetworkPlayer.Local.Car : null;
            if (!car || samples.Count < StageTake.MinSamples)
            {
                samples.Clear();
                Say(Loc.T("stage.note.short"));
                return;
            }
            var part = OwnPart();
            // the first step may come a moment after the key
            float first = samples[0].Time;
            var taken = samples.ToArray();
            for (int i = 0; i < taken.Length; i++) taken[i].Time -= first;
            part.Take = new StageTake(taken, part.RideHeight, car.Handling);
            samples.Clear();
            if (Add(part)) Say(Loc.T("stage.note.recorded", ("a", part.Take.Duration.ToString("0.0"))));
        }

        public void TogglePlay()
        {
            if (Recording) return;
            EnsureLoaded();
            if (Length <= 0f)
            {
                Say(Loc.T("stage.note.empty"));
                return;
            }
            if (!Playing && Clock >= Length) Clock = 0f;
            Playing = !Playing;
        }

        public void Seek(float time)
        {
            if (!Recording) Clock = Mathf.Clamp(time, 0f, Length);
        }

        /// <summary>A copy of the player's car left where it stands.</summary>
        public void Park()
        {
            if (Recording) return;
            EnsureLoaded();
            if (Full) Say(Loc.T("stage.note.full", ("a", StageFile.MaxParts)));
            else if (Add(OwnPart())) Say(Loc.T("stage.note.parked"));
        }

        public void Duplicate(int index)
        {
            if (!Valid(index)) return;
            if (Full)
            {
                Say(Loc.T("stage.note.full", ("a", StageFile.MaxParts)));
                return;
            }
            var part = actors[index].Part;
            // the same drive a little behind, the same spot a car's width beside
            if (part.Take != null) part.Delay += 1f;
            else part.Position += part.Rotation * Vector3.right * 2.6f;
            part.Look.model = Step(index, 1);
            Add(part);
        }

        public void Delete(int index)
        {
            if (!Valid(index)) return;
            actors[index].Remove();
            actors.RemoveAt(index);
            Save();
        }

        public void StepModel(int index, int step)
        {
            if (!Valid(index)) return;
            actors[index].Part.Look.model = Step(index, step);
            actors[index].ApplyLook();
            Save();
        }

        int Step(int index, int step)
        {
            var part = actors[index].Part;
            var library = actors[index].Car.TryGetComponent(out CarVisuals visuals) ? visuals.Library : null;
            return library ? library.Step(part.Look.model, step) : part.Look.model;
        }

        public void StepColor(int index)
        {
            if (!Valid(index)) return;
            var paints = NetworkPlayer.PaintColors;
            int at = Array.IndexOf(paints, actors[index].Part.Look.color);
            actors[index].Part.Look.color = paints[(at + 1) % paints.Length];
            actors[index].ApplyLook();
            Save();
        }

        public void ShiftDelay(int index, float seconds)
        {
            if (!Valid(index) || actors[index].Part.Take == null) return;
            actors[index].Part.Delay = Mathf.Clamp(actors[index].Part.Delay + seconds, 0f, 120f);
            Save();
        }

        /// <summary>The player's car at the start of a car's drive, to record beside it or over it.</summary>
        public void GoTo(int index)
        {
            if (!Valid(index)) return;
            var part = actors[index].Part;
            var start = part.Take != null ? part.Take.Samples[0] : new StageSample { Position = part.Position, Rotation = part.Rotation };
            NetworkPlayer.Local.Teleport(start.Position + Vector3.up * 0.1f, start.Rotation);
        }

        /// <summary>The map at another hour, on this machine; the scene keeps it.</summary>
        public void SetHour(MapHour hour)
        {
            if (!Allowed) return;
            MapHours.Shown = hour;
            Save();
        }

        // ---- scenes

        public void PickScene(int scene)
        {
            if (Recording || scene == Scene || !scenes.Contains(scene)) return;
            Switch(scene);
            Say(Loc.T("stage.note.scene", ("a", scene)));
        }

        /// <summary>An empty scene beside the others; this one stays as it is.</summary>
        public void NewScene()
        {
            if (Recording || scenes.Count >= MaxScenes) return;
            // the one that is up may not be on disk yet
            Save();
            int free = 1;
            while (scenes.Contains(free)) free++;
            Switch(free);
            Save();
            Say(Loc.T("stage.note.scene", ("a", free)));
        }

        /// <summary>The scene that is up, emptied: no cars, no drives, the map's own hour.</summary>
        public void ResetScene()
        {
            if (Recording) return;
            Empty();
            MapHours.Shown = MapHour.Own;
            Save();
            Say(Loc.T("stage.note.reset"));
        }

        public void DeleteScene()
        {
            if (Recording) return;
            int gone = Scene;
            try
            {
                string path = PathOf(gone);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning("[CarParty] scene not deleted: " + e.Message);
                Say(Loc.T("stage.note.unsaved"));
                return;
            }
            ListScenes();
            Switch(scenes[0]);
            Say(Loc.T("stage.note.deleted", ("a", gone)));
        }

        void Switch(int scene)
        {
            Empty();
            Scene = scene;
            PlayerPrefs.SetInt(SceneKey, scene);
            loaded = false;
            EnsureLoaded();
            Changed();
        }

        // ---- ready line-ups, around the player's car

        const int LineUpCars = 5;

        /// <summary>Cars side by side, to the right of the player's.</summary>
        public void LineUpRow() => LineUp(i => new Pose(Vector3.right * (3f * (i + 1)), Quaternion.identity));

        /// <summary>Cars in a ring ahead of the player's, noses in.</summary>
        public void LineUpRing() => LineUp(i =>
        {
            // a gap toward the player: the way in
            var turn = Quaternion.Euler(0f, 180f + 360f * (i + 1) / (LineUpCars + 1), 0f);
            return new Pose(Vector3.forward * (RingRadius + 6f) + turn * Vector3.forward * RingRadius, turn * Quaternion.Euler(0f, 180f, 0f));
        });

        const float RingRadius = 6f;

        void LineUp(Func<int, Pose> spot)
        {
            if (Recording) return;
            EnsureLoaded();
            var own = OwnPart();
            var level = Quaternion.Euler(0f, own.Rotation.eulerAngles.y, 0f);
            int placed = 0;
            for (int i = 0; i < LineUpCars && !Full; i++)
            {
                var at = spot(i);
                var part = own;
                part.Position = own.Position + level * at.position;
                part.Rotation = level * at.rotation;
                // on the ground there, leaning with it; over a drop or under a roof it is left out
                if (!StudioRig.Floor(part.Position + Vector3.up * 2.5f, 6f, out var floor) || floor.normal.y < 0.7f) continue;
                part.Rotation = Quaternion.FromToRotation(Vector3.up, floor.normal) * part.Rotation;
                part.Position = floor.point + floor.normal * own.RideHeight;
                Vary(ref part, i + 1);
                if (Add(part, save: false)) placed++;
            }
            Save();
            Say(placed > 0 ? Loc.T("stage.note.lineup", ("a", placed)) : Loc.T("stage.note.noroom"));
        }

        /// <summary>The last recorded drive by a line of cars, each a little behind the one before.</summary>
        public void LineUpConvoy()
        {
            if (Recording) return;
            EnsureLoaded();
            int lead = actors.FindLastIndex(a => a.Part.Take != null);
            if (lead < 0)
            {
                Say(Loc.T("stage.note.empty"));
                return;
            }
            var first = actors[lead].Part;
            int placed = 0;
            for (int i = 1; i < LineUpCars && !Full; i++)
            {
                var part = first;
                part.Delay += ConvoyGap * i;
                Vary(ref part, i);
                if (Add(part, save: false)) placed++;
            }
            Save();
            Say(placed > 0 ? Loc.T("stage.note.lineup", ("a", placed)) : Loc.T("stage.note.full", ("a", StageFile.MaxParts)));
        }

        const float ConvoyGap = 0.8f;

        // another model and paint for each
        static void Vary(ref StagePart part, int step)
        {
            var library = NetworkPlayer.Local.Car.TryGetComponent(out CarVisuals visuals) ? visuals.Library : null;
            for (int i = 0; library && i < step; i++) part.Look.model = library.Step(part.Look.model, 1);
            var paints = NetworkPlayer.PaintColors;
            int at = Array.IndexOf(paints, part.Look.color);
            part.Look.color = paints[(Mathf.Max(0, at) + step) % paints.Length];
        }

        bool Valid(int index) => !Recording && index >= 0 && index < actors.Count;

        static StagePart OwnPart()
        {
            var local = NetworkPlayer.Local;
            var body = local.Car.transform;
            return new StagePart
            {
                Position = body.position, Rotation = body.rotation, RideHeight = StageActor.RideHeightOf(local.Car),
                Look = new CarVisuals.Look
                {
                    model = local.DrivenModel, color = local.Color, finish = local.Finish, rimColor = local.RimColor, hat = local.Hat,
                    pearlTint = NetworkPlayer.PearlTint(local.PearlColor), kit = local.Kit, parts = local.WornParts,
                    plate = local.Plate,
                },
            };
        }

        bool Add(in StagePart part, bool save = true)
        {
            var network = NetworkManager.Singleton;
            var prefab = network ? network.NetworkConfig.PlayerPrefab : null;
            if (!prefab || Full) return false;
            actors.Add(new StageActor(prefab, part, NetworkPlayer.Local.Horn));
            if (save) Save();
            return true;
        }

        void Changed()
        {
            Length = 0f;
            foreach (var actor in actors) Length = Mathf.Max(Length, actor.End);
            Clock = Mathf.Min(Clock, Length);
            Revision++;
        }

        void Say(string text)
        {
            Note = text;
            NoteAt = Time.unscaledTime;
        }

        // ---- on disk, a file a scene

        string SceneKey => "carparty.stage.scene." + map;

        string PathOf(int scene)
        {
            string name = string.IsNullOrEmpty(map) ? "room" : map;
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return Path.Combine(Application.persistentDataPath, "stage", name.Replace(':', '_') + (scene > 1 ? "." + scene : "") + ".stage");
        }

        void ListScenes()
        {
            scenes.Clear();
            for (int i = 1; i <= MaxScenes; i++)
                if (File.Exists(PathOf(i))) scenes.Add(i);
            if (scenes.Count == 0) scenes.Add(1);
        }

        void EnsureLoaded()
        {
            if (loaded || map == null) return;
            loaded = used = true;
            string path = PathOf(Scene);
            if (!File.Exists(path)) return;
            try
            {
                List<StagePart> parts;
                int hour;
                using (var stream = File.OpenRead(path)) parts = StageFile.Read(stream, out hour);
                foreach (var part in parts) Add(part, save: false);
                if (Enum.IsDefined(typeof(MapHour), hour)) MapHours.Shown = (MapHour)hour;
                Changed();
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                // an older version's, or damaged: kept beside, not written over
                Debug.LogWarning("[CarParty] stage not read: " + e.Message);
                SetAside(path);
                Say(Loc.T("stage.note.unread"));
            }
        }

        static void SetAside(string path)
        {
            try
            {
                string aside = path + ".old";
                if (File.Exists(aside)) File.Delete(aside);
                File.Move(path, aside);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning("[CarParty] stage not set aside: " + e.Message);
            }
        }

        void Save()
        {
            if (map == null) return;
            if (!scenes.Contains(Scene))
            {
                scenes.Add(Scene);
                scenes.Sort();
            }
            Changed();
            string path = PathOf(Scene);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // whole or not at all: a full disk must not cost the takes already there
                string draft = path + ".tmp";
                using (var stream = File.Create(draft)) StageFile.Write(stream, actors.ConvertAll(a => a.Part), (int)MapHours.Shown);
                if (File.Exists(path)) File.Delete(path);
                File.Move(draft, path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning("[CarParty] stage not saved: " + e.Message);
                Say(Loc.T("stage.note.unsaved"));
            }
        }
    }
}
