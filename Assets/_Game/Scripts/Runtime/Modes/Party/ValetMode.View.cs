using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Impact;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    // every machine: the driver's blindness (their own car on a patch of night ground, mist all round), the target's glow for the watchers,
    // the watchers' high camera behind the driver, beeps, hits and the HUD, all from replicated state
    public partial class ValetMode
    {
        [Header("Blind driver")]
        [Tooltip("What little light there is on the driver's own car, the only thing they see.")]
        [SerializeField] Color blindAmbient = new(0.16f, 0.17f, 0.2f);
        [SerializeField] float ownKeyLight = 16f;
        [SerializeField] float ownFillLight = 7f;

        [Header("Watchers' camera")]
        [SerializeField] float watchPitch = 58f;
        [SerializeField] float watchFieldOfView = 55f;

        static readonly Color TargetGreen = new(0.3f, 1f, 0.45f);

        GameObject targetMarks, guideGlow;
        Material glowMaterial;
        int shownTarget = -1;

        bool nightOn;
        bool savedFog;
        Color savedAmbient;
        float savedReflections;
        UnityEngine.Rendering.AmbientMode savedAmbientMode;
        Material savedSkybox;
        Camera savedCamera;
        CameraClearFlags savedClear;
        Color savedBackground;
        int savedMask;
        readonly List<(Light light, float intensity)> savedSuns = new();
        Light keyLight, fillLight;

        // the blindfolded driver's surroundings (CarParty/Valet Blind): a patch of ground that goes with the car, and the mist round it
        GameObject blindWorld;
        Transform blindGround, blindMist;
        readonly Material[] blindLooks = new Material[2];
        Mesh blindDisc, blindDome;
        Vector4 beep, knock = new(0f, 0f, 99f, 0f);
        float floorUnder;
        static readonly int ValetCarId = Shader.PropertyToID("_ValetCar"), ValetAheadId = Shader.PropertyToID("_ValetAhead"),
            ValetBeepId = Shader.PropertyToID("_ValetBeep"), ValetKnockId = Shader.PropertyToID("_ValetKnock");
        const float BlindReach = 16f;

        // the driver's camera draws this layer only; their own car's meshes are put on it for the turn (30: unused, no name)
        const int OwnCarLayer = 30;
        readonly List<(GameObject go, int layer)> ownMeshes = new();
        float nextOwnMeshes;

        CarController hookedCar;
        float lastHitReport, localBeepReady;

        void OnEnable() => PartyModeNet.Splashed += OnSplash;

        void OnDisable()
        {
            PartyModeNet.Splashed -= OnSplash;
            ClearView();
        }

        bool RoundShown(out PartyModeNet net)
        {
            net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            return net && root && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing;
        }

        static int PhaseOf(PartyModeNet net) => net ? net.Phase & 3 : 0;
        static int TurnOf(PartyModeNet net) => net ? net.Phase >> 2 : 0;

        static NetworkPlayer CurrentDriver(PartyModeNet net)
        {
            if (!net || net.Pick == 0) return null;
            int slot = net.Pick - 1;
            foreach (var p in NetworkPlayer.All)
                if (p && p.Slot == slot) return p;
            return null;
        }

        static bool IsDriver(NetworkPlayer p, PartyModeNet net) => p && net && net.Pick == p.Slot + 1;

        int TargetBay(PartyModeNet net, out byte cell)
        {
            cell = 0;
            if (!net || net.CellCount != bays.Count) return -1;
            for (int i = 0; i < bays.Count; i++)
            {
                byte c = net.Cell(i);
                if (c == 0) continue;
                cell = c;
                return i;
            }
            return -1;
        }

        void Update()
        {
            bool round = RoundShown(out var net);
            var local = NetworkPlayer.Local;
            bool driving = round && IsDriver(local, net) && local.IsInWorld;
            int phase = PhaseOf(net);
            SetNight(driving && phase != Result, local);
            HookHits(driving && phase == Driving ? local.Car : null);
            byte cell = 0;
            int bay = round ? TargetBay(net, out cell) : -1;
            ShowTarget(bay, cell, !driving || phase == Result);
            if (round && !driving && phase == Driving && local && Controls.KeyBindings.WasPressed("Horn")
                && !CarInput.Blocked && Time.time >= localBeepReady && !IsDriver(local, net))
            {
                localBeepReady = Time.time + beepCooldown;
                local.ReportToMode(ReportBeep, 0);
            }
        }

        void ClearView()
        {
            SetNight(false, null);
            HookHits(null);
            if (targetMarks) Destroy(targetMarks);
            if (glowMaterial) Destroy(glowMaterial);
            targetMarks = guideGlow = null;
            glowMaterial = null;
            shownTarget = -1;
        }

        /// <summary>The target's green lines and its pulsing glow, for the watchers</summary>
        void ShowTarget(int bay, byte cell, bool glow)
        {
            if (bay != shownTarget)
            {
                if (targetMarks) Destroy(targetMarks);
                if (glowMaterial) Destroy(glowMaterial);
                targetMarks = guideGlow = null;
                glowMaterial = null;
                shownTarget = bay;
                if (bay >= 0 && root)
                {
                    var b = bays[bay];
                    targetMarks = new GameObject($"ValetTarget_{bay}");
                    targetMarks.transform.SetParent(root, false);
                    var turn = Quaternion.LookRotation(b.into);
                    Vector3 m = b.middle + Vector3.up * 0.04f;
                    void Bar(Vector3 at, Vector3 size)
                    {
                        var go = ArenaKit.Box(targetMarks.transform, "BayGlow", at, size, TargetGreen, turn, collider: false);
                        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    Bar(m + b.right * BayWidth * 0.5f, new Vector3(0.25f, 0.05f, BayDepth + 0.25f));
                    Bar(m - b.right * BayWidth * 0.5f, new Vector3(0.25f, 0.05f, BayDepth + 0.25f));
                    Bar(m + b.into * BayDepth * 0.5f, new Vector3(BayWidth - 0.25f, 0.05f, 0.25f));
                    Bar(m - b.into * BayDepth * 0.5f, new Vector3(BayWidth - 0.25f, 0.05f, 0.25f));

                    guideGlow = new GameObject("GuideGlow");
                    guideGlow.transform.SetParent(targetMarks.transform, false);
                    glowMaterial = ArenaKit.Fade(new Color(TargetGreen.r, TargetGreen.g, TargetGreen.b, 0.25f));
                    var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    DestroyImmediate(beam.GetComponent<Collider>());
                    beam.name = "BayBeam";
                    beam.transform.SetParent(guideGlow.transform, false);
                    beam.transform.position = b.middle + Vector3.up * 10f;
                    beam.transform.localScale = new Vector3(2.6f, 10f, 2.6f);
                    var renderer = beam.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = glowMaterial;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (ArenaKit.Model(guideGlow.transform, "ParkTargetSign") is { } sign)
                        sign.transform.position = b.middle + Vector3.up * 3.5f;
                }
            }
            if (guideGlow) guideGlow.SetActive(glow && cell == Target);
            if (glowMaterial)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 6f);
                ArenaKit.SetColor(glowMaterial, new Color(TargetGreen.r, TargetGreen.g, TargetGreen.b, 0.25f * pulse));
            }
        }

        // the driver's machine only: black all round, their own car alone in it, under a little light of its own
        void SetNight(bool on, NetworkPlayer local)
        {
            if (on)
            {
                if (!keyLight || keyLight.transform.parent != local.transform) LightOwnCar(local);
                ShowOwnCar(local);
            }
            if (on != nightOn)
            {
                nightOn = on;
                if (on) DarkenWorld();
                else RestoreWorld();
            }
            if (on)
            {
                BlindCamera(Camera.main);
                MoveBlindWorld(local);
            }
        }

        void MakeBlindWorld()
        {
            var shader = Resources.Load<Shader>("Shaders/ValetBlind");
            if (!shader) return;
            blindWorld = new GameObject("ValetBlindWorld");
            Transform Part(string name, Mesh mesh, int i)
            {
                var go = new GameObject(name) { layer = OwnCarLayer };
                go.transform.SetParent(blindWorld.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var look = go.AddComponent<MeshRenderer>();
                blindLooks[i] = new Material(shader) { name = name };
                blindLooks[i].SetFloat("_Wall", i);
                blindLooks[i].SetFloat("_Reach", BlindReach);
                look.sharedMaterial = blindLooks[i];
                look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                look.receiveShadows = false;
                return go.transform;
            }
            // the ground ends where the mist is all there is; the dome stands far outside the camera
            blindGround = Part("Ground", blindDisc = Bowl(BlindReach, 0), 0);
            blindMist = Part("Mist", blindDome = Bowl(60f, 8), 1);
        }

        /// <summary>A disc (no rows) or a dome over one, its middle at the origin.</summary>
        static Mesh Bowl(float radius, int rows)
        {
            const int around = 48;
            var points = new List<Vector3>();
            var faces = new List<int>();
            int first = rows == 0 ? 0 : -2;
            int last = rows == 0 ? 1 : rows;
            for (int k = first; k <= last; k++)
                for (int i = 0; i < around; i++)
                {
                    float up = rows == 0 ? 0f : Mathf.PI * 0.5f * k / rows, flat = rows == 0 ? k : Mathf.Cos(up), a = i * Mathf.PI * 2f / around;
                    points.Add(new Vector3(Mathf.Sin(a) * flat, rows == 0 ? 0f : Mathf.Sin(up), Mathf.Cos(a) * flat) * radius);
                }
            for (int k = 0; k < last - first; k++)
                for (int i = 0; i < around; i++)
                {
                    int a = k * around + i, b = k * around + (i + 1) % around;
                    faces.AddRange(new[] { a, a + around, b, b, a + around, b + around });
                }
            var mesh = new Mesh { name = "ValetBlind" };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces, 0);
            return mesh;
        }

        void MoveBlindWorld(NetworkPlayer local)
        {
            if (!blindWorld) return;
            var car = local.transform;
            // flat under the car whatever it stands on; a kerb would show as a step
            float floor = Physics.Raycast(car.position + Vector3.up * 0.6f, Vector3.down, out var hit, 4f, 1, QueryTriggerInteraction.Ignore) && !hit.collider.attachedRigidbody ? hit.point.y : car.position.y - 0.05f;
            floorUnder = blindGround.position == Vector3.zero || Mathf.Abs(floor - floorUnder) > 1.5f ? floor : Mathf.Lerp(floorUnder, floor, 1f - Mathf.Exp(-6f * Time.deltaTime));
            var at = new Vector3(car.position.x, floorUnder, car.position.z);
            blindGround.position = at + Vector3.up * 0.01f;
            blindMist.position = at;
            Vector3 ahead = Flat(car.forward).normalized;
            Shader.SetGlobalVector(ValetCarId, new Vector4(at.x, at.y, at.z, 1f));
            Shader.SetGlobalVector(ValetAheadId, new Vector4(ahead.x, ahead.z, 0.95f, 2.2f));
            beep.z *= Mathf.Exp(-2.6f * Time.deltaTime);
            knock.z += Time.deltaTime;
            Shader.SetGlobalVector(ValetBeepId, beep);
            Shader.SetGlobalVector(ValetKnockId, knock);
        }

        void DropBlindWorld()
        {
            if (blindWorld) Destroy(blindWorld);
            foreach (var look in blindLooks) if (look) Destroy(look);
            if (blindDisc) Destroy(blindDisc);
            if (blindDome) Destroy(blindDome);
            blindWorld = null;
            beep = Vector4.zero;
            knock = new Vector4(0f, 0f, 99f, 0f);
        }

        void DarkenWorld()
        {
            savedFog = RenderSettings.fog;
            savedAmbientMode = RenderSettings.ambientMode;
            savedAmbient = RenderSettings.ambientLight;
            savedReflections = RenderSettings.reflectionIntensity;
            savedSkybox = RenderSettings.skybox;
            savedSuns.Clear();
            foreach (var light in FindObjectsByType<Light>())
                if (light.type == LightType.Directional && light.enabled)
                {
                    savedSuns.Add((light, light.intensity));
                    light.intensity = 0f;
                }
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = blindAmbient;
            RenderSettings.reflectionIntensity = 0.15f;
            RenderSettings.skybox = null;
            MakeBlindWorld();
        }

        void RestoreWorld()
        {
            RenderSettings.fog = savedFog;
            RenderSettings.ambientMode = savedAmbientMode;
            RenderSettings.ambientLight = savedAmbient;
            RenderSettings.reflectionIntensity = savedReflections;
            RenderSettings.skybox = savedSkybox;
            foreach (var (light, intensity) in savedSuns) if (light) light.intensity = intensity;
            savedSuns.Clear();
            BlindCamera(null);
            DropBlindWorld();
            foreach (var (go, layer) in ownMeshes)
                if (go && go.layer == OwnCarLayer) go.layer = layer;
            ownMeshes.Clear();
            nextOwnMeshes = 0f;
            if (keyLight) Destroy(keyLight.gameObject);
            if (fillLight) Destroy(fillLight.gameObject);
            keyLight = fillLight = null;
            Fx.PartyAtmosphere.Relight();
        }

        // held every frame: another camera may take over mid-turn; null gives the last one its sight back
        void BlindCamera(Camera camera)
        {
            if (camera != savedCamera)
            {
                if (savedCamera)
                {
                    savedCamera.clearFlags = savedClear;
                    savedCamera.backgroundColor = savedBackground;
                    savedCamera.cullingMask = savedMask;
                }
                savedCamera = camera;
                if (camera) (savedClear, savedBackground, savedMask) = (camera.clearFlags, camera.backgroundColor, camera.cullingMask);
            }
            if (!camera) return;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.012f, 0.016f, 0.026f);
            camera.cullingMask = 1 << OwnCarLayer;
        }

        // the car's meshes only: its smoke, dust and tyre marks would tell the ground. A mesh with a collider keeps its layer (physics)
        void ShowOwnCar(NetworkPlayer local)
        {
            if (Time.time < nextOwnMeshes) return;
            nextOwnMeshes = Time.time + 0.25f;
            foreach (var r in local.GetComponentsInChildren<Renderer>(true))
            {
                if (r is not (MeshRenderer or SkinnedMeshRenderer) || r.gameObject.layer == OwnCarLayer || r.TryGetComponent<Collider>(out _)) continue;
                ownMeshes.Add((r.gameObject, r.gameObject.layer));
                r.gameObject.layer = OwnCarLayer;
            }
        }

        void LightOwnCar(NetworkPlayer local)
        {
            if (keyLight) Destroy(keyLight.gameObject);
            if (fillLight) Destroy(fillLight.gameObject);
            Light Lamp(string name, Vector3 at, Color colour, float intensity)
            {
                var go = new GameObject(name);
                go.transform.SetParent(local.transform, false);
                go.transform.localPosition = at;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = colour;
                light.intensity = intensity;
                light.range = 10f;
                light.shadows = LightShadows.None;
                return light;
            }
            // over the driver's shoulder, where the camera is, and a cooler one over the nose
            keyLight = Lamp("ValetKey", new Vector3(1.8f, 3.6f, -3.2f), new Color(1f, 0.96f, 0.9f), ownKeyLight);
            fillLight = Lamp("ValetFill", new Vector3(-2f, 3.2f, 2.6f), new Color(0.7f, 0.8f, 1f), ownFillLight);
        }

        // the driver's own machine simulates their car: a bump into anything but the floor is a hit
        void HookHits(CarController car)
        {
            if (car == hookedCar) return;
            if (hookedCar) hookedCar.Impacted -= OnImpact;
            hookedCar = car;
            if (car) car.Impacted += OnImpact;
        }

        void OnImpact(in ImpactEvent e)
        {
            if (e.speed < 2.5f || Mathf.Abs(e.normal.y) > 0.6f || Time.time - lastHitReport < 0.6f) return;
            var local = NetworkPlayer.Local;
            if (!local) return;
            lastHitReport = Time.time;
            knock = new Vector4(e.point.x, e.point.z, 0f, Mathf.Clamp01(e.speed / 8f) + 0.4f);
            local.ReportToMode(ReportHit, 0);
        }

        void OnSplash(byte kind, Vector3 point, float size, int color)
        {
            if (kind != PartyModeNet.SplashPing || color < BeepCode || color >= BeepCode + 64 || !RoundShown(out _)) return;
            SoundBank.PlayBig(SoundBank.GuideBeep, point, 1f, 12f, 150f);
            if (blindWorld && NetworkPlayer.Local)
            {
                Vector3 way = Flat(point - NetworkPlayer.Local.transform.position).normalized;
                beep = new Vector4(way.x, way.z, 1f, 0f);
            }
            int slot = color - BeepCode;
            var guide = NetworkPlayer.All.FirstOrDefault(p => p && p.Slot == slot);
            if (guide) HudEvents.Raise(HudEvent.Feed(HudIcon.Noise, guide));
        }

        Vector3 watchFocus;
        float watchYaw, watchHeight;
        int watchFrame = -1;

        /// <summary>The watchers: high behind the driver, turning with them, so "left" is the driver's left; the driver keeps their own camera</summary>
        public override bool CameraPose(Transform target, out Vector3 position, out Quaternion rotation, out float fieldOfView)
        {
            if (!RoundShown(out var net) || IsDriver(NetworkPlayer.Local, net) || !target)
                return base.CameraPose(target, out position, out rotation, out fieldOfView);
            int bay = TargetBay(net, out _);
            Vector3 car = target.position;
            Vector3 goal = bay >= 0 ? bays[bay].middle : car;
            Vector3 focus = Vector3.Lerp(car, goal, 0.4f);
            float span = Flat(goal - car).magnitude;
            float height = Mathf.Clamp(span * 0.75f + 16f, 20f, 42f);
            Vector3 forward = Flat(target.forward);
            float yaw = forward.sqrMagnitude > 0.01f ? Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg : watchYaw;
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.1f);
            bool snap = watchFrame < 0 || Time.frameCount - watchFrame > 5 || (focus - watchFocus).sqrMagnitude > 30f * 30f;
            watchFrame = Time.frameCount;
            if (snap)
            {
                watchFocus = focus;
                watchYaw = yaw;
                watchHeight = height;
            }
            else
            {
                watchFocus = Vector3.Lerp(watchFocus, focus, 1f - Mathf.Exp(-3f * dt));
                watchYaw = Mathf.LerpAngle(watchYaw, yaw, 1f - Mathf.Exp(-1.6f * dt));
                watchHeight = Mathf.Lerp(watchHeight, height, 1f - Mathf.Exp(-1.5f * dt));
            }
            rotation = Quaternion.Euler(watchPitch, watchYaw, 0f);
            position = watchFocus - rotation * Vector3.forward * (watchHeight / Mathf.Sin(watchPitch * Mathf.Deg2Rad));
            fieldOfView = watchFieldOfView;
            return true;
        }

        // HUD (replicated state only)

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1, hudPhase = -1, hudHits, hudHoldBay = -1;
        float hudHoldSince;

        public override HudArchetype HudLayout => HudArchetype.Points;

        List<NetworkPlayer> HudOrder()
        {
            if (hudOrderFrame == Time.frameCount) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrder.Clear();
            hudOrder.AddRange(NetworkPlayer.All.Where(p => p).OrderByDescending(p => p.ModeValue));
            return hudOrder;
        }

        int PlaceOf(NetworkPlayer p)
        {
            var list = HudOrder();
            int i = list.IndexOf(p);
            while (i > 0 && list[i - 1].ModeValue == p.ModeValue) i--;
            return i + 1;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            var net = PartyModeNet.Instance;
            var local = NetworkPlayer.Local;
            if (!net || !local) return;
            int phase = PhaseOf(net);
            var current = CurrentDriver(net);
            bool mine = IsDriver(local, net);
            int hitsNow = current ? Mathf.Max(0, net.Item(current.Slot)) : 0;
            if (!quiet && phase == Driving && mine && hitsNow > hudHits)
                HudEvents.Raise(HudEvent.Popup(new HudText("hud.valet.hit"), HudTone.Loss));
            hudHits = phase == Driving ? hitsNow : 0;
            if (!quiet && phase == Result && hudPhase == Driving)
            {
                TargetBay(net, out byte cell);
                int points = cell >= ParkedBase ? cell - ParkedBase : 0;
                if (mine && points > 0) HudEvents.Raise(HudEvent.Popup(new HudText("hud.valet.gain", points), HudTone.Gain));
                else if (!mine && points > 0) HudEvents.Raise(HudEvent.Popup(new HudText("hud.valet.gain.guide", GuidePoints), HudTone.Gain));
                if (points > 0) SoundBank.Play2D(SoundBank.Ding, 0.8f);
            }
            hudPhase = phase;
            var list = HudOrder();
            var leader = list.Count > 0 && list[0].ModeValue > 0 && (list.Count == 1 || list[1].ModeValue < list[0].ModeValue) ? list[0] : null;
            if (hud.LeaderChanged(leader) && !quiet) HudEvents.Raise(HudEvent.Feed(HudIcon.Crown, leader));
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            entry.Rank = PlaceOf(player);
            entry.Kind = HudValueKind.Count;
            entry.Value = player.ModeValue;
            // out of the world is only waiting for a turn here
            entry.State = HudRankState.Playing;
            if (IsDriver(player, PartyModeNet.Instance)) entry.Badge = HudIcon.Car;
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            var net = PartyModeNet.Instance;
            if (!net) return;
            int turns = Mathf.Max(1, NetworkPlayer.All.Count(p => p));
            into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.valet.turns", Value = TurnOf(net), Max = Mathf.Max(turns, TurnOf(net)), Team = -1 });
            if (PhaseOf(net) == Driving && CurrentDriver(net) is { } current)
                into.Counters.Add(new HudCounter { Icon = HudIcon.Explosion, Key = "hud.valet.hits", Value = Mathf.Max(0, net.Item(current.Slot)), Team = -1 });
            into.Chips.Add(PhaseOf(net) == Driving
                ? new HudChip(HudChipKind.Event, "hud.valet.turn", net.PhaseRemaining)
                : new HudChip(HudChipKind.Event, "hud.valet.next", net.PhaseRemaining));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            int place = PlaceOf(local);
            into.Main = new HudText("hud.valet.score", local.ModeValue);
            into.Sub = new HudText("hud.race.rank", place, HudOrder().Count);
            into.Trend = hud.Trend(place);
            var net = PartyModeNet.Instance;
            if (net && PhaseOf(net) == Driving && !IsDriver(local, net)) into.Hint = new HudText("hud.valet.hint.guide");
        }

        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            var net = PartyModeNet.Instance;
            if (!local || !net || PhaseOf(net) != Driving)
            {
                hudHoldBay = -1;
                return;
            }
            if (!IsDriver(local, net))
            {
                var beep = HudSlot.Make(HudIcon.Noise, "Horn", "hud.valet.beep");
                beep.Cooldown = Mathf.Clamp01((localBeepReady - Time.time) / Mathf.Max(0.1f, beepCooldown));
                into.Add(beep);
                return;
            }
            int bay = TargetBay(net, out byte cell);
            bool inBay = bay >= 0 && cell == Target && local.IsInWorld && Fit(local.transform, bays[bay], out _) == Fitting.Parked
                         && local.Car && local.Car.Velocity.magnitude < 0.8f;
            if (!inBay)
            {
                hudHoldBay = -1;
                return;
            }
            if (bay != hudHoldBay)
            {
                hudHoldBay = bay;
                hudHoldSince = Time.time;
            }
            if (PlainHud) return; // the ring by the car
            var slot = HudSlot.Make(HudIcon.Parking, null, "hud.valet.hold");
            slot.Cooldown = Mathf.Clamp01(1f - (Time.time - hudHoldSince) / Mathf.Max(0.1f, holdTime));
            into.Add(slot);
        }

        public override void FillHudSigns(NetworkPlayer local, List<HudSign> into)
        {
            if (local && hudHoldBay >= 0)
                into.Add(new HudSign { Icon = HudIcon.Parking, Own = true, Share = (Time.time - hudHoldSince) / Mathf.Max(0.1f, holdTime), Words = "hud.sign.park" });
        }

        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            var net = PartyModeNet.Instance;
            if (!local || !net || IsDriver(local, net) || PhaseOf(net) != Driving) return;
            int bay = TargetBay(net, out byte cell);
            if (bay >= 0 && cell == Target)
                into.Add(new HudArrow { Icon = HudIcon.Parking, Position = bays[bay].middle, Team = -1, Primary = true, OnScreen = true });
        }

        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            var net = PartyModeNet.Instance;
            if (!local || !net) return default;
            var current = CurrentDriver(net);
            bool mine = IsDriver(local, net);
            int phase = PhaseOf(net);
            if (phase == Ready)
                return mine
                    ? (new HudText("hud.valet.you"), new HudText("hud.valet.you.sub"))
                    : (new HudText("hud.valet.guide", player: current), new HudText("hud.valet.guide.sub"));
            if (phase == Result)
            {
                TargetBay(net, out byte cell);
                return cell >= ParkedBase
                    ? (new HudText("hud.valet.parked", cell - ParkedBase, player: current), default)
                    : (new HudText("hud.valet.missed", player: current), default);
            }
            if (phase != Driving) return default;
            if (mine)
            {
                int bay = TargetBay(net, out _);
                if (bay >= 0 && local.IsInWorld && local.Car && local.Car.Velocity.magnitude < 2f && Fit(local.transform, bays[bay], out _) == Fitting.Crooked)
                    return (default, new HudText("hud.valet.align"));
                return (default, new HudText("hud.valet.listen"));
            }
            return (default, new HudText("hud.valet.guide.short", player: current));
        }
    }
}
