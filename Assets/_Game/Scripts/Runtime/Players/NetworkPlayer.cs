using System;
using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Impact;
using CarParty.Networking;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>Networked player: each machine simulates its own car, others see a kinematic proxy</summary>
    [RequireComponent(typeof(CarController), typeof(NetworkTransform), typeof(CarNetState))]
    public partial class NetworkPlayer : NetworkBehaviour
    {
        // one per slot, red and blue first for the two-team modes; CIELAB distance of every pair is at least
        // 15 under simulated protanopia and 19 under deuteranopia
        public static readonly Color[] SlotColors =
        {
            new(0.84f, 0.12f, 0.10f),
            new(0.42f, 0.68f, 0.88f),
            new(0.98f, 0.80f, 0.12f),
            new(0.12f, 0.52f, 0.24f),
            new(0.44f, 0.06f, 0.30f),
            new(0.96f, 0.46f, 0.06f),
            new(0.00f, 0.50f, 0.62f),
            new(0.93f, 0.92f, 0.88f),
        };

        /// <summary>The garage paints' colours by index (<see cref="PaintCatalog"/>): the room colours first.</summary>
        public static Color[] PaintColors => PaintCatalog.Colors;

        const float TeleportRetryDelay = 1f;
        static readonly List<NetworkPlayer> all = new();

        public static ReadOnlyItems<NetworkPlayer> All => new(all);
        /// <summary>Spectators in the room: never in <see cref="All"/>, never in the world.</summary>
        public static ReadOnlyItems<NetworkPlayer> Spectators => new(spectators);
        static readonly List<NetworkPlayer> spectators = new();
        public static NetworkPlayer Local { get; private set; }

        public static event Action<NetworkPlayer> Spawned;
        public static event Action<NetworkPlayer> Despawned;

        /// <summary>Server: (victim, by, speed of by into victim, victim into by) in m/s. Each owner reports, so a collision usually arrives twice.</summary>
        public static event Action<NetworkPlayer, NetworkPlayer, float, float> CarsCollided;

        readonly NetworkVariable<FixedString64Bytes> displayName = new();
        readonly NetworkVariable<ulong> steamId = new();
        readonly NetworkVariable<int> slot = new(-1);
        readonly NetworkVariable<bool> ready = new();
        // a spectator: no car in the rounds, kept out of All so no mode ever counts it (Cameras.Studio films the match)
        readonly NetworkVariable<bool> spectator = new();
        readonly NetworkVariable<int> score = new();
        readonly NetworkVariable<bool> inWorld = new(true);
        readonly NetworkVariable<bool> inputEnabled = new(true);
        readonly NetworkVariable<FixedString32Bytes> badge = new();
        readonly NetworkVariable<int> modeValue = new();
        // seconds, 0: none yet this round (or since the room opened)
        readonly NetworkVariable<float> lastLap = new();
        readonly NetworkVariable<float> bestLap = new();
        // 0..255 for 0..1, the combat race's catch-up
        readonly NetworkVariable<byte> modeHelp = new();
        readonly NetworkVariable<sbyte> speedHelp = new();
        readonly NetworkVariable<byte> carModel = new();
        readonly NetworkVariable<sbyte> colorIndex = new(PlayerProfile.AutoColor);
        readonly NetworkVariable<byte> paintFinish = new();
        // -1: model's rims, no hat
        readonly NetworkVariable<sbyte> rimColor = new(-1);
        readonly NetworkVariable<sbyte> hat = new(-1);
        // -1: pearl's plain hue shift
        readonly NetworkVariable<sbyte> pearlColor = new(-1);
        readonly NetworkVariable<sbyte> horn = new(-1);
        // the number plates' text as the player wrote it (CarPlate.Clean); empty: their name
        readonly NetworkVariable<FixedString32Bytes> plate = new();
        // garage add-ons (CarKit, packed)
        readonly NetworkVariable<int> kit = new();
        // the chosen car's modelled parts (CarParts), by name
        readonly NetworkVariable<FixedString512Bytes> parts = new();
        // alpha 0 means none
        readonly NetworkVariable<Color32> teamColor = new();
        // -1 means the player's own
        readonly NetworkVariable<sbyte> modelOverride = new(-1);
        readonly NetworkVariable<bool> isBot = new();
        readonly NetworkVariable<CarHandling> handling = new();
        // derby crash damage per zone (front, rear, left, right), 0..255 = whole
        readonly NetworkVariable<uint> wear = new();
        // a mode set this car on fire (CarController.Burning)
        readonly NetworkVariable<bool> burning = new();
        /// <summary>CarDamage.LostPieces of the owner's car.</summary>
        readonly NetworkVariable<uint> lostPieces = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // round trip in ms, 0 for the host or a bot
        readonly NetworkVariable<ushort> ping = new();
        // map load progress for the loading screen; bots follow the host
        readonly NetworkVariable<LoadMark> loadMark = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // the owner's own record, for the odds others are offered when backing this car
        readonly NetworkVariable<BetRecord> betRecord = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        float pingRefreshAt;
        // what changes all the time while driving
        CarNetState net;
        float drivetrainSendAt;

        CarController car;
        CarVisuals visuals;
        CarFx fx;
        CarInput localInput;
        CarLights lights;
        NetworkTransform networkTransform;
        float lastTeleportRequest = float.NegativeInfinity;
        float scrambledUntil = float.NegativeInfinity;

        public class BotSetup
        {
            public int Slot;
            public string Name;
            public int Model;
            public int Color;
        }

        BotSetup pendingBot;
        bool mirrored;

        public CarController Car => car;
        public string DisplayName => displayName.Value.ToString();
        /// <summary>Changes with the name, without making its string.</summary>
        public int NameKey => displayName.Value.GetHashCode();
        public ulong SteamId => steamId.Value;
        public int Slot => slot.Value;
        public Color Color =>
            teamColor.Value.a > 0 ? teamColor.Value : OwnColor;
        /// <summary>The paint they chose, whatever a mode has them in.</summary>
        public Color OwnColor =>
            colorIndex.Value >= 0 ? PaintColors[colorIndex.Value % PaintColors.Length]
            : slot.Value >= 0 ? SlotColors[slot.Value % SlotColors.Length] : Color.white;
        public int CarModel => carModel.Value;
        public PaintFinish Finish => (PaintFinish)Mathf.Min(paintFinish.Value, CarVisuals.FinishCount - 1);
        public int RimColor => rimColor.Value;
        public int Hat => hat.Value;
        public int PearlColor => pearlColor.Value;
        public int Horn => horn.Value;
        /// <summary>What the car's number plates show.</summary>
        public string Plate => CarPlate.Shown(plate.Value.ToString(), DisplayName);
        public CarKit Kit => new(kit.Value);
        public CarParts Parts => new(parts.Value.ToString());
        /// <summary>What the driven car wears: none of them on a car a mode put this player in.</summary>
        public CarParts WornParts => DrivenModel == CarModel ? Parts : default;

        /// <summary>The pearl finish's second colour for a choice; clear for the plain hue shift.</summary>
        public static Color PearlTint(int index) =>
            index >= 0 && index < PaintColors.Length ? new Color(PaintColors[index].r, PaintColors[index].g, PaintColors[index].b, 1f) : Color.clear;

        public float LoadProgress(int token) => loadMark.Value.Token == token ? loadMark.Value.Percent / 100f : 0f;

        /// <summary>Owner (the host for a bot); sent only when the percent changes.</summary>
        public void ReportLoad(int token, float progress)
        {
            if (!IsSpawned || !IsOwner) return;
            var mark = new LoadMark { Token = token, Percent = (byte)Mathf.RoundToInt(Mathf.Clamp01(progress) * 100f) };
            if (!mark.Equals(loadMark.Value)) loadMark.Value = mark;
        }
        public BetRecord Record => betRecord.Value;

        /// <summary>Owner, human only: sends this machine's record when it has changed.</summary>
        public void ShareRecord()
        {
            if (!IsSpawned || !IsOwner || IsBot) return;
            var record = BetRecord.Local();
            if (!record.Equals(betRecord.Value)) betRecord.Value = record;
        }

        public int Ping => ping.Value;

        public bool TeamColorIs(Color32 color)
        {
            var c = teamColor.Value;
            return c.a > 0 && c.r == color.r && c.g == color.g && c.b == color.b;
        }

        /// <summary>Lifted toward white where too dark to read on the dark UI.</summary>
        public Color TextColor => Readable(Color);

        /// <summary>A player colour as text on the dark UI: the dark ones lifted toward white, the bright ones as they are.</summary>
        public static Color Readable(Color c)
        {
            float luminance = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            return luminance < 0.5f ? Color.Lerp(c, Color.white, Mathf.InverseLerp(0.35f, 0f, luminance) * 0.55f + 0.2f) : c;
        }
        public int DrivenModel => modelOverride.Value >= 0 ? modelOverride.Value : carModel.Value;
        public int ColorChoice => colorIndex.Value;
        public bool IsReady => ready.Value;
        public bool IsSpectator => spectator.Value;
        public int Score => score.Value;
        public bool IsInWorld => inWorld.Value;
        public bool InputEnabled => inputEnabled.Value;
        // read every frame by modes and the HUD: the string is made again only when the badge changes
        public string Badge
        {
            get
            {
                var value = badge.Value;
                if (badgeText == null || !value.Equals(badgeSeen))
                {
                    badgeSeen = value;
                    badgeText = value.ToString();
                }
                return badgeText;
            }
        }
        string badgeText;
        Unity.Collections.FixedString32Bytes badgeSeen;
        public int ModeValue => modeValue.Value;
        /// <summary>The last whole lap's time as the host measured it (s); 0: none.</summary>
        public float LastLap => lastLap.Value;
        /// <summary>The fastest lap of this round, or of this stay in the room (s); 0: none.</summary>
        public float BestLap => bestLap.Value;
        /// <summary>Catch-up 0 (none) to 1 (full): a stronger, faster-refilling boost (<see cref="HelpBoostPower"/>).</summary>
        public float ModeHelp => modeHelp.Value / 255f;
        /// <summary>A race's catch-up help, -1 (a leader far ahead: less top speed) to 1 (far behind: more) (<see cref="Modes.RaceCatchUp"/>).</summary>
        public float SpeedHelp => speedHelp.Value / 127f;
        /// <summary>At full <see cref="ModeHelp"/>: extra push, extra refill rate, share of the empty-tank wait cut.</summary>
        public const float HelpBoostPower = 0.2f, HelpBoostRefill = 1f, HelpBoostDelayCut = 0.5f;
        public float BoostNormalized => Net.BoostLevel.Value / (float)CarNetState.BoostSteps;
        public bool IsBoosting => Net.Input.Value.Boost && Net.BoostLevel.Value > 0;
        // asked for before Awake too (a car switched off)
        CarNetState Net => net ? net : net = GetComponent<CarNetState>();
        public bool IsHostPlayer => OwnerClientId == NetworkManager.ServerClientId && !IsBot;
        public bool IsBot => isBot.Value || pendingBot != null;

        public void PrepareBot(BotSetup setup) => pendingBot = setup;

        /// <summary>Key for per-player local settings: Steam id, else name, so it persists across rooms.</summary>
        public string SettingsKey => IsBot ? "bot." + DisplayName : SteamId != 0 ? SteamId.ToString() : "name." + DisplayName;

        public float ScrambledFor => Mathf.Max(0f, scrambledUntil - Time.time);

        // owner: the scramble only swaps left and right (EMP); else throttle turns round too (paint bomb)
        bool scrambleSteerOnly;

        /// <summary>Owner: left and right are swapped by an EMP right now.</summary>
        public bool SteerSwapped => scrambleSteerOnly && ScrambledFor > 0f;

        /// <summary>The controls a scrambled car drives by, whatever device they came from.</summary>
        public static (float throttle, float steer) ScrambleInput(float throttle, float steer, bool steerOnly) =>
            (steerOnly ? throttle : -throttle, -steer);

        public bool TeleportPending => Time.time - lastTeleportRequest < TeleportRetryDelay;

        void Awake()
        {
            car = GetComponent<CarController>();
            net = GetComponent<CarNetState>();
            visuals = GetComponent<CarVisuals>();
            fx = GetComponent<CarFx>();
            localInput = GetComponent<CarInput>();
            lights = GetComponent<CarLights>();
            networkTransform = GetComponent<NetworkTransform>();
            if (!GetComponent<PoliceLights>()) gameObject.AddComponent<PoliceLights>();
            if (!GetComponent<CopTracker>()) gameObject.AddComponent<CopTracker>();
        }

        public override void OnNetworkSpawn()
        {
            bool bot = IsBot;
            car.Simulate = IsOwner;
            if (localInput) localInput.enabled = IsOwner && !bot;

            slot.OnValueChanged += OnSlotChanged;
            spectator.OnValueChanged += OnSpectatorChanged;
            inWorld.OnValueChanged += OnInWorldChanged;
            inputEnabled.OnValueChanged += OnInputEnabledChanged;
            carModel.OnValueChanged += OnLookChanged;
            colorIndex.OnValueChanged += OnLookChanged;
            paintFinish.OnValueChanged += OnLookChanged;
            rimColor.OnValueChanged += OnLookChanged;
            hat.OnValueChanged += OnLookChanged;
            pearlColor.OnValueChanged += OnLookChanged;
            kit.OnValueChanged += OnLookChanged;
            parts.OnValueChanged += OnLookChanged;
            horn.OnValueChanged += OnHornChanged;
            plate.OnValueChanged += OnPlateChanged;
            teamColor.OnValueChanged += OnModeLookChanged;
            modelOverride.OnValueChanged += OnModeLookChanged;
            handling.OnValueChanged += OnHandlingChanged;
            wear.OnValueChanged += OnWearChanged;
            burning.OnValueChanged += OnBurningChanged;
            lostPieces.OnValueChanged += OnLostPiecesChanged;

            if (IsServer && pendingBot != null)
            {
                isBot.Value = true;
                slot.Value = pendingBot.Slot;
                displayName.Value = Truncate(pendingBot.Name);
                ApplyLookChoice(pendingBot.Model, pendingBot.Color);
                if (!GetComponent<BotDriver>()) gameObject.AddComponent<BotDriver>();
            }
            else if (IsServer)
            {
                var approved = SessionManager.Instance ? SessionManager.Instance.GetApprovedPlayer(OwnerClientId) : null;
                slot.Value = approved?.Slot ?? all.Count;
                displayName.Value = Truncate(approved?.Payload.playerName ?? $"Oyuncu {slot.Value + 1}");
                steamId.Value = approved?.Payload.steamId ?? 0;
                if (approved != null)
                {
                    ApplyLookChoice(approved.Payload.carModel, approved.Payload.colorIndex, approved.Payload.paintFinish);
                    ApplyExtras(approved.Payload.rimColor, approved.Payload.hat, approved.Payload.pearlColor);
                    kit.Value = CarKit.Clean(approved.Payload.kit);
                    parts.Value = new CarParts(approved.Payload.parts).Text;
                    ApplyHorn(approved.Payload.horn);
                    plate.Value = CarPlate.Clean(approved.Payload.plate);
                    spectator.Value = approved.Payload.spectator;
                }
            }

            ApplyLook();
            ShowHorn();
            car.SetInWorld(inWorld.Value);
            car.InputEnabled = inputEnabled.Value;
            car.SetHandling(handling.Value);
            OnWearChanged(0, wear.Value);
            car.Burning = burning.Value;
            if (IsOwner && !bot) Local = this;
            // clients pass through host-simulated prop proxies (touches go via PushPropRpc); bump stops left on
            // the default layer struck the ball's kinematic proxy and flipped the car
            if (IsOwner && !IsServer && !bot)
            {
                gameObject.layer = NetworkProp.LocalCarLayer;
                foreach (var c in GetComponentsInChildren<Collider>(true)) c.gameObject.layer = NetworkProp.LocalCarLayer;
            }
            // heavy props ignore the host's copy of a client car (the client reports its touches), light ones don't
            if (IsServer && !IsOwner)
                foreach (var prop in NetworkProp.All) prop.IgnoreRemoteCar(this);
            if (fx) fx.HandlesOwnBumps = false;
            if (IsOwner) car.Impacted += OnImpacted;
            if (IsOwner) car.RemoteBumped += OnRemoteBumped;
            if (IsOwner) car.RemotePushed += OnRemotePushed;
            if (IsOwner) car.Backfired += OnBackfired;
            car.ChassisChanged += OnChassisChanged;

            Register();
            gameObject.name = $"Car_{DisplayName}";

            if (IsServer && GameManager.Instance) GameManager.Instance.OnPlayerSpawned(this);
            Spawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            slot.OnValueChanged -= OnSlotChanged;
            spectator.OnValueChanged -= OnSpectatorChanged;
            inWorld.OnValueChanged -= OnInWorldChanged;
            inputEnabled.OnValueChanged -= OnInputEnabledChanged;
            carModel.OnValueChanged -= OnLookChanged;
            colorIndex.OnValueChanged -= OnLookChanged;
            paintFinish.OnValueChanged -= OnLookChanged;
            rimColor.OnValueChanged -= OnLookChanged;
            hat.OnValueChanged -= OnLookChanged;
            pearlColor.OnValueChanged -= OnLookChanged;
            kit.OnValueChanged -= OnLookChanged;
            parts.OnValueChanged -= OnLookChanged;
            horn.OnValueChanged -= OnHornChanged;
            plate.OnValueChanged -= OnPlateChanged;
            teamColor.OnValueChanged -= OnModeLookChanged;
            modelOverride.OnValueChanged -= OnModeLookChanged;
            handling.OnValueChanged -= OnHandlingChanged;
            wear.OnValueChanged -= OnWearChanged;
            burning.OnValueChanged -= OnBurningChanged;
            lostPieces.OnValueChanged -= OnLostPiecesChanged;
            car.Impacted -= OnImpacted;
            car.RemoteBumped -= OnRemoteBumped;
            car.RemotePushed -= OnRemotePushed;
            car.Backfired -= OnBackfired;
            pushesOut.Clear();
            ClearRespawnGhost();
            car.ChassisChanged -= OnChassisChanged;
            all.Remove(this);
            spectators.Remove(this);
            if (Local == this) Local = null;
            Despawned?.Invoke(this);
        }

        void Update()
        {
            if (!IsSpawned) return;
            // one car a frame, and not before its wheels are made: a body takes several ms to build. The driver's own does not wait
            if (lookDue && (lookNow || lastLookFrame != Time.frameCount && LookSettled && (!visuals || visuals.WheelsReady(DrivenModel, Kit))))
            {
                lastLookFrame = Time.frameCount;
                ApplyLook();
            }
            UpdateRespawnGhost();
            SyncDamage();

            if (IsServer && Time.unscaledTime >= pingRefreshAt)
            {
                pingRefreshAt = Time.unscaledTime + 1f;
                ushort ms = (ushort)Mathf.Clamp(Mathf.RoundToInt(OwnerRoundTripMs()), 0, ushort.MaxValue);
                if (ms != ping.Value) ping.Value = ms;
            }

            if (!IsOwner && car && car.Scrape) car.Scrape.SetRemote(net.Scrape.Value);

            if (IsOwner && !IsBot)
            {
                UpdateChoices();
                if (localInput && localInput.enabled)
                {
                    var state = Muffled(localInput.ReadState());
                    CarNetState.Set(net.Input, state);
                    if (localInput.ReadyPressedThisFrame) ToggleReady();
                    if (CarInput.ResetPressedThisFrame) RespawnRpc();
                }
            }
            if (IsOwner)
            {
                var level = (byte)Mathf.RoundToInt(car.BoostNormalized * CarNetState.BoostSteps);
                CarNetState.Set(net.BoostLevel, level);
                byte scraping = car.Scrape ? car.Scrape.Packed : (byte)0;
                CarNetState.Set(net.Scrape, scraping);
                UpdateHitEchoWindow();
                var gm = GameManager.Instance;
                mirrored = false;
                if (gm && gm.IsSpawned)
                {
                    var rules = gm.Rules;
                    float power = rules.BoostPowerScale, refill = rules.BoostRefillScale;
                    float delay = rules.BoostDelaySeconds;
                    bool inRound = gm.State is GameState.Countdown or GameState.Playing;
                    if (inRound && gm.Mutator == RoundMutator.EndlessBoost)
                    {
                        refill *= 6f;
                        delay = 0;
                    }
                    if (inRound && gm.IsTrailing(this))
                    {
                        power *= 1.25f;
                        refill *= 1.5f;
                    }
                    float help = inRound ? ModeHelp : 0f;
                    if (help > 0f)
                    {
                        power *= 1f + HelpBoostPower * help;
                        refill *= 1f + HelpBoostRefill * help;
                        delay *= 1f - HelpBoostDelayCut * help;
                    }
                    car.SetBoostRules(power, refill, delay);
                    car.EaseTopSpeed(inRound ? Modes.RaceCatchUp.TopSpeedShare(SpeedHelp) : 1f, Time.deltaTime);
                    var twist = inRound ? gm.Mutator : RoundMutator.None;
                    ApplyTwist(twist);
                    mirrored = inRound && twist == RoundMutator.MirrorSteer && !IsBot;
                    bool muffle = gm.Mode && gm.State is GameState.Countdown or GameState.Playing && gm.Mode.AllowsMuffle(this);
                    car.SetMuffleRules(muffle, rules.MuffleSecondsValue, rules.MuffleRefillValue);
                }
            }

            else
            {
                // a proxy drives itself for a moment around a touch (CarController.Loose), by the same rules as its owner's car
                var gm = GameManager.Instance;
                if (gm && gm.IsSpawned)
                    ApplyTwist(gm.State is GameState.Countdown or GameState.Playing ? gm.Mutator : RoundMutator.None);
            }

            // proxies use it to animate the steering wheels, and around a touch to drive
            var current = net.Input.Value;
            // EMP: left and right swapped; bots are owned by the host and get it too
            bool scrambled = IsOwner && Time.time < scrambledUntil;
            float throttle = current.Throttle, steer = current.Steer;
            if (scrambled) (throttle, steer) = ScrambleInput(throttle, steer, scrambleSteerOnly);
            if (IsOwner && mirrored) steer = -steer;
            bool handbrake = current.Handbrake;
            if (IsOwner) PublishApplied(current, throttle, steer);
            else if (net.AppliedDiffers.Value)
            {
                var applied = net.Applied.Value;
                throttle = applied.Throttle;
                steer = applied.Steer;
                handbrake = applied.Handbrake;
            }
            car.SetInput(throttle, steer, handbrake, current.Boost, current.Burnout);
            if (!lights) lights = GetComponent<CarLights>();
            if (lights)
            {
                lights.AutoHeadlights = IsBot;
                lights.ApplyState(current);
            }
            car.SetProxyBoosting(IsBoosting && InputEnabled);
            car.SetProxyMuffled(current.Muffle);
            if (!IsOwner) car.SetProxyDrivetrain(net.Drivetrain.Value);
        }

        void ApplyTwist(RoundMutator twist)
        {
            var gm = GameManager.Instance;
            car.SteadyInAir = gm && gm.State is GameState.Countdown or GameState.Playing && gm.Mode is Modes.RaceMode;
            car.SetRoundTwist(twist == RoundMutator.LowGravity ? 0.4f : 1f, twist == RoundMutator.Ice ? 0.45f : 1f,
                twist == RoundMutator.Turbo ? 1.5f : 1f);
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner || Time.unscaledTime < drivetrainSendAt) return;
            drivetrainSendAt = Time.unscaledTime + .05f;
            CarNetState.Set(net.Drivetrain, CarDrivetrainState.Capture(car));
        }

        CarInputState Muffled(CarInputState state)
        {
            car.SetMuffleInput(state.Muffle);
            return state.WithMuffle(car.IsMuffled);
        }

        public CarInputState InputState => Net.Input.Value;

        /// <summary>Throttle, steering and handbrake as this car applies them (after scrambles, mirroring and locked controls); boost as sent.</summary>
        public CarInputState AppliedInput
        {
            get
            {
                var raw = Net.Input.Value;
                if (!InputEnabled) return new CarInputState(0f, 0f, false, false);
                return net.AppliedDiffers.Value ? net.Applied.Value : new CarInputState(raw.Throttle, raw.Steer, raw.Handbrake, raw.Boost);
            }
        }

        // owner: tells proxies the controls its car really applies where they are not the keys it sends
        void PublishApplied(CarInputState raw, float throttle, float steer)
        {
            bool enabled = car.InputEnabled;
            var applied = enabled
                ? new CarInputState(throttle, steer, raw.Handbrake, raw.Boost)
                : new CarInputState(0f, 0f, false, false);
            bool differs = !applied.Equals(new CarInputState(raw.Throttle, raw.Steer, raw.Handbrake, raw.Boost));
            if (differs) CarNetState.Set(net.Applied, applied);
            CarNetState.Set(net.AppliedDiffers, differs);
        }

        public const float RevealSeconds = 6f;
        float revealedUntil = float.NegativeInfinity;

        /// <summary>Seconds this car stays given away by an exhaust bang, 0 when hidden.</summary>
        public float RevealedFor => Mathf.Max(0f, revealedUntil - Time.time);

        public static event Action<NetworkPlayer> ExhaustBanged;

        void OnBackfired() => BackfireRpc(transform.position);

        // tank ran dry with the exhaust held shut
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        void BackfireRpc(Vector3 position)
        {
            if (!Finite(position)) return;
            Audio.SoundBank.PlayAt(Audio.SoundBank.Backfire, transform.position, 1f);
            if (fx) fx.Pop(1f, sound: false);
            revealedUntil = Time.time + RevealSeconds;
            ExhaustBanged?.Invoke(this);
        }

        /// <summary>Server: silently reveals this car for a while (traffic hunt hider who slowed too long).</summary>
        public void Reveal(float seconds)
        {
            if (IsServer) RevealRpc(seconds);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RevealRpc(float seconds)
        {
            if (!float.IsFinite(seconds)) return;
            revealedUntil = Mathf.Max(revealedUntil, Time.time + Mathf.Clamp(seconds, 0f, 30f));
        }

        public void PlayCaught()
        {
            if (IsServer) CaughtRpc(transform.position);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void CaughtRpc(Vector3 position)
        {
            if (!Finite(position)) return;
            if (this == Local)
            {
                Audio.SoundBank.Play2D(Audio.SoundBank.Scare, 1f);
                CameraShake.Add(1f);
            }
            else Audio.SoundBank.PlayAt(Audio.SoundBank.Scare, position, 0.8f);
            CreatureMotion.BiteNear(position);
        }

        const float MaxImpact = 60f;      // m/s
        const float MaxKnock = 40f;       // m/s of velocity change per weapon hit
        const float MaxSpin = 12f;        // rad/s of yaw per weapon hit

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        void OnImpacted(in ImpactEvent e)
        {
            // a hard crash of the player's own car rings in the ears
            if (this == Local) Audio.CrashDeafen.Crash(e.equivalent);
            var by = e.otherCar ? e.otherCar.GetComponent<NetworkPlayer>() : null;
            var onCar = e;
            onCar.normal = transform.InverseTransformDirection(e.normal);
            onCar.ToNetwork(out ushort normal, out byte slide, out byte speed, out byte surface, out byte kind);
            // where on the car, not in the world: the others see it a little elsewhere
            HitFxRpc(transform.InverseTransformPoint(e.point), e.equivalent, by ? by.NetworkObjectId : ulong.MaxValue,
                by ? car.LastHitTheirSpeed : 0f, by ? car.LastHitMySpeed : 0f, normal, slide, speed, surface, kind);
        }

        const float MaxCarHitDistance = 20f;   // m between the two cars on the host, margin for lag
        const float MinHitRelayInterval = 0.15f; // s per pair of cars
        const float MinPushRelayInterval = 0.05f;

        // host: last relay times per other car, floods are dropped
        readonly Dictionary<NetworkPlayer, float> lastHitRelay = new();
        readonly Dictionary<NetworkPlayer, float> lastPushRelay = new();
        float nextEchoWindowUpdate;

        static bool Throttled(Dictionary<NetworkPlayer, float> last, NetworkPlayer victim, float interval)
        {
            float now = Time.unscaledTime;
            if (last.TryGetValue(victim, out float at) && now - at < interval) return true;
            last[victim] = now;
            return false;
        }

        // sets CarController.HitEchoWindow from the slowest reply among the other cars
        void UpdateHitEchoWindow()
        {
            if (Time.unscaledTime < nextEchoWindowUpdate) return;
            nextEchoWindowUpdate = Time.unscaledTime + 0.5f;
            float slowest = 0f;
            foreach (var p in all)
                if (p != this && !p.IsOwner && p.networkTransform is CarNetworkTransform other)
                    slowest = Mathf.Max(slowest, other.ReplyLag);
            car.HitEchoWindow = Mathf.Clamp(slowest + 0.2f, 0.4f, 1.2f);
        }

        // the victim's machine shows this car in the past and may never see the crash, so the shove goes via the host
        void OnRemoteBumped(CarController other, CarController.Shove shove, Vector3 point)
        {
            var victim = other ? other.GetComponent<NetworkPlayer>() : null;
            if (!victim || victim == this || !victim.IsSpawned) return;
            // predict at once so the proxy doesn't stand like a wall
            if (victim.networkTransform is CarNetworkTransform prediction) prediction.PredictCrash(shove.Push);
            CarHitServerRpc(victim.NetworkObject, shove.Push, shove.Yaw, point, shove.Impact, shove.IntoMe, shove.IntoThem);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void CarHitServerRpc(NetworkObjectReference victimReference, Vector3 push, float yaw, Vector3 point, float impact,
            float intoVictim, float victimInto)
        {
            if (!victimReference.TryGet(out NetworkObject victimObject)
                || !victimObject.TryGetComponent(out NetworkPlayer victim) || victim == this) return;
            if (!Finite(push) || !Finite(point) || !float.IsFinite(yaw) || !float.IsFinite(impact)
                || !float.IsFinite(intoVictim) || !float.IsFinite(victimInto)) return;
            if (!IsInWorld || !victim.IsInWorld) return;
            if (Vector3.Distance(transform.position, victim.transform.position) > MaxCarHitDistance) return;
            if (Throttled(lastHitRelay, victim, MinHitRelayInterval)) return;

            var shove = new CarController.Shove
            {
                Push = Vector3.ClampMagnitude(push, MaxKnock),
                Yaw = Mathf.Clamp(yaw, -MaxSpin, MaxSpin),
                Impact = Mathf.Clamp(impact, 0f, MaxImpact),
                IntoMe = Mathf.Clamp(intoVictim, 0f, MaxImpact),
                IntoThem = Mathf.Clamp(victimInto, 0f, MaxImpact),
            };
            if (victim.IsOwner) victim.ApplyCarHit(this, shove, point);
            else victim.CarHitRpc(NetworkObjectId, shove.Push, shove.Yaw, point, shove.Impact, shove.IntoMe, shove.IntoThem);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void CarHitRpc(ulong byObjectId, Vector3 push, float yaw, Vector3 point, float impact, float intoMe, float intoThem)
        {
            var by = GameManager.FindPlayer(byObjectId);
            if (!by) return;
            ApplyCarHit(by, new CarController.Shove { Push = push, Yaw = yaw, Impact = impact, IntoMe = intoMe, IntoThem = intoThem }, point);
        }

        const float PushSendInterval = 0.1f;   // s
        const float MaxPushPerMessage = 10f;   // m/s of velocity change

        readonly Dictionary<NetworkPlayer, Vector3> pushesOut = new();
        float nextPushSend;

        // shown on the proxy at once, summed and sent every PushSendInterval (SendPushes)
        void OnRemotePushed(CarController other, Vector3 velocityChange)
        {
            var victim = other ? other.GetComponent<NetworkPlayer>() : null;
            if (!victim || victim == this || !victim.IsSpawned) return;
            if (victim.networkTransform is CarNetworkTransform prediction) prediction.Predict(velocityChange);
            pushesOut[victim] = pushesOut.TryGetValue(victim, out Vector3 sum) ? sum + velocityChange : velocityChange;
        }

        void SendPushes()
        {
            if (pushesOut.Count == 0 || Time.time < nextPushSend) return;
            nextPushSend = Time.time + PushSendInterval;
            foreach (var pair in pushesOut)
                if (pair.Key && pair.Key.IsSpawned)
                    CarPushServerRpc(pair.Key.NetworkObject, Vector3.ClampMagnitude(pair.Value, MaxPushPerMessage));
            pushesOut.Clear();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void CarPushServerRpc(NetworkObjectReference victimReference, Vector3 velocityChange)
        {
            if (!victimReference.TryGet(out NetworkObject victimObject)
                || !victimObject.TryGetComponent(out NetworkPlayer victim) || victim == this) return;
            if (!Finite(velocityChange) || !IsInWorld || !victim.IsInWorld) return;
            if (Vector3.Distance(transform.position, victim.transform.position) > MaxCarHitDistance) return;
            if (Throttled(lastPushRelay, victim, MinPushRelayInterval)) return;
            velocityChange = Vector3.ClampMagnitude(velocityChange, MaxPushPerMessage);
            if (victim.IsOwner) victim.ApplyCarPush(this, velocityChange);
            else victim.CarPushRpc(NetworkObjectId, velocityChange);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void CarPushRpc(ulong byObjectId, Vector3 velocityChange) => ApplyCarPush(GameManager.FindPlayer(byObjectId), velocityChange);

        void ApplyCarPush(NetworkPlayer by, Vector3 velocityChange)
        {
            if (by && by.car && Finite(velocityChange)) car.ApplyRemotePush(by.car, velocityChange, TripFrom(by));
        }

        void ApplyCarHit(NetworkPlayer by, CarController.Shove shove, Vector3 point)
        {
            if (!by || !by.car || !Finite(point) || !Finite(shove.Push)) return;
            car.ApplyRemoteShove(by.car, shove, point, TripFrom(by));
        }

        static float TripFrom(NetworkPlayer other) => other.networkTransform is CarNetworkTransform proxy ? proxy.OneWay : 0f;

        // another machine's crash with this machine's own car, which shows a gap here: not felt (ApplyRemoteShove), so not heard either
        static bool AcrossGap(NetworkPlayer reporter, NetworkPlayer hitBy, float equivalent)
        {
            if (!hitBy || hitBy != Local || reporter.IsOwner || !hitBy.car || !reporter.car) return false;
            // two equal cars: the equivalent speed is the closing speed / √2 (ImpactEvent.EquivalentSpeed)
            return ContactGap.CrashShare(hitBy.car.GapAtReport(reporter.car, TripFrom(reporter)), equivalent * 1.414f) <= 0f;
        }

        // only the owner or host may send; bounded on arrival since a NaN or huge impact would break dents and shake for good
        [Rpc(SendTo.Everyone)]
        void HitFxRpc(Vector3 point, float impact, ulong byObjectId, float theirSpeed, float mySpeed,
            ushort normal, byte slide, byte speed, byte surface, byte kind, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId && sender != NetworkManager.ServerClientId) return;
            if (!ImpactEvent.TryFromNetwork(point, impact, normal, slide, speed, surface, kind, MaxImpact, out var e)) return;
            e.point = transform.TransformPoint(e.point);
            e.normal = transform.TransformDirection(e.normal);
            var by = byObjectId != ulong.MaxValue ? GameManager.FindPlayer(byObjectId) : null;
            if (by == this) by = null;
            // a touch (CarController.CarTouch) is no collision to the modes
            if (IsServer && by && e.speed >= ImpactEvent.MinSpeed && float.IsFinite(theirSpeed) && float.IsFinite(mySpeed))
                CarsCollided?.Invoke(this, by, Mathf.Clamp(theirSpeed, 0f, MaxImpact), Mathf.Clamp(mySpeed, 0f, MaxImpact));
            PlayImpactHere(e, by);
        }

        void PlayImpactHere(ImpactEvent e, NetworkPlayer by)
        {
            if (by && by.car)
            {
                e.otherCar = by.car;
                var visuals = by.car.GetComponent<CarVisuals>();
                if (visuals) e.otherColor = visuals.Color;
            }
            if (by && by.car && e.other == ImpactOther.Car && (AcrossGap(this, by, e.equivalent) || IsCarCrashEcho(by, e.equivalent)))
            {
                if (fx) fx.PlayDent(e);
                return;
            }
            if (fx) fx.PlayHit(e);
            ImpactFeel.Play(e, ImpactFeel.ViewerOf(this, by), gave: by && ImpactFeel.Watches(by));
        }

        // each owner reports the same crash, so it arrives twice; both cars dent but sound, sparks and shake play once
        // (twice would stack trauma, which shakes as its square)
        static readonly Dictionary<(ulong, ulong), (float time, float equivalent)> lastCarCrash = new();
        const float CarCrashEchoMin = 0.5f, CarCrashEchoMax = 1.2f;
        // a repeat this much harder counts as a new crash
        const float CarCrashEchoHarder = 1.5f;

        bool IsCarCrashEcho(NetworkPlayer by, float equivalent)
        {
            ulong a = NetworkObjectId, b = by.NetworkObjectId;
            var key = a < b ? (a, b) : (b, a);
            float now = Time.time;
            // the other side's report takes about a round trip
            float window = Mathf.Clamp(Mathf.Max(car.HitEchoWindow, by.car.HitEchoWindow), CarCrashEchoMin, CarCrashEchoMax);
            if (lastCarCrash.TryGetValue(key, out var last) && now - last.time < window
                && equivalent <= last.equivalent * CarCrashEchoHarder)
                return true;
            if (lastCarCrash.Count > 64) PruneCarCrashes(now);
            lastCarCrash[key] = (now, equivalent);
            return false;
        }

        static readonly List<(ulong, ulong)> staleCarCrashes = new();

        static void PruneCarCrashes(float now)
        {
            staleCarCrashes.Clear();
            foreach (var pair in lastCarCrash)
                if (now - pair.Value.time > CarCrashEchoMax) staleCarCrashes.Add(pair.Key);
            foreach (var key in staleCarCrashes) lastCarCrash.Remove(key);
        }

        /// <summary>Server: sparks, sound and dent on every machine for a weapon hit.</summary>
        public void PlayHitEverywhere(Vector3 point, float impact, ImpactSurface surface = ImpactSurface.MetalCar)
        {
            if (!IsServer) return;
            var e = ImpactEvent.Legacy(point, impact);
            e.surface = surface;
            e.zone = ImpactEvent.ZoneOf(car, point);
            e.ToNetwork(out ushort normal, out byte slide, out byte speed, out byte packedSurface, out byte kind);
            HitFxRpc(point, impact, ulong.MaxValue, 0f, 0f, normal, slide, speed, packedSurface, kind);
        }

        /// <summary>Server: weapon knock, applied by the owner; <paramref name="refillBoost"/> fills the tank (nitro).</summary>
        public void Knock(Vector3 velocityChange, float yawChange, float keepSpeed = 1f, bool refillBoost = false)
        {
            if (!IsServer) return;
            if (IsOwner) ApplyKnock(velocityChange, yawChange, keepSpeed, refillBoost);
            else KnockRpc(velocityChange, yawChange, keepSpeed, refillBoost);
        }

        /// <summary>Server: rocket or mine blast at a world point; sent in car space so it hits the same hull spot on the owner's machine.</summary>
        public void Blast(Vector3 point, Vector3 velocityChange, float keepSpeed = 1f)
        {
            if (!IsServer) return;
            Vector3 local = transform.InverseTransformPoint(point);
            if (IsOwner) ApplyBlast(local, velocityChange, keepSpeed);
            else BlastRpc(local, velocityChange, keepSpeed);
        }

        public void SettleAfterMine()
        {
            if (!IsServer) return;
            if (IsOwner) car.SettleAfterMine();
            else SettleAfterMineRpc();
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void SettleAfterMineRpc() => car.SettleAfterMine();

        /// <summary>Server: adds (or with a negative share, drains) a share of a full tank.</summary>
        public void AddBoost(float share)
        {
            if (!IsServer) return;
            if (IsOwner) car.AddBoost(Mathf.Clamp(share, -1f, 1f));
            else AddBoostRpc(share);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void AddBoostRpc(float share)
        {
            if (float.IsFinite(share)) car.AddBoost(Mathf.Clamp(share, -1f, 1f));
        }

        /// <summary>Server: reverses the controls (paint bomb), or with <paramref name="steerOnly"/> only swaps left and right (EMP).</summary>
        public void Scramble(float seconds, bool steerOnly = false)
        {
            if (!IsServer) return;
            if (IsOwner) ApplyScramble(seconds, steerOnly);
            else ScrambleRpc(seconds, steerOnly);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void ScrambleRpc(float seconds, bool steerOnly) => ApplyScramble(seconds, steerOnly);

        void ApplyScramble(float seconds, bool steerOnly)
        {
            if (!float.IsFinite(seconds)) return;
            scrambledUntil = Time.time + Mathf.Clamp(seconds, 0f, 10f);
            scrambleSteerOnly = steerOnly;
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void KnockRpc(Vector3 velocityChange, float yawChange, float keepSpeed, bool refillBoost) =>
            ApplyKnock(velocityChange, yawChange, keepSpeed, refillBoost);

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void BlastRpc(Vector3 localPoint, Vector3 velocityChange, float keepSpeed) => ApplyBlast(localPoint, velocityChange, keepSpeed);

        void ApplyBlast(Vector3 localPoint, Vector3 velocityChange, float keepSpeed)
        {
            if (!Finite(localPoint) || !Finite(velocityChange) || !float.IsFinite(keepSpeed)) return;
            car.ApplyBlast(Vector3.ClampMagnitude(localPoint, 6f), Vector3.ClampMagnitude(velocityChange, MaxKnock), Mathf.Clamp01(keepSpeed));
        }

        void ApplyKnock(Vector3 velocityChange, float yawChange, float keepSpeed, bool refillBoost)
        {
            if (!Finite(velocityChange) || !float.IsFinite(yawChange) || !float.IsFinite(keepSpeed)) return;
            car.ApplyKnock(Vector3.ClampMagnitude(velocityChange, MaxKnock), Mathf.Clamp(yawChange, -MaxSpin, MaxSpin),
                Mathf.Clamp01(keepSpeed));
            if (refillBoost) car.RefillBoost();
        }

        public void PlayExplosion()
        {
            if (IsServer) ExplosionFxRpc();
        }

[Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ExplosionFxRpc()
        {
            if (fx) fx.PlayExplosion();
            if (Local && Vector3.Distance(Local.transform.position, transform.position) < 25f)
                CameraShake.Add(IsOwner ? 0.9f : 0.5f);
        }

        /// <summary>Server: the car goes up and comes apart on every machine; it stays where it is, a burning shell, until <see cref="MakeWhole"/>.</summary>
        public void BlowApart()
        {
            if (!IsServer) return;
            ExplosionFxRpc();
            BlowApartRpc();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void BlowApartRpc()
        {
            if (car && car.TryGetComponent(out CarDamage damage)) damage.BlowApart();
        }

        /// <summary>Server: the car as new on every machine, mid-round.</summary>
        public void MakeWhole()
        {
            if (IsServer) MakeWholeRpc();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void MakeWholeRpc()
        {
            if (car && car.TryGetComponent(out CarDamage damage)) damage.Repair();
        }

        void OnSlotChanged(int previous, int current)
        {
            LookChanged();
            all.Sort((a, b) => a.Slot.CompareTo(b.Slot));
        }

        void OnInWorldChanged(bool previous, bool current) => car.SetInWorld(current);

        void OnInputEnabledChanged(bool previous, bool current) => car.InputEnabled = current;

        void OnHandlingChanged(CarHandling previous, CarHandling current) => car.SetHandling(current);

        void OnWearChanged(uint previous, uint current)
        {
            var w = WearOf(current);
            car.SetWear(w.x, w.y, w.z, w.w);
        }

        void OnBurningChanged(bool previous, bool current) => car.Burning = current;

        public bool Burning => burning.Value;

        /// <summary>Host: sets the car on fire or puts it out (flames and smoke only; GameManager puts it out between rounds).</summary>
        public void SetBurning(bool value)
        {
            if (IsServer && burning.Value != value) burning.Value = value;
        }

        static Vector4 WearOf(uint packed) => new((packed & 0xFF) / 255f, ((packed >> 8) & 0xFF) / 255f,
            ((packed >> 16) & 0xFF) / 255f, ((packed >> 24) & 0xFF) / 255f);

        /// <summary>Crash damage 0..1 as front (engine), rear, left, right.</summary>
        public Vector4 Wear => WearOf(wear.Value);

        public void SetWear(float front = 0f, float rear = 0f, float left = 0f, float right = 0f)
        {
            if (!IsServer) return;
            static uint Byte(float v) => (uint)Mathf.RoundToInt(Mathf.Clamp01(float.IsFinite(v) ? v : 0f) * 255f);
            uint packed = Byte(front) | Byte(rear) << 8 | Byte(left) << 16 | Byte(right) << 24;
            if (packed != wear.Value) wear.Value = packed;
        }

        // new chassis, new bump stops
        void OnChassisChanged()
        {
            if (IsServer && !IsOwner)
                foreach (var prop in NetworkProp.All) prop.IgnoreRemoteCar(this);
        }

        void OnLookChanged<T>(T previous, T current) => LookChanged();

        // a mode's model and team colour, which change for everyone in the same moment: the driver's own car is built once for both, at
        // the next Update; the others' a frame apart
        void OnModeLookChanged<T>(T previous, T current)
        {
            lookNow |= Local == this;
            LookChanged();
            lookSettlesAt = 0f;
        }

        /// <summary>Has the wheels this player's kit puts on a model made ahead, a little each call; true when nothing is left to do.</summary>
        public bool WarmModel(int model) => !visuals || visuals.WheelsReady(model, Kit);

        bool lookDue, lookNow;
        // someone else trying one rim after another in the garage: their car is built here for the one they stop at, not for each
        const float LookSettle = 0.4f;   // s
        float lookSettlesAt;

        bool LookSettled => Local == this || Time.unscaledTime >= lookSettlesAt || visuals && !visuals.Rebuilds(DrivenModel, Kit, WornParts);
        static int lastLookFrame = -1;

        // the choices come one by one (model, paint, rims, hat, kit), each with its own change: the car is built once for all of
        // them, in Update of the same frame (the next ones when other cars are due too)
        void LookChanged()
        {
            lookSettlesAt = Time.unscaledTime + LookSettle;
            if (isActiveAndEnabled) lookDue = true;
            else ApplyLook();
        }

        void OnHornChanged(sbyte previous, sbyte current) => ShowHorn();

        void ShowHorn()
        {
            if (!lights) lights = GetComponent<CarLights>();
            if (lights) lights.HornStyle = Horn;
        }

        /// <summary>Owner: picks the horn (garage); kept in the profile and sent to everyone. Unlike the look it never rebuilds the car.</summary>
        public void ChangeHorn(int choice)
        {
            if (!IsOwner) return;
            PlayerProfile.Horn = choice;
            ChangeHornRpc(choice);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void ChangeHornRpc(int choice)
        {
            if (!TakeLookToken()) return;
            ApplyHorn(choice);
        }

        void ApplyHorn(int choice) => horn.Value = (sbyte)(choice >= 0 && choice < Audio.SoundBank.HornChoices.Length ? choice : -1);

        void OnPlateChanged(FixedString32Bytes previous, FixedString32Bytes current)
        {
            if (visuals) visuals.SetPlate(Plate);
        }

        /// <summary>Owner: the text of the number plates; kept in the profile and sent to everyone. It does not rebuild the car.</summary>
        public void ChangePlate(string text)
        {
            if (!IsOwner) return;
            PlayerProfile.Plate = text;
            ChangePlateRpc(PlayerProfile.Plate);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void ChangePlateRpc(FixedString32Bytes text)
        {
            if (!TakeLookToken()) return;
            plate.Value = CarPlate.Clean(text.ToString());
        }

        void ApplyLook()
        {
            lookDue = lookNow = false;
            car.SetColor(Color);
            if (!visuals) return;
            visuals.SetLook(new CarVisuals.Look
            {
                model = DrivenModel, color = Color, finish = Finish, rimColor = RimColor, hat = Hat,
                pearlTint = PearlTint(PearlColor), kit = Kit, parts = WornParts, plate = Plate,
            });
        }

        /// <summary>No markup, invisible or control characters; at most 24 characters and 60 UTF-8 bytes (fits FixedString64Bytes).</summary>
        public static FixedString64Bytes Truncate(string name) => new(SafeName(name));

        public static string SafeName(string name)
        {
            string clean = RoomChat.Clean((name ?? string.Empty).Replace('<', ' ').Replace('>', ' '));
            var result = new System.Text.StringBuilder();
            int bytes = 0, characters = 0;
            for (int i = 0; i < clean.Length && characters < 24; i++)
            {
                int length = char.IsHighSurrogate(clean[i]) && i + 1 < clean.Length ? 2 : 1;
                string piece = clean.Substring(i, length);
                int size = System.Text.Encoding.UTF8.GetByteCount(piece);
                if (bytes + size > 60) break;
                result.Append(piece);
                bytes += size;
                characters++;
                i += length - 1;
            }
            string safe = result.ToString().Trim();
            return safe.Length > 0 ? safe : "Oyuncu";
        }

        void Register()
        {
            all.Remove(this);
            spectators.Remove(this);
            if (IsSpectator)
            {
                spectators.Add(this);
                return;
            }
            all.Add(this);
            all.Sort((a, b) => a.Slot.CompareTo(b.Slot));
        }

        void OnSpectatorChanged(bool before, bool now)
        {
            Register();
            // the host puts the car away, or back in the park like someone just come in
            if (IsServer && GameManager.Instance) GameManager.Instance.OnPlayerSpawned(this);
        }

        /// <summary>Owner, in the room between matches: watch the matches (or drive in them again).</summary>
        public void RequestSpectator(bool value)
        {
            if (IsOwner && !IsBot) SpectatorRpc(value);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void SpectatorRpc(bool value)
        {
            if (IsBot || !GameManager.Instance || GameManager.Instance.State != GameState.Lobby) return;
            ready.Value = false;
            score.Value = 0;
            spectator.Value = value;
        }

        public void ToggleReady()
        {
            if (IsOwner) ToggleReadyRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void ToggleReadyRpc()
        {
            if (GameManager.Instance && GameManager.Instance.State == GameState.Lobby)
                ready.Value = !ready.Value;
        }

        public void ChangeLook(int model, int color) => ChangeLook(model, color, ChosenFinish);

        public void ChangeLook(int model, int color, int finish)
        {
            if (!IsOwner) return;
            PlayerProfile.CarModel = model;
            PlayerProfile.ColorIndex = color;
            PlayerProfile.Finish = finish;
            bool other = model != ChosenModel;
            if (ChoicesCount) lookChoice.Choose(CleanLook(model, color, finish), Time.unscaledTime);
            ChangeLookRpc(model, color, finish);
            // another car comes with the parts last put on it
            if (other) SendParts(PlayerProfile.PartsOf(model));
        }

        // the owner's own choices on their way to the host. Garage screens show these: read from the network values they would name
        // the car from before the click, and the next step would start from that one
        PendingChoice<(int model, int color, int finish)> lookChoice;
        PendingChoice<(int rim, int hat, int pearl)> extrasChoice;
        PendingChoice<int> kitChoice;
        PendingChoice<CarParts> partsChoice;

        (int model, int color, int finish) ChosenLook => lookChoice.Shown((CarModel, ColorChoice, (int)Finish));
        (int rim, int hat, int pearl) ChosenExtras => extrasChoice.Shown((RimColor, Hat, PearlColor));

        /// <summary>As the owner last chose it, even before the host has put it in force (on other machines the host's value).</summary>
        public int ChosenModel => ChosenLook.model;
        public int ChosenColor => ChosenLook.color;
        public int ChosenFinish => ChosenLook.finish;
        public int ChosenRim => ChosenExtras.rim;
        public int ChosenHat => ChosenExtras.hat;
        public int ChosenPearl => ChosenExtras.pearl;

        // the host takes them in the room only
        static bool ChoicesCount => GameManager.Instance && GameManager.Instance.State == GameState.Lobby;

        /// <summary>Owner: a choice the host did not take (too many at once) is sent again, so the car everyone sees is the one named here.</summary>
        void UpdateChoices()
        {
            if (!ChoicesCount)
            {
                lookChoice.Drop();
                extrasChoice.Drop();
                kitChoice.Drop();
                partsChoice.Drop();
                return;
            }
            float now = Time.unscaledTime;
            var look = ChosenLook;
            if (lookChoice.SayAgain((CarModel, ColorChoice, (int)Finish), now)) ChangeLookRpc(look.model, look.color, look.finish);
            var extras = ChosenExtras;
            if (extrasChoice.SayAgain((RimColor, Hat, PearlColor), now)) ChangeExtrasRpc(extras.rim, extras.hat, extras.pearl);
            if (kitChoice.Waiting)
            {
                int packed = kitChoice.Shown(0);
                if (kitChoice.SayAgain(kit.Value, now)) ChangeKitRpc(packed);
            }
            if (partsChoice.Waiting)
            {
                var chosen = partsChoice.Shown(default);
                if (partsChoice.SayAgain(Parts, now)) ChangePartsRpc(chosen.Text);
            }
        }

        void SendParts(CarParts value)
        {
            if (ChoicesCount) partsChoice.Choose(value, Time.unscaledTime);
            ChangePartsRpc(value.Text);
        }

        public void ChangeExtras(int rim, int hatIndex) => ChangeExtras(rim, hatIndex, ChosenPearl);

        public void ChangeExtras(int rim, int hatIndex, int pearl)
        {
            if (!IsOwner) return;
            PlayerProfile.RimColor = rim;
            PlayerProfile.Hat = hatIndex;
            PlayerProfile.PearlColor = pearl;
            if (ChoicesCount) extrasChoice.Choose(CleanExtras(rim, hatIndex, pearl), Time.unscaledTime);
            ChangeExtrasRpc(rim, hatIndex, pearl);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void ChangeExtrasRpc(int rim, int hatIndex, int pearl)
        {
            if (!GameManager.Instance || GameManager.Instance.State != GameState.Lobby) return;
            if (!TakeLookToken()) return;
            ApplyExtras(rim, hatIndex, pearl);
        }

        void ApplyExtras(int rim, int hatIndex, int pearl)
        {
            var clean = CleanExtras(rim, hatIndex, pearl);
            rimColor.Value = (sbyte)clean.rim;
            hat.Value = (sbyte)clean.hat;
            pearlColor.Value = (sbyte)clean.pearl;
        }

        static (int rim, int hat, int pearl) CleanExtras(int rim, int hatIndex, int pearl) => (
            rim >= 0 && rim < CarVisuals.RimColors.Length ? rim : -1,
            hatIndex >= 0 && hatIndex < CarVisuals.HatIds.Length ? hatIndex : -1,
            pearl >= 0 && pearl < PaintColors.Length ? pearl : -1);

        /// <summary>Owner: the garage add-ons (CarKit); kept in the profile and sent to everyone (lobby only).</summary>
        public void ChangeKit(CarKit value)
        {
            if (!IsOwner) return;
            PlayerProfile.Kit = value;
            if (ChoicesCount) kitChoice.Choose(CarKit.Clean(value.Packed), Time.unscaledTime);
            ChangeKitRpc(value.Packed);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void ChangeKitRpc(int packed)
        {
            if (!GameManager.Instance || GameManager.Instance.State != GameState.Lobby) return;
            if (!TakeLookToken()) return;
            kit.Value = CarKit.Clean(packed);
        }

        /// <summary>Owner: the modelled parts of the car now driven; kept with that car in the profile and sent to everyone (lobby only).</summary>
        public void ChangeParts(CarParts value) => ChangeParts(ChosenModel, value);

        /// <summary>The same for a car only just chosen, whose index has not come back from the host yet.</summary>
        public void ChangeParts(int model, CarParts value)
        {
            if (!IsOwner) return;
            PlayerProfile.SetParts(model, value);
            SendParts(value);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void ChangePartsRpc(FixedString512Bytes text)
        {
            if (!GameManager.Instance || GameManager.Instance.State != GameState.Lobby) return;
            if (!TakeLookToken()) return;
            parts.Value = new CarParts(text.ToString()).Text;
        }

        // host-side token bucket: each look change rebuilds the car on every machine, so spamming is held to one a second
        const float LookChangesPerMinute = 60f;
        float lookTokens = LookChangesPerMinute;
        float lookTokensAt;

        bool TakeLookToken()
        {
            float now = Time.unscaledTime;
            lookTokens = Mathf.Min(LookChangesPerMinute, lookTokens + (now - lookTokensAt) * (LookChangesPerMinute / 60f));
            lookTokensAt = now;
            if (lookTokens < 1f) return false;
            lookTokens -= 1f;
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void ChangeLookRpc(int model, int color, int finish)
        {
            if (!GameManager.Instance || GameManager.Instance.State != GameState.Lobby) return;
            if (!TakeLookToken()) return;
            ApplyLookChoice(model, color, finish);
        }

        void ApplyLookChoice(int model, int color, int finish = 0)
        {
            var look = CleanLook(model, color, finish);
            paintFinish.Value = (byte)look.finish;
            carModel.Value = (byte)look.model;
            colorIndex.Value = (sbyte)look.color;
        }

        (int model, int color, int finish) CleanLook(int model, int color, int finish)
        {
            var library = visuals ? visuals.Library : null;
            // mode-only models (the night hunt's creature) can't be picked
            return (library ? library.Selectable(library.Clamp(model)) : 0,
                color >= 0 && color < PaintColors.Length ? color : PlayerProfile.AutoColor,
                finish >= 0 && finish < CarVisuals.FinishCount ? finish : 0);
        }

        // key order 1-4, icon names in Resources/Emotes
        public static readonly string[] Emotes = { "Laugh", "ThumbsUp", "Angry", "Cool" };

        const float EmoteInterval = 1f;
        float nextEmote;

        // -1 for none
        public int Emote { get; private set; } = -1;
        public float EmoteTime { get; private set; } = float.NegativeInfinity;

        public static event Action<NetworkPlayer> Emoted;

        public void SendEmote(int index)
        {
            if (index < 0 || index >= Emotes.Length) return;
            if (IsBot ? !IsServer : !IsOwner) return;
            if (Time.unscaledTime < nextEmote) return;
            nextEmote = Time.unscaledTime + EmoteInterval;
            EmoteToServerRpc((byte)index);
        }

        [Rpc(SendTo.Server)]
        void EmoteToServerRpc(byte index, RpcParams rpcParams = default)
        {
            bool fromOwner = IsBot ? rpcParams.Receive.SenderClientId == NetworkManager.ServerClientId
                : rpcParams.Receive.SenderClientId == OwnerClientId;
            if (!fromOwner || index >= Emotes.Length || Time.unscaledTime < serverNextEmote) return;
            serverNextEmote = Time.unscaledTime + EmoteInterval * 0.8f;
            EmoteRpc(index);
        }

        float serverNextEmote;

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void EmoteRpc(byte index)
        {
            if (index >= Emotes.Length) return;
            Emote = index;
            EmoteTime = Time.unscaledTime;
            Emoted?.Invoke(this);
        }

        readonly RoomChat.Guard chatGuard = new();

        public void SendChat(string text)
        {
            if (!IsOwner || IsBot) return;
            text = RoomChat.Clean(text);
            if (text.Length == 0) return;
            if (text.Length > RoomChat.MaxLength)
            {
                RoomChat.AddRefusal(RoomChat.Refusal.TooLong, 0f);
                return;
            }
            ChatToServerRpc(new FixedString512Bytes(text));
        }

        [Rpc(SendTo.Server)]
        void ChatToServerRpc(FixedString512Bytes text, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || IsBot) return;
            if (!GameManager.Instance || GameManager.Instance.State != GameState.Lobby) return;
            string clean = RoomChat.Clean(text.ToString());
            if (clean.Length == 0) return;
            var refusal = chatGuard.Check(clean, Time.unscaledTime);
            if (refusal != RoomChat.Refusal.None)
            {
                ChatRefusedRpc((byte)refusal, chatGuard.MutedFor(Time.unscaledTime));
                return;
            }
            ChatRpc(new FixedString512Bytes(clean));
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void ChatRefusedRpc(byte refusal, float seconds) => RoomChat.AddRefusal((RoomChat.Refusal)refusal, seconds);

        // relayed by the host after its Guard; cleaned again on arrival
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ChatRpc(FixedString512Bytes text)
        {
            string clean = RoomChat.Clean(text.ToString());
            if (clean.Length > 0 && clean.Length <= RoomChat.MaxLength) RoomChat.Add(DisplayName, TextColor, clean);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void RespawnRpc()
        {
            if (GameManager.Instance) GameManager.Instance.OnRespawnRequested(this);
        }

        const float RespawnGhostSeconds = 2.5f, RespawnDrop = 0.7f;
        static readonly Color RespawnGhostTint = new(0.75f, 0.9f, 1f, 0.72f);
        float respawnGhostUntil;
        bool respawnGhostActive;
        CarParty.Fx.CarShell respawnGhostShell;
        Renderer[] respawnGhostRenderers;
        readonly List<NetworkPlayer> respawnGhostIgnored = new();

        /// <summary>True while this car is briefly ghosted after a Backspace respawn (no car collisions or combat hits).</summary>
        public bool IsRespawnGhost => Time.time < respawnGhostUntil;

        public void StartRespawnGhost(float seconds = RespawnGhostSeconds)
        {
            if (IsServer && IsSpawned) RespawnGhostRpc(seconds);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void RespawnGhostRpc(float seconds)
        {
            respawnGhostUntil = Mathf.Max(respawnGhostUntil, Time.time + Mathf.Clamp(seconds, 0f, 10f));
            // the new place may come after this, by another road
            if (car) car.DropIn(RespawnDrop, onceMoved: true);
            if (!respawnGhostActive)
            {
                respawnGhostActive = true;
                respawnGhostRenderers = GetComponentsInChildren<Renderer>(true);
            }
        }

        void UpdateRespawnGhost()
        {
            if (!respawnGhostActive) return;
            float now = Time.time;
            bool over = now >= respawnGhostUntil;
            float rate = respawnGhostUntil - now < 0.8f ? 14f : 7f;
            bool blink = !over && Mathf.Repeat(now * rate, 1f) < 0.35f;
            var shellMat = CarParty.Fx.CarShell.Body;
            if (shellMat && !over)
            {
                respawnGhostShell ??= new CarParty.Fx.CarShell(gameObject);
                respawnGhostShell.Draw(shellMat, RespawnGhostTint, blink ? 0.35f : 0.85f);
                blink = true;
            }
            if (respawnGhostRenderers != null)
                foreach (var r in respawnGhostRenderers) if (r) r.forceRenderingOff = blink;

            var myColliders = GetComponentsInChildren<Collider>(true);
            if (!over)
            {
                foreach (var p in all)
                {
                    if (!p || p == this) continue;
                    if (!respawnGhostIgnored.Contains(p)) respawnGhostIgnored.Add(p);
                    SetPairCollision(myColliders, p.GetComponentsInChildren<Collider>(true), false);
                }
                return;
            }

            bool waiting = false;
            for (int i = respawnGhostIgnored.Count - 1; i >= 0; i--)
            {
                var p = respawnGhostIgnored[i];
                if (!p) { respawnGhostIgnored.RemoveAt(i); continue; }
                if (p.IsRespawnGhost) continue;
                bool apart = Vector3.Distance(p.transform.position, transform.position) > 5.5f || now > respawnGhostUntil + 2.5f;
                if (apart)
                {
                    SetPairCollision(myColliders, p.GetComponentsInChildren<Collider>(true), true);
                    respawnGhostIgnored.RemoveAt(i);
                }
                else waiting = true;
            }
            if (!waiting)
            {
                respawnGhostActive = false;
                respawnGhostRenderers = null;
            }
        }

        void ClearRespawnGhost()
        {
            if (!respawnGhostActive) return;
            if (respawnGhostRenderers != null)
                foreach (var r in respawnGhostRenderers) if (r) r.forceRenderingOff = false;
            var myColliders = GetComponentsInChildren<Collider>(true);
            foreach (var p in respawnGhostIgnored)
                if (p) SetPairCollision(myColliders, p.GetComponentsInChildren<Collider>(true), true);
            respawnGhostIgnored.Clear();
            respawnGhostRenderers = null;
            respawnGhostShell = null;
            respawnGhostActive = false;
            respawnGhostUntil = 0f;
        }

        static void SetPairCollision(Collider[] a, Collider[] b, bool collide)
        {
            foreach (var ca in a)
            foreach (var cb in b)
                if (ca && cb) Physics.IgnoreCollision(ca, cb, !collide);
        }

        public void SetBotInput(CarInputState state)
        {
            if (!IsOwner || !IsBot) return;
            state = Muffled(state);
            CarNetState.Set(net.Input, state);
        }

        const float PropProbeMargin = 0.25f;
        static readonly Collider[] PropHits = new Collider[16];
        readonly Dictionary<NetworkProp, float> propCooldown = new();
        // client car detects touches on the host's props (the ball above all) from its own view and reports them;
        // waits about a round trip per prop, since the proxy hasn't moved yet and it would count twice
        void FixedUpdate()
        {
            if (IsSpawned && IsOwner) SendPushes();
            if (!IsSpawned || !IsOwner || IsServer || IsBot || !car.IsInWorld || NetworkProp.All.Count == 0) return;

            // whole body incl. roof, so the ball meets a low bonnet and a van's windscreen
            var (center, half, rotation) = car.BodyBox(PropProbeMargin);
            int count = Physics.OverlapBoxNonAlloc(center, half, PropHits, rotation, 1 << NetworkProp.PropLayer, QueryTriggerInteraction.Ignore);
            if (count == 0) return;

            float now = Time.time;
            float wait = Mathf.Clamp(0.12f + RoundTrip() * 1.3f, 0.15f, 0.6f);
            Vector3 carVelocity = car.Body.linearVelocity;
            for (int i = 0; i < count; i++)
            {
                var hit = PropHits[i];
                var prop = hit.GetComponentInParent<NetworkProp>();
                if (!prop || !prop.IsSpawned) continue;
                if (propCooldown.TryGetValue(prop, out float until) && now < until) continue;

                // leave direction: deepest penetration, else from the nearest body point
                Vector3 propCenter = hit.bounds.center;
                Vector3 normal = Vector3.zero;
                float deepest = 0f;
                foreach (var part in car.BodyColliders)
                {
                    if (!part || !part.enabled) continue;
                    if (Physics.ComputePenetration(hit, hit.transform.position, hit.transform.rotation,
                            part, part.transform.position, part.transform.rotation, out Vector3 direction, out float depth) && depth > deepest)
                    {
                        deepest = depth;
                        normal = direction;
                    }
                }
                if (deepest <= 0f) normal = propCenter - car.ClosestBodyPoint(propCenter);
                if (normal.sqrMagnitude < 1e-4f) normal = propCenter - center;
                if (normal.sqrMagnitude < 1e-4f) continue;
                normal.Normalize();

                float closing = Vector3.Dot(carVelocity - prop.Velocity, normal);
                if (closing < 0.6f) continue;
                propCooldown[prop] = now + wait;
                Vector3 point = car.ClosestBodyPoint(propCenter);
                PushPropRpc(prop.NetworkObject, normal, point, carVelocity, closing);
                prop.PredictPush(normal, carVelocity, car.Body.mass, closing, RoundTrip() * 0.5f);
                if (closing >= ImpactEvent.MinSpeed) PropImpact(prop, hit, -normal, point, carVelocity, closing);
            }
        }

        // played here at once; the host drops a duplicate (NetworkProp.NoteImpact) and replays it for the rest
        void PropImpact(NetworkProp prop, Collider hit, Vector3 intoCar, Vector3 point, Vector3 carVelocity, float closing)
        {
            float closingSpeed = Mathf.Min(closing, MaxImpact);
            var e = new ImpactEvent
            {
                point = point,
                normal = intoCar,
                speed = closingSpeed,
                slide = ImpactEvent.SlideOf(carVelocity - prop.Velocity, intoCar),
                // proxy is kinematic here, its mass still scales the touch
                equivalent = ImpactEvent.EquivalentSpeed(closingSpeed, car.Body.mass, prop.Body ? prop.Body.mass : 0f),
                surface = ImpactSurfaces.Of(hit),
                other = ImpactOther.Prop,
                zone = ImpactEvent.ZoneOf(car, point, intoCar),
            };
            PlayImpactHere(e, null);
            e.ToNetwork(out ushort normal, out byte slide, out byte speed, out byte surface, out byte kind);
            PropHitRpc(prop.NetworkObject, point, e.equivalent, normal, slide, speed, surface, kind);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void PropHitRpc(NetworkObjectReference propReference, Vector3 point, float impact, ushort normal, byte slide, byte speed, byte surface, byte kind)
        {
            if (!propReference.TryGet(out NetworkObject propObject) || !propObject.TryGetComponent(out NetworkProp prop)) return;
            if (!ImpactEvent.TryFromNetwork(point, impact, normal, slide, speed, surface, kind, MaxImpact, out _)) return;
            if (!IsInWorld || Vector3.Distance(transform.position, prop.Body.position) > 25f) return;
            if (!prop.NoteImpact(OwnerClientId)) return;
            PropHitFxRpc(point, impact, normal, slide, speed, surface, kind);
        }

        [Rpc(SendTo.NotOwner)]
        void PropHitFxRpc(Vector3 point, float impact, ushort normal, byte slide, byte speed, byte surface, byte kind, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId) return;
            if (ImpactEvent.TryFromNetwork(point, impact, normal, slide, speed, surface, kind, MaxImpact, out var e)) PlayImpactHere(e, null);
        }

        float OwnerRoundTripMs()
        {
            var network = NetworkManager;
            if (IsBot || !network || OwnerClientId == NetworkManager.ServerClientId || network.NetworkConfig?.NetworkTransport == null) return 0f;
            // under a millisecond (same house) is still a trip: 0 means there is none to know
            try { return Mathf.Max(1f, network.NetworkConfig.NetworkTransport.GetCurrentRtt(OwnerClientId)); }
            catch (Exception) { return 0f; }
        }

        float RoundTrip()
        {
            var network = NetworkManager;
            if (!network || network.NetworkConfig?.NetworkTransport == null) return 0.1f;
            try { return network.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId) / 1000f; }
            catch (Exception) { return 0.1f; }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void PushPropRpc(NetworkObjectReference propReference, Vector3 normal, Vector3 point, Vector3 carVelocity, float closing)
        {
            if (!propReference.TryGet(out NetworkObject propObject) || !propObject.TryGetComponent(out NetworkProp prop)) return;
            if (!Finite(normal) || !Finite(point) || !Finite(carVelocity) || !float.IsFinite(closing)) return;
            if (!IsInWorld || normal.sqrMagnitude < 0.01f) return;
            if (Vector3.Distance(transform.position, prop.Body.position) > 25f) return;
            prop.ApplyPush(this, normal, point, Vector3.ClampMagnitude(carVelocity, 80f), car.Body.mass, Mathf.Min(closing, 60f));
        }

        public void ReportToMode(int a, int b)
        {
            if (IsOwner) ModeReportRpc(a, b);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void ModeReportRpc(int a, int b)
        {
            var gm = GameManager.Instance;
            if (gm && gm.State == GameState.Playing && gm.Mode) gm.Mode.OnPlayerReport(this, a, b);
        }

        public void SetReady(bool value)
        {
            if (IsServer) ready.Value = value;
        }

        public void SetScore(int value)
        {
            if (IsServer) score.Value = value;
        }

        public void SetInWorld(bool value)
        {
            if (!IsServer) return;
            inWorld.Value = value;
            car.SetInWorld(value);
        }

        public void SetBadge(string value)
        {
            if (IsServer) badge.Value = new FixedString32Bytes(value ?? string.Empty);
        }

        public void SetTeamColor(Color32 color = default)
        {
            if (IsServer) teamColor.Value = color;
        }

        public void SetModelOverride(int model = -1)
        {
            if (IsServer) modelOverride.Value = (sbyte)Mathf.Clamp(model, -1, sbyte.MaxValue);
        }

        public void SetModeValue(int value)
        {
            if (IsServer && modeValue.Value != value) modeValue.Value = value;
        }

        /// <summary>Host: a lap done in this many seconds.</summary>
        public void SetLap(float seconds)
        {
            if (!IsServer || !float.IsFinite(seconds) || seconds <= 0f) return;
            lastLap.Value = seconds;
            if (bestLap.Value <= 0f || seconds < bestLap.Value) bestLap.Value = seconds;
        }

        /// <summary>The car's own machine: a lap of the room's circuit done (<see cref="Modes.LapCircuit"/>).</summary>
        public void ReportLobbyLap(float seconds)
        {
            if (IsSpawned && IsOwner) LobbyLapRpc(seconds);
        }

        // reliable: a stalled connection brings it late, not never
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void LobbyLapRpc(float seconds)
        {
            // on its way while a round began: not that round's lap
            if (!GameManager.Instance || GameManager.Instance.State != GameState.Lobby || !IsInWorld) return;
            var circuit = Modes.LapCircuit.Active;
            if (circuit && circuit.Believable(seconds)) SetLap(seconds);
        }

        public void ClearLaps()
        {
            if (!IsServer) return;
            lastLap.Value = 0f;
            bestLap.Value = 0f;
        }

        public void SetSpeedHelp(float value = 0f)
        {
            var packed = (sbyte)Mathf.RoundToInt(Mathf.Clamp(float.IsFinite(value) ? value : 0f, -1f, 1f) * 127f);
            if (IsServer && speedHelp.Value != packed) speedHelp.Value = packed;
        }

        public void SetModeHelp(float value)
        {
            var packed = (byte)Mathf.RoundToInt(Mathf.Clamp01(float.IsFinite(value) ? value : 0f) * 255f);
            if (IsServer && modeHelp.Value != packed) modeHelp.Value = packed;
        }

        public void SetHandlingBoost(bool value) => SetHandling(value ? CarHandling.Agile : RoundHandling);

        public static CarHandling RoundHandling =>
            GameManager.Instance && GameManager.Instance.Mutator == RoundMutator.DriftPhysics ? CarHandling.Drift : CarHandling.Normal;

        public void SetHandling(CarHandling value)
        {
            if (!IsServer) return;
            if (handling.Value != value) handling.Value = value;
            car.SetHandling(value);
        }

        public bool HasHandlingBoost => handling.Value == CarHandling.Agile;
        public CarHandling Handling => handling.Value;

        public void SetInputEnabled(bool value)
        {
            if (!IsServer) return;
            inputEnabled.Value = value;
            car.InputEnabled = value;
        }

        /// <summary>Server: the owner applies it. <paramref name="freshStart"/> also fills an empty boost tank.</summary>
        public void Teleport(Vector3 position, Quaternion rotation, bool freshStart = false)
        {
            if (!IsServer) return;
            lastTeleportRequest = Time.time;
            if (IsOwner) ApplyTeleport(position, rotation, freshStart);
            else TeleportRpc(position, rotation, freshStart);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void TeleportRpc(Vector3 position, Quaternion rotation, bool freshStart) => ApplyTeleport(position, rotation, freshStart);

        void ApplyTeleport(Vector3 position, Quaternion rotation, bool freshStart)
        {
            if (!Finite(position) || !float.IsFinite(rotation.x) || !float.IsFinite(rotation.y)
                || !float.IsFinite(rotation.z) || !float.IsFinite(rotation.w)) return;
            rotation = Quaternion.Normalize(rotation);
            car.Teleport(position, rotation, freshStart);
            networkTransform.Teleport(position, rotation, transform.localScale);
        }
    }

    /// <summary>A player's past rounds, matches and level (<see cref="PlayerStats"/>, <see cref="Progression"/>); a bot's stays empty.</summary>
    public struct BetRecord : INetworkSerializeByMemcpy, IEquatable<BetRecord>
    {
        public ushort Rounds, RoundWins, Matches, MatchWins;
        public byte Level;

        public static BetRecord Local() => new()
        {
            Rounds = Clamp(PlayerStats.RoundsPlayed),
            RoundWins = Clamp(PlayerStats.RoundsWon),
            Matches = Clamp(PlayerStats.MatchesPlayed),
            MatchWins = Clamp(PlayerStats.MatchesWon),
            Level = (byte)Mathf.Clamp(Progression.Level, 0, 255),
        };

        static ushort Clamp(int n) => (ushort)Mathf.Clamp(n, 0, ushort.MaxValue);

        public bool Equals(BetRecord other) => Rounds == other.Rounds && RoundWins == other.RoundWins
            && Matches == other.Matches && MatchWins == other.MatchWins && Level == other.Level;
        public override bool Equals(object obj) => obj is BetRecord other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Rounds, RoundWins, Matches, MatchWins, Level);
    }

    /// <summary>Map change token (GameManager.MapToken) and percent done.</summary>
    public struct LoadMark : INetworkSerializeByMemcpy, IEquatable<LoadMark>
    {
        public int Token;
        public byte Percent;

        public bool Equals(LoadMark other) => Token == other.Token && Percent == other.Percent;
        public override bool Equals(object obj) => obj is LoadMark other && Equals(other);
        public override int GetHashCode() => (Token * 397) ^ Percent;
    }
}
