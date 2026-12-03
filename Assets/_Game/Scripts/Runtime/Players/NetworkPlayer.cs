using System;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>
    /// The networked player (one per connected client), living on its car.
    /// Each machine simulates its own car (instant response, no input lag) and NetworkTransform
    /// replicates it with owner authority; everyone else sees a kinematic proxy. The host still runs
    /// the rules: name, slot, ready, score, input lock and in-world state are server-written, and
    /// teleports are requested from the owner by RPC.
    /// </summary>
    [RequireComponent(typeof(CarController), typeof(NetworkTransform))]
    public class NetworkPlayer : NetworkBehaviour
    {
        /// <summary>
        /// The room's eight car paints, one per slot: racing red, Gulf blue, signal yellow, green, plum, orange, petrol
        /// teal, pearl white. Picked to stay apart for colour-blind players too (CIELAB distance of every pair at least
        /// 15 under simulated protanopia, 19 under deuteranopia), with red and blue first for the two-team modes.
        /// </summary>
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

        /// <summary>
        /// The paints a player may pick in the garage (<see cref="ColorChoice"/>): the room's colours, then the ones a level
        /// opens (<see cref="Progression.Unlocks"/>). Named in <see cref="PlayerProfile.ColorNames"/>.
        /// </summary>
        public static readonly Color[] PaintColors =
        {
            SlotColors[0], SlotColors[1], SlotColors[2], SlotColors[3], SlotColors[4], SlotColors[5], SlotColors[6], SlotColors[7],
            new(0.06f, 0.06f, 0.07f),
            new(0.22f, 0.23f, 0.25f),
            new(0.62f, 0.64f, 0.68f),
            new(0.42f, 0.03f, 0.10f),
            new(0.05f, 0.11f, 0.33f),
            new(0.00f, 0.27f, 0.15f),
            new(0.62f, 0.95f, 0.10f),
            new(0.88f, 0.66f, 0.12f),
        };

        const byte BoostSteps = 20;
        const float TeleportRetryDelay = 1f;
        static readonly List<NetworkPlayer> all = new();

        /// <summary>All spawned players, ordered by slot.</summary>
        public static IReadOnlyList<NetworkPlayer> All => all;
        public static NetworkPlayer Local { get; private set; }

        public static event Action<NetworkPlayer> Spawned;
        public static event Action<NetworkPlayer> Despawned;

        /// <summary>
        /// Server: two cars crashed into each other, as the machine simulating <c>victim</c> felt it: how fast
        /// <c>by</c> drove into the victim and the victim into <c>by</c> (m/s). Each side reports its own crash, so
        /// one collision usually arrives twice, once from each car's owner.
        /// </summary>
        public static event Action<NetworkPlayer, NetworkPlayer, float, float> CarsCollided;

        readonly NetworkVariable<FixedString64Bytes> displayName = new();
        readonly NetworkVariable<ulong> steamId = new();
        readonly NetworkVariable<int> slot = new(-1);
        readonly NetworkVariable<bool> ready = new();
        readonly NetworkVariable<int> score = new();
        readonly NetworkVariable<bool> inWorld = new(true);
        readonly NetworkVariable<bool> inputEnabled = new(true);
        readonly NetworkVariable<FixedString32Bytes> badge = new();
        readonly NetworkVariable<int> modeValue = new();
        /// <summary>The mode's catch-up for this car within the round, 0 .. 255 for 0 .. 1 (the combat race's: far behind the lead).</summary>
        readonly NetworkVariable<byte> modeHelp = new();
        readonly NetworkVariable<byte> carModel = new();
        readonly NetworkVariable<sbyte> colorIndex = new(PlayerProfile.AutoColor);
        readonly NetworkVariable<byte> paintFinish = new();
        /// <summary>The rims' paint (CarVisuals.RimColors) and the hat (CarVisuals.HatIds); -1 the model's rims, no hat.</summary>
        readonly NetworkVariable<sbyte> rimColor = new(-1);
        readonly NetworkVariable<sbyte> hat = new(-1);
        /// <summary>Mode override (football team colour); alpha 0 means none.</summary>
        readonly NetworkVariable<Color32> teamColor = new();
        /// <summary>Mode override of the car model (the police car); -1 means the player's own.</summary>
        readonly NetworkVariable<sbyte> modelOverride = new(-1);
        readonly NetworkVariable<bool> isBot = new();
        /// <summary>Mode's handling setup for this car (the bomb carrier's help, the drift king's setup); applied where the car is simulated.</summary>
        readonly NetworkVariable<CarHandling> handling = new();
        // Host: the car's crash damage by zone (front, rear, left, right; a byte each, 0 .. 255 = whole), the derby's.
        readonly NetworkVariable<uint> wear = new();
        // Host: this player's round trip to it in ms (0: the host itself, or a bot), for the room's player list.
        readonly NetworkVariable<ushort> ping = new();
        // Its own machine's progress with the map change in hand (the loading screen's race): bots go with the host's.
        readonly NetworkVariable<LoadMark> loadMark = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // The car's scrape (Impact.CarScrape.Packed): worked out by its owner, drawn by every machine.
        readonly NetworkVariable<byte> scrapeState = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        float pingRefreshAt;
        readonly NetworkVariable<byte> boostLevel =
            new(BoostSteps, writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<CarInputState> input =
            new(writePerm: NetworkVariableWritePermission.Owner);

        readonly NetworkVariable<CarDrivetrainState> drivetrain =
            new(writePerm: NetworkVariableWritePermission.Owner);
        float drivetrainSendAt;

        CarController car;
        CarVisuals visuals;
        CarFx fx;
        CarInput localInput;
        CarLights lights;
        NetworkTransform networkTransform;
        float lastTeleportRequest = float.NegativeInfinity;
        float scrambledUntil = float.NegativeInfinity;

        /// <summary>Server: set before spawning a bot (its slot, name and look), read in OnNetworkSpawn.</summary>
        public class BotSetup
        {
            public int Slot;
            public string Name;
            public int Model;
            public int Color;
        }

        BotSetup pendingBot;
        // Owner: this round's twist turns the steering the wrong way round.
        bool mirrored;

        public CarController Car => car;
        public string DisplayName => displayName.Value.ToString();
        public ulong SteamId => steamId.Value;
        public int Slot => slot.Value;
        public Color Color =>
            teamColor.Value.a > 0 ? teamColor.Value
            : colorIndex.Value >= 0 ? PaintColors[colorIndex.Value % PaintColors.Length]
            : slot.Value >= 0 ? SlotColors[slot.Value % SlotColors.Length] : Color.white;
        public int CarModel => carModel.Value;
        /// <summary>The paint's finish the player picked (gloss, metallic, matte, pearl).</summary>
        public PaintFinish Finish => (PaintFinish)Mathf.Min(paintFinish.Value, CarVisuals.FinishCount - 1);
        /// <summary>The rims' paint the player picked (CarVisuals.RimColors), -1 for the model's own.</summary>
        public int RimColor => rimColor.Value;
        /// <summary>The hat the player picked (CarVisuals.HatIds), -1 for none.</summary>
        public int Hat => hat.Value;

        /// <summary>How far this player's machine is with the map change <paramref name="token"/> (0 .. 1; 0 before it starts on it).</summary>
        public float LoadProgress(int token) => loadMark.Value.Token == token ? loadMark.Value.Percent / 100f : 0f;

        /// <summary>Owner (the host for a bot): how far its machine is with the map change <paramref name="token"/>; sent only as the percent changes.</summary>
        public void ReportLoad(int token, float progress)
        {
            if (!IsSpawned || !IsOwner) return;
            var mark = new LoadMark { Token = token, Percent = (byte)Mathf.RoundToInt(Mathf.Clamp01(progress) * 100f) };
            if (!mark.Equals(loadMark.Value)) loadMark.Value = mark;
        }
        /// <summary>The round trip from this player's machine to the host, in ms (0: the host's own player or a bot).</summary>
        public int Ping => ping.Value;

        /// <summary>The mode painted this car <paramref name="color"/> for the round (a team's colour).</summary>
        public bool TeamColorIs(Color32 color)
        {
            var c = teamColor.Value;
            return c.a > 0 && c.r == color.r && c.g == color.g && c.b == color.b;
        }

        /// <summary>The player's colour lifted toward white where it's too dark to read on the dark UI (the police blue).</summary>
        public Color TextColor
        {
            get
            {
                var c = Color;
                float luminance = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                return luminance < 0.35f ? Color.Lerp(c, Color.white, Mathf.InverseLerp(0.35f, 0f, luminance) * 0.55f + 0.2f) : c;
            }
        }
        /// <summary>The model actually driven: the mode's override (e.g. the police car) or the player's own.</summary>
        public int DrivenModel => modelOverride.Value >= 0 ? modelOverride.Value : carModel.Value;
        /// <summary>The paint the player picked, or <see cref="PlayerProfile.AutoColor"/> for the slot colour.</summary>
        public int ColorChoice => colorIndex.Value;
        public bool IsReady => ready.Value;
        public int Score => score.Value;
        public bool IsInWorld => inWorld.Value;
        public bool InputEnabled => inputEnabled.Value;
        /// <summary>Short mode-specific label shown over the car, e.g. "BOMBA" or "KRAL".</summary>
        public string Badge => badge.Value.ToString();
        /// <summary>Per-player number the current mode replicates (race progress, hill time...).</summary>
        public int ModeValue => modeValue.Value;
        /// <summary>
        /// The mode's catch-up on this car this round, 0 (none: the leader, every other mode) .. 1 (full): a stronger boost
        /// that fills sooner and faster where the car is driven (<see cref="HelpBoostPower"/>), and what the mode does with it.
        /// </summary>
        public float ModeHelp => modeHelp.Value / 255f;
        /// <summary>At full <see cref="ModeHelp"/>: the boost's extra push, its extra refill rate and the share of the empty tank's wait taken off.</summary>
        public const float HelpBoostPower = 0.2f, HelpBoostRefill = 1f, HelpBoostDelayCut = 0.5f;
        public float BoostNormalized => boostLevel.Value / (float)BoostSteps;
        public bool IsBoosting => input.Value.Boost && boostLevel.Value > 0;
        public bool IsHostPlayer => OwnerClientId == NetworkManager.ServerClientId && !IsBot;
        /// <summary>A computer-driven player (owned and driven by the host, see <see cref="BotDriver"/>).</summary>
        public bool IsBot => isBot.Value || pendingBot != null;

        /// <summary>Server: makes this (not yet spawned) player a bot.</summary>
        public void PrepareBot(BotSetup setup) => pendingBot = setup;

        /// <summary>
        /// Who this is for this machine's per-player settings (their car's volume): the Steam id, else the name; a bot
        /// by its name. The same person keeps their setting from room to room.
        /// </summary>
        public string SettingsKey => IsBot ? "bot." + DisplayName : SteamId != 0 ? SteamId.ToString() : "name." + DisplayName;

        /// <summary>Owner: seconds left with the controls scrambled (an EMP, a paint bomb), 0 when they are fine.</summary>
        public float ScrambledFor => Mathf.Max(0f, scrambledUntil - Time.time);

        // Owner, while scrambled: which way each of W, A, S, D drives now (see KeyWays), or null for all of them
        // backwards.
        int[] keyMap;

        /// <summary>The ways a car is driven, in the order of their keys: W ahead, A left, S back, D right.</summary>
        public static readonly string[] KeyNames = { "W", "A", "S", "D" };
        public static string[] KeyWays => new[]
        {
            Localization.Loc.T("player.way.ahead"), Localization.Loc.T("player.way.left"),
            Localization.Loc.T("player.way.back"), Localization.Loc.T("player.way.right"),
        };

        /// <summary>
        /// Every way to shuffle the four keys where none keeps its own way - but the plain reverse (W and S, A and D
        /// swapped), which is what the other scrambles are.
        /// </summary>
        static readonly int[][] KeyShuffles = AllKeyShuffles();

        static int[][] AllKeyShuffles()
        {
            var all = new List<int[]>();
            for (int a = 0; a < 4; a++)
            for (int b = 0; b < 4; b++)
            for (int c = 0; c < 4; c++)
            for (int d = 0; d < 4; d++)
            {
                int[] map = { a, b, c, d };
                if (map.Distinct().Count() != 4 || a == 0 || b == 1 || c == 2 || d == 3) continue;
                if (a == 2 && b == 3 && c == 0 && d == 1) continue;
                all.Add(map);
            }
            return all.ToArray();
        }

        /// <summary>
        /// Owner, while the keys are shuffled: what each key does now ("W: SAĞ   A: GERİ ..."), or null when they are
        /// not (fine, or plainly backwards).
        /// </summary>
        public string KeyMapText
        {
            get
            {
                if (keyMap == null || ScrambledFor <= 0f) return null;
                var parts = new string[4];
                for (int i = 0; i < 4; i++) parts[i] = $"{KeyNames[i]}: {KeyWays[keyMap[i]]}";
                return string.Join("   ", parts);
            }
        }

        // Throttle and steering as the shuffled keys drive the car: each key's share of the input goes to the way it
        // is mapped to (an analogue stick's too, a direction at a time).
        static readonly float[] remapped = new float[4];

        public static (float throttle, float steer) RemapKeys(float throttle, float steer, int[] map)
        {
            System.Array.Clear(remapped, 0, 4);
            remapped[map[0]] += Mathf.Max(0f, throttle);
            remapped[map[1]] += Mathf.Max(0f, -steer);
            remapped[map[2]] += Mathf.Max(0f, -throttle);
            remapped[map[3]] += Mathf.Max(0f, steer);
            return (Mathf.Clamp(remapped[0] - remapped[2], -1f, 1f), Mathf.Clamp(remapped[3] - remapped[1], -1f, 1f));
        }

        /// <summary>Server: true right after a teleport was requested, while the owner has not applied it yet.</summary>
        public bool TeleportPending => Time.time - lastTeleportRequest < TeleportRetryDelay;

        void Awake()
        {
            car = GetComponent<CarController>();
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
            inWorld.OnValueChanged += OnInWorldChanged;
            inputEnabled.OnValueChanged += OnInputEnabledChanged;
            carModel.OnValueChanged += OnLookChanged;
            colorIndex.OnValueChanged += OnLookChanged;
            paintFinish.OnValueChanged += OnLookChanged;
            rimColor.OnValueChanged += OnLookChanged;
            hat.OnValueChanged += OnLookChanged;
            teamColor.OnValueChanged += OnLookChanged;
            modelOverride.OnValueChanged += OnLookChanged;
            handling.OnValueChanged += OnHandlingChanged;
            wear.OnValueChanged += OnWearChanged;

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
                    ApplyExtras(approved.Payload.rimColor, approved.Payload.hat);
                }
            }

            ApplyLook();
            car.SetInWorld(inWorld.Value);
            car.InputEnabled = inputEnabled.Value;
            car.SetHandling(handling.Value);
            OnWearChanged(0, wear.Value);
            if (IsOwner && !bot) Local = this;
            // Clients: pass through host-simulated prop proxies (see NetworkProp) - every collider of the car, the bump
            // stops under the wheels too: left on the default layer they struck the ball's kinematic proxy and flipped
            // the car. The touches are sent to the host instead (PushPropRpc).
            if (IsOwner && !IsServer && !bot)
            {
                gameObject.layer = NetworkProp.LocalCarLayer;
                foreach (var c in GetComponentsInChildren<Collider>(true)) c.gameObject.layer = NetworkProp.LocalCarLayer;
            }
            // Host: its copy of a client's car leaves the heavy props alone (that client reports its own touches);
            // light ones (the ball) meet it physically, see NetworkProp.
            if (IsServer && !IsOwner)
                foreach (var prop in NetworkProp.All) prop.IgnoreRemoteCar(this);
            // Hits are felt by the owner and replayed on every machine (see OnImpacted).
            if (fx) fx.HandlesOwnBumps = false;
            if (IsOwner) car.Impacted += OnImpacted;
            // ...and a hit this car gave another player's proxy is sent to that car's owner (see CarHitRpc).
            if (IsOwner) car.RemoteBumped += OnRemoteBumped;
            if (IsOwner) car.RemotePushed += OnRemotePushed;
            if (IsOwner) car.Backfired += OnBackfired;
            car.ChassisChanged += OnChassisChanged;

            all.Add(this);
            all.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            gameObject.name = $"Car_{DisplayName}";

            if (IsServer && GameManager.Instance) GameManager.Instance.OnPlayerSpawned(this);
            Spawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            slot.OnValueChanged -= OnSlotChanged;
            inWorld.OnValueChanged -= OnInWorldChanged;
            inputEnabled.OnValueChanged -= OnInputEnabledChanged;
            carModel.OnValueChanged -= OnLookChanged;
            colorIndex.OnValueChanged -= OnLookChanged;
            paintFinish.OnValueChanged -= OnLookChanged;
            rimColor.OnValueChanged -= OnLookChanged;
            hat.OnValueChanged -= OnLookChanged;
            teamColor.OnValueChanged -= OnLookChanged;
            modelOverride.OnValueChanged -= OnLookChanged;
            handling.OnValueChanged -= OnHandlingChanged;
            wear.OnValueChanged -= OnWearChanged;
            car.Impacted -= OnImpacted;
            car.RemoteBumped -= OnRemoteBumped;
            car.RemotePushed -= OnRemotePushed;
            car.Backfired -= OnBackfired;
            pushesOut.Clear();
            car.ChassisChanged -= OnChassisChanged;
            all.Remove(this);
            if (Local == this) Local = null;
            Despawned?.Invoke(this);
        }

        void Update()
        {
            if (!IsSpawned) return;

            if (IsServer && Time.unscaledTime >= pingRefreshAt)
            {
                pingRefreshAt = Time.unscaledTime + 1f;
                ushort ms = (ushort)Mathf.Clamp(Mathf.RoundToInt(OwnerRoundTripMs()), 0, ushort.MaxValue);
                if (ms != ping.Value) ping.Value = ms;
            }

            if (!IsOwner && car && car.Scrape) car.Scrape.SetRemote(scrapeState.Value);

            if (IsOwner && !IsBot)
            {
                if (localInput && localInput.enabled)
                {
                    var state = Muffled(localInput.ReadState());
                    if (!state.Equals(input.Value)) input.Value = state;
                    if (localInput.ReadyPressedThisFrame) ToggleReady();
                    if (CarInput.ResetPressedThisFrame) RespawnRpc();
                }
            }
            if (IsOwner)
            {
                var level = (byte)Mathf.RoundToInt(car.BoostNormalized * BoostSteps);
                if (level != boostLevel.Value) boostLevel.Value = level;
                byte scraping = car.Scrape ? car.Scrape.Packed : (byte)0;
                if (scraping != scrapeState.Value) scrapeState.Value = scraping;
                UpdateHitEchoWindow();
                // The room's boost settings, on the car this machine drives (bots too: the host drives them).
                var gm = GameManager.Instance;
                mirrored = false;
                if (gm && gm.IsSpawned)
                {
                    var rules = gm.Rules;
                    float power = rules.BoostPowerScale, refill = rules.BoostRefillScale;
                    float delay = rules.BoostDelaySeconds;
                    bool inRound = gm.State is GameState.Countdown or GameState.Playing;
                    // The round's twist: a tank that is never empty for long.
                    if (inRound && gm.Mutator == RoundMutator.EndlessBoost)
                    {
                        refill *= 6f;
                        delay = 0;
                    }
                    // The host's catch-up: well behind the leader, a stronger boost that fills faster.
                    if (inRound && gm.IsTrailing(this))
                    {
                        power *= 1.25f;
                        refill *= 1.5f;
                    }
                    // The mode's catch-up within the round (the combat race's, far behind the lead): the same, by how much.
                    float help = inRound ? ModeHelp : 0f;
                    if (help > 0f)
                    {
                        power *= 1f + HelpBoostPower * help;
                        refill *= 1f + HelpBoostRefill * help;
                        delay *= 1f - HelpBoostDelayCut * help;
                    }
                    car.SetBoostRules(power, refill, delay);
                    // The round's twists on the car's physics: the moon's gravity, ice, the turbo engine.
                    var twist = inRound ? gm.Mutator : RoundMutator.None;
                    car.SetRoundTwist(twist == RoundMutator.LowGravity ? 0.4f : 1f, twist == RoundMutator.Ice ? 0.45f : 1f,
                        twist == RoundMutator.Turbo ? 1.5f : 1f);
                    mirrored = inRound && twist == RoundMutator.MirrorSteer && !IsBot;
                    // The shut exhaust, where this round's mode allows it for this player (the night hunt's hiders).
                    bool muffle = gm.Mode && gm.State is GameState.Countdown or GameState.Playing && gm.Mode.AllowsMuffle(this);
                    car.SetMuffleRules(muffle, rules.MuffleSecondsValue, rules.MuffleRefillValue);
                }
            }

            // The owner drives its physics with it; proxies use it only to animate the steering wheels.
            var current = input.Value;
            // Hit by an EMP: the car obeys backwards (W brakes, A steers right) until it wears off. The owner drives the
            // physics, so only there; a bot is owned by the host and gets it too.
            bool scrambled = IsOwner && Time.time < scrambledUntil;
            float throttle = current.Throttle, steer = current.Steer;
            if (scrambled && keyMap != null) (throttle, steer) = RemapKeys(throttle, steer, keyMap); // the EMP's shuffle
            else if (scrambled)
            {
                throttle = -throttle;
                steer = -steer;
            }
            // The round's mirrored steering, on a player's own car (a bot would not know).
            if (IsOwner && mirrored) steer = -steer;
            car.SetInput(throttle, steer, current.Handbrake, current.Boost, current.Burnout);
            if (!lights) lights = GetComponent<CarLights>();
            if (lights) lights.ApplyState(current);
            car.SetProxyBoosting(IsBoosting && InputEnabled);
            car.SetProxyMuffled(current.Muffle);
            if (!IsOwner) car.SetProxyDrivetrain(drivetrain.Value);
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner || Time.unscaledTime < drivetrainSendAt) return;
            drivetrainSendAt = Time.unscaledTime + .05f;
            var state = CarDrivetrainState.Capture(car);
            if (!state.Equals(drivetrain.Value)) drivetrain.Value = state;
        }

        /// <summary>The input as it is sent: the exhaust held shut by the keys becomes shut only when the car really is.</summary>
        CarInputState Muffled(CarInputState state)
        {
            car.SetMuffleInput(state.Muffle);
            return state.WithMuffle(car.IsMuffled);
        }

        /// <summary>This player's input as everyone has it (throttle, boost, lights, the shut exhaust...).</summary>
        public CarInputState InputState => input.Value;

        // ================= The shut exhaust's bang, a catch =================

        /// <summary>Seconds the cars of a player whose exhaust banged stay shown to the hunters (see <see cref="RevealedFor"/>).</summary>
        public const float RevealSeconds = 6f;
        float revealedUntil = float.NegativeInfinity;

        /// <summary>Any machine: seconds this car is still given away by its exhaust's bang (0: hidden).</summary>
        public float RevealedFor => Mathf.Max(0f, revealedUntil - Time.time);

        /// <summary>Any machine: a car's exhaust banged (the sound plays where it is; modes may show it).</summary>
        public static event Action<NetworkPlayer> ExhaustBanged;

        void OnBackfired() => BackfireRpc(transform.position);

        // From the car's own machine: its tank ran dry with the exhaust held shut.
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        void BackfireRpc(Vector3 position)
        {
            if (!Finite(position)) return;
            Audio.SoundBank.PlayAt(Audio.SoundBank.Backfire, transform.position, 1f);
            revealedUntil = Time.time + RevealSeconds;
            ExhaustBanged?.Invoke(this);
        }

        /// <summary>
        /// Server: give this car away for <paramref name="seconds"/> on every machine (<see cref="RevealedFor"/>) without
        /// a sound - the traffic hunt's hider who slowed down too long.
        /// </summary>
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

        /// <summary>Server: this player was caught (the night hunt): a shriek where it happened, the scare for them.</summary>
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
        }

        // ================= Effects (replayed everywhere) =================

        const float MaxImpact = 60f;      // m/s: no real crash closes faster
        const float MaxKnock = 40f;       // m/s of velocity change from one weapon hit
        const float MaxSpin = 12f;        // rad/s of yaw from one weapon hit

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        void OnImpacted(in ImpactEvent e)
        {
            var by = e.otherCar ? e.otherCar.GetComponent<NetworkPlayer>() : null;
            e.ToNetwork(out ushort normal, out byte slide, out byte speed, out byte surface, out byte kind);
            HitFxRpc(e.point, e.equivalent, by ? by.NetworkObjectId : ulong.MaxValue,
                by ? car.LastHitTheirSpeed : 0f, by ? car.LastHitMySpeed : 0f, normal, slide, speed, surface, kind);
        }

        // ================= Car-on-car hits across machines =================

        const float MaxCarHitDistance = 20f;   // m between the two cars on the host: a generous margin for lag
        const float MinHitRelayInterval = 0.15f; // s: the host relays one crash per pair of cars at most this often
        const float MinPushRelayInterval = 0.05f;

        // Host: when this car's last crash and push into each other car were relayed (a flood of reports is dropped).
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

        /// <summary>
        /// Owner: how long the same crash may take to come back from another machine (see
        /// <see cref="CarController.HitEchoWindow"/>): the slowest reply among the other cars, with a margin.
        /// </summary>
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

        /// <summary>
        /// This (owned) car crashed into another player's proxy. That player's machine shows this car a little in the
        /// past and may never see the crash, so the shove its car gets, as seen here, goes through the host to it.
        /// </summary>
        void OnRemoteBumped(CarController other, CarController.Shove shove, Vector3 point)
        {
            var victim = other ? other.GetComponent<NetworkPlayer>() : null;
            if (!victim || victim == this || !victim.IsSpawned) return;
            // Here at once: the car slides away instead of standing like a wall until its owner's movement arrives.
            if (victim.networkTransform is CarNetworkTransform prediction) prediction.Predict(shove.Push);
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
            // Only a crash that could have happened: the two cars near each other where the host last saw them.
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

        const float PushSendInterval = 0.1f;   // s: a lasting push is gathered and sent this often
        const float MaxPushPerMessage = 10f;   // m/s of velocity change in one message

        // Pushes this (owned) car gave other players' proxies since the last send, by victim.
        readonly Dictionary<NetworkPlayer, Vector3> pushesOut = new();
        float nextPushSend;

        /// <summary>
        /// This (owned) car leans on another player's proxy: that car's share of the push. Shown on its proxy at once,
        /// gathered and sent to its owner every <see cref="PushSendInterval"/> (see <see cref="SendPushes"/>).
        /// </summary>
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
            if (by && by.car && Finite(velocityChange)) car.ApplyRemotePush(by.car, velocityChange);
        }

        // Felt like a crash on this machine: the shove, then Bumped (sparks, sound, camera, the host's crash credit).
        void ApplyCarHit(NetworkPlayer by, CarController.Shove shove, Vector3 point)
        {
            if (!by || !by.car || !Finite(point) || !Finite(shove.Push)) return;
            car.ApplyRemoteShove(by.car, shove, point);
        }

        // Sent by the car's own machine (its crashes) or the host (weapons) - nobody else - and bounded on arrival:
        // a NaN or a huge impact would break the dents and the camera shake for good; a material or kind this build
        // does not know drops the hit. impact is the hit's equivalent speed (see ImpactEvent), the rest is packed.
        [Rpc(SendTo.Everyone)]
        void HitFxRpc(Vector3 point, float impact, ulong byObjectId, float theirSpeed, float mySpeed,
            ushort normal, byte slide, byte speed, byte surface, byte kind, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId && sender != NetworkManager.ServerClientId) return;
            if (!ImpactEvent.TryFromNetwork(point, impact, normal, slide, speed, surface, kind, MaxImpact, out var e)) return;
            var by = byObjectId != ulong.MaxValue ? GameManager.FindPlayer(byObjectId) : null;
            if (by == this) by = null;
            if (IsServer && by && float.IsFinite(theirSpeed) && float.IsFinite(mySpeed))
                CarsCollided?.Invoke(this, by, Mathf.Clamp(theirSpeed, 0f, MaxImpact), Mathf.Clamp(mySpeed, 0f, MaxImpact));
            PlayImpactHere(e, by);
        }

        // A hit replayed on this machine: the other car's paint (as this machine knows it), the effects, the feel.
        void PlayImpactHere(ImpactEvent e, NetworkPlayer by)
        {
            if (by && by.car)
            {
                e.otherCar = by.car;
                var visuals = by.car.GetComponent<CarVisuals>();
                if (visuals) e.otherColor = visuals.Color;
            }
            if (by && by.car && e.other == ImpactOther.Car && IsCarCrashEcho(by, e.equivalent))
            {
                if (fx) fx.PlayDent(e);
                return;
            }
            if (fx) fx.PlayHit(e);
            ImpactFeel.Play(e, ImpactFeel.ViewerOf(this, by));
        }

        // A crash between two cars comes in twice, once from each car's owner (each car's own side of it). Both cars
        // dent, but the sound, the sparks, the shake and the rumble play once, for whichever side came first: played
        // twice, a ping apart, the trauma adds up (and shakes as its square) and the crash thumps twice.
        static readonly Dictionary<(ulong, ulong), (float time, float equivalent)> lastCarCrash = new();
        const float CarCrashEchoMin = 0.5f, CarCrashEchoMax = 1.2f;
        /// <summary>A second report inside the window still plays in full when it is this much harder (a new crash).</summary>
        const float CarCrashEchoHarder = 1.5f;

        bool IsCarCrashEcho(NetworkPlayer by, float equivalent)
        {
            ulong a = NetworkObjectId, b = by.NetworkObjectId;
            var key = a < b ? (a, b) : (b, a);
            float now = Time.time;
            // The other side's report takes about a round trip: the owners' echo windows follow their lag.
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

        /// <summary>
        /// Server: a hit's sparks, sound and dent on every machine (weapons, as a crash would). By default it sounds as
        /// every hit did before materials (a car's metal); a mode may say what hit the car.
        /// </summary>
        public void PlayHitEverywhere(Vector3 point, float impact, ImpactSurface surface = ImpactSurface.MetalCar)
        {
            if (!IsServer) return;
            var e = ImpactEvent.Legacy(point, impact);
            e.surface = surface;
            e.zone = ImpactEvent.ZoneOf(car, point);
            e.ToNetwork(out ushort normal, out byte slide, out byte speed, out byte packedSurface, out byte kind);
            HitFxRpc(point, impact, ulong.MaxValue, 0f, 0f, normal, slide, speed, packedSurface, kind);
        }

        /// <summary>
        /// Server: knock this car (a weapon). The owner simulates it, so the owner applies it: what is left of the
        /// speed, a velocity change, a yaw spin; <paramref name="refillBoost"/> fills the boost tank (nitro).
        /// </summary>
        public void Knock(Vector3 velocityChange, float yawChange, float keepSpeed = 1f, bool refillBoost = false)
        {
            if (!IsServer) return;
            if (IsOwner) ApplyKnock(velocityChange, yawChange, keepSpeed, refillBoost);
            else KnockRpc(velocityChange, yawChange, keepSpeed, refillBoost);
        }

        /// <summary>
        /// Server: a blast striking this car's hull at the world <paramref name="point"/> (a rocket, a mine): the owner
        /// pushes it by <paramref name="velocityChange"/> and spins it by where it was struck
        /// (<see cref="CarController.ApplyBlast"/>). The point goes in the car's own space, so it strikes the same spot
        /// of the hull on the owner's machine, where the car is a little elsewhere.
        /// </summary>
        public void Blast(Vector3 point, Vector3 velocityChange, float keepSpeed = 1f)
        {
            if (!IsServer) return;
            Vector3 local = transform.InverseTransformPoint(point);
            if (IsOwner) ApplyBlast(local, velocityChange, keepSpeed);
            else BlastRpc(local, velocityChange, keepSpeed);
        }

        /// <summary>Server: soften repeated bouncing once the mine-blasted car lands on its owning machine.</summary>
        public void SettleAfterMine()
        {
            if (!IsServer) return;
            if (IsOwner) car.SettleAfterMine();
            else SettleAfterMineRpc();
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void SettleAfterMineRpc() => car.SettleAfterMine();

        /// <summary>Server: boost into (or, below 0, out of) this car's tank - a share of a full one - where it is driven.</summary>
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

        /// <summary>
        /// Server: scramble this car's controls for <paramref name="seconds"/>, where it is driven: all of them backwards
        /// (a paint bomb), or with <paramref name="shuffleKeys"/> W, A, S and D each doing another one's job, at random (an
        /// EMP; another hit while scrambled shuffles them again).
        /// </summary>
        public void Scramble(float seconds, bool shuffleKeys = false)
        {
            if (!IsServer) return;
            if (IsOwner) ApplyScramble(seconds, shuffleKeys);
            else ScrambleRpc(seconds, shuffleKeys);
        }

        // Host only: these move or blind another player's car.
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void ScrambleRpc(float seconds, bool shuffleKeys) => ApplyScramble(seconds, shuffleKeys);

        void ApplyScramble(float seconds, bool shuffleKeys)
        {
            if (!float.IsFinite(seconds)) return;
            scrambledUntil = Time.time + Mathf.Clamp(seconds, 0f, 10f);
            if (!shuffleKeys)
            {
                keyMap = null;
                return;
            }
            // A new shuffle, never the one it may still be under.
            int[] next;
            do next = KeyShuffles[UnityEngine.Random.Range(0, KeyShuffles.Length)];
            while (KeyShuffles.Length > 1 && keyMap != null && next.SequenceEqual(keyMap));
            keyMap = next;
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

        /// <summary>Server: blow this car up on every machine (bomb mode).</summary>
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

        void OnSlotChanged(int previous, int current)
        {
            ApplyLook();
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

        static Vector4 WearOf(uint packed) => new((packed & 0xFF) / 255f, ((packed >> 8) & 0xFF) / 255f,
            ((packed >> 16) & 0xFF) / 255f, ((packed >> 24) & 0xFF) / 255f);

        /// <summary>The car's crash damage by zone, 0 .. 1: front (the engine), rear, left, right (the derby's; 0 elsewhere).</summary>
        public Vector4 Wear => WearOf(wear.Value);

        /// <summary>
        /// Server: the car's crash damage by zone, 0 .. 1 each (none: repaired). The car that took it drives the worse
        /// for it on its own machine (<see cref="CarController.SetWear"/>).
        /// </summary>
        public void SetWear(float front = 0f, float rear = 0f, float left = 0f, float right = 0f)
        {
            if (!IsServer) return;
            static uint Byte(float v) => (uint)Mathf.RoundToInt(Mathf.Clamp01(float.IsFinite(v) ? v : 0f) * 255f);
            uint packed = Byte(front) | Byte(rear) << 8 | Byte(left) << 16 | Byte(right) << 24;
            if (packed != wear.Value) wear.Value = packed;
        }

        // A new model's chassis brings new bump stops: the host's copy of a client's car leaves the props alone with them too.
        void OnChassisChanged()
        {
            if (IsServer && !IsOwner)
                foreach (var prop in NetworkProp.All) prop.IgnoreRemoteCar(this);
        }

        void OnLookChanged<T>(T previous, T current) => ApplyLook();

        void ApplyLook()
        {
            car.SetColor(Color);
            if (!visuals) return;
            visuals.SetModel(DrivenModel);
            visuals.SetColor(Color);
            visuals.SetFinish(Finish);
            visuals.SetRimColor(RimColor);
            visuals.SetHat(Hat);
        }

        /// <summary>
        /// A player name as everyone will see it: no markup (a name like "&lt;size=900&gt;" would take over every label it
        /// is shown in), no invisible or control characters, at most 24 characters and 60 UTF-8 bytes - whole characters,
        /// never half of one - so it always fits the FixedString64Bytes it travels in.
        /// </summary>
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

        // ================= Owner -> server requests =================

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

        /// <summary>Owner, in the room: change car model and paint (remembered for next time); the finish stays.</summary>
        public void ChangeLook(int model, int color) => ChangeLook(model, color, (int)Finish);

        /// <summary>Owner, in the room: change car model, paint and its finish (remembered for next time).</summary>
        public void ChangeLook(int model, int color, int finish)
        {
            if (!IsOwner) return;
            PlayerProfile.CarModel = model;
            PlayerProfile.ColorIndex = color;
            PlayerProfile.Finish = finish;
            ChangeLookRpc(model, color, finish);
        }

        /// <summary>Owner, in the room: change the rims' paint and the hat (remembered for next time).</summary>
        public void ChangeExtras(int rim, int hatIndex)
        {
            if (!IsOwner) return;
            PlayerProfile.RimColor = rim;
            PlayerProfile.Hat = hatIndex;
            ChangeExtrasRpc(rim, hatIndex);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void ChangeExtrasRpc(int rim, int hatIndex)
        {
            if (!GameManager.Instance || GameManager.Instance.State != GameState.Lobby) return;
            if (!TakeLookToken()) return;
            ApplyExtras(rim, hatIndex);
        }

        void ApplyExtras(int rim, int hatIndex)
        {
            rimColor.Value = (sbyte)(rim >= 0 && rim < CarVisuals.RimColors.Length ? rim : -1);
            hat.Value = (sbyte)(hatIndex >= 0 && hatIndex < CarVisuals.HatIds.Length ? hatIndex : -1);
        }

        // Host: how many look changes this player may still send now. Each one costs one, one comes back every second, at
        // most LookChangesPerMinute are kept: a player can click through the garage freely, but a client spamming the
        // request (every change rebuilds the car on every machine) is held to one a second.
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
            paintFinish.Value = (byte)(finish >= 0 && finish < CarVisuals.FinishCount ? finish : 0);
            var library = visuals ? visuals.Library : null;
            int models = library ? library.Count : 1;
            model = Mathf.Clamp(model, 0, models - 1);
            // A model only a mode hands out (the night hunt's creature) is nobody's own car.
            if (library) model = library.Selectable(model);
            carModel.Value = (byte)model;
            colorIndex.Value = (sbyte)(color >= 0 && color < PaintColors.Length ? color : PlayerProfile.AutoColor);
        }

        // ================= Emotes =================

        /// <summary>The emotes, in key order (1-4): their icon's name in Resources/Emotes. Icons only, no words.</summary>
        public static readonly string[] Emotes = { "Laugh", "ThumbsUp", "Angry", "Cool" };

        const float EmoteInterval = 1f;
        float nextEmote;

        /// <summary>Any machine: the emote this car shows (-1 none) and when it went up.</summary>
        public int Emote { get; private set; } = -1;
        public float EmoteTime { get; private set; } = float.NegativeInfinity;

        /// <summary>Any machine: a car's emote went up.</summary>
        public static event Action<NetworkPlayer> Emoted;

        /// <summary>Owner (or the host for a bot): show emote <paramref name="index"/> over this car to everyone.</summary>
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
            // From this player's machine (a bot's from the host), at most one a second, a real one.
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

        /// <summary>Host: this player's chat limits (see <see cref="RoomChat.Guard"/>).</summary>
        readonly RoomChat.Guard chatGuard = new();

        /// <summary>Owner, in the room: say <paramref name="text"/> to everyone in it (see <see cref="RoomChat"/>).</summary>
        public void SendChat(string text)
        {
            if (!IsOwner || IsBot) return;
            text = RoomChat.Clean(text);
            if (text.Length == 0) return;
            if (text.Length > RoomChat.MaxLength)
            {
                RoomChat.AddNotice(RoomChat.Explain(RoomChat.Refusal.TooLong, 0f));
                return;
            }
            ChatToServerRpc(new FixedString512Bytes(text));
        }

        [Rpc(SendTo.Server)]
        void ChatToServerRpc(FixedString512Bytes text, RpcParams rpcParams = default)
        {
            // Only from this player's own machine, and only while the room is the lobby.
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

        /// <summary>The host turned this player's line down: tell them why (only them).</summary>
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void ChatRefusedRpc(byte refusal, float seconds) => RoomChat.AddNotice(RoomChat.Explain((RoomChat.Refusal)refusal, seconds));

        // Only the host relays a line (after its Guard), and every machine cleans it again on arrival.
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

        /// <summary>Host: a bot's driving input (its BotDriver), sent like a player's keys.</summary>
        public void SetBotInput(CarInputState state)
        {
            if (!IsOwner || !IsBot) return;
            state = Muffled(state);
            if (!state.Equals(input.Value)) input.Value = state;
        }

        // ================= Prop touches (clients) =================

        const float PropProbeMargin = 0.25f;
        static readonly Collider[] PropHits = new Collider[16];
        readonly Dictionary<NetworkProp, float> propCooldown = new();
        /// <summary>
        /// A client's own car drives through the host's props (see <see cref="NetworkProp"/>). Here it notices the
        /// ones it touches - the ball above all - and tells the host how it hit them, from its own up-to-date view, so
        /// a touch that looked like a touch counts as one. After a push it waits about a round trip before pushing
        /// the same prop again: until then the proxy has not moved, and it would be counted twice.
        /// </summary>
        void FixedUpdate()
        {
            if (IsSpawned && IsOwner) SendPushes();
            if (!IsSpawned || !IsOwner || IsServer || IsBot || !car.IsInWorld || NetworkProp.All.Count == 0) return;

            // The whole body - the hull box and the shape round the model, roof and all: the ball meets the bonnet of a
            // low car and the windscreen of a van.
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

                // Which way the prop leaves the car: out of the body where they overlap deepest, else from its nearest point.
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
                // Shown at once on this machine; the host's answer replaces it a trip later.
                prop.PredictPush(normal, carVelocity, car.Body.mass, closing, RoundTrip() * 0.5f);
                if (closing >= ImpactEvent.MinSpeed) PropImpact(prop, hit, -normal, point, carVelocity, closing);
            }
        }

        /// <summary>
        /// Client: its car touched one of the host's props (which its own physics never meets). The hit is played here at
        /// once and sent through the host, which drops a second one for the same prop and car (see
        /// <see cref="NetworkProp.NoteImpact"/>) and replays it for everyone else.
        /// </summary>
        void PropImpact(NetworkProp prop, Collider hit, Vector3 intoCar, Vector3 point, Vector3 carVelocity, float closing)
        {
            float closingSpeed = Mathf.Min(closing, MaxImpact);
            var e = new ImpactEvent
            {
                point = point,
                normal = intoCar,
                speed = closingSpeed,
                slide = ImpactEvent.SlideOf(carVelocity - prop.Velocity, intoCar),
                // The proxy's body is kinematic here: its mass still says how hard the touch was.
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

        // The host's replay of a client's prop touch, for everyone but that client (who played it already).
        [Rpc(SendTo.NotOwner)]
        void PropHitFxRpc(Vector3 point, float impact, ushort normal, byte slide, byte speed, byte surface, byte kind, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId) return;
            if (ImpactEvent.TryFromNetwork(point, impact, normal, slide, speed, surface, kind, MaxImpact, out var e)) PlayImpactHere(e, null);
        }

        // Host: the round trip to this player's machine in ms (0 for its own player and the bots, which it drives).
        float OwnerRoundTripMs()
        {
            var network = NetworkManager;
            if (IsBot || !network || OwnerClientId == NetworkManager.ServerClientId || network.NetworkConfig?.NetworkTransport == null) return 0f;
            try { return network.NetworkConfig.NetworkTransport.GetCurrentRtt(OwnerClientId); }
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
            // Only the client's own touches, near where the host last saw both (a generous margin for lag).
            if (Vector3.Distance(transform.position, prop.Body.position) > 25f) return;
            prop.ApplyPush(this, normal, point, Vector3.ClampMagnitude(carVelocity, 80f), car.Body.mass, Mathf.Min(closing, 60f));
        }

        // ================= Mode input (owner -> server) =================

        /// <summary>Owner: a mode-specific report to the host (the dyno's score and misses); see <see cref="Modes.GameMode.OnPlayerReport"/>.</summary>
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

        // ================= Server API =================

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
            car.SetInWorld(value); // Apply now so server-side checks this frame see it.
        }

        public void SetBadge(string value)
        {
            if (IsServer) badge.Value = new FixedString32Bytes(value ?? string.Empty);
        }

        /// <summary>Server: paint the car in a team colour for this round (default = back to the player's own).</summary>
        public void SetTeamColor(Color32 color = default)
        {
            if (IsServer) teamColor.Value = color;
        }

        /// <summary>Server: drive another model for this round (default = back to the player's own).</summary>
        public void SetModelOverride(int model = -1)
        {
            if (IsServer) modelOverride.Value = (sbyte)Mathf.Clamp(model, -1, sbyte.MaxValue);
        }

        public void SetModeValue(int value)
        {
            if (IsServer && modeValue.Value != value) modeValue.Value = value;
        }

        /// <summary>Server: the mode's catch-up on this car, 0 .. 1 (<see cref="ModeHelp"/>); 0 to end it.</summary>
        public void SetModeHelp(float value)
        {
            var packed = (byte)Mathf.RoundToInt(Mathf.Clamp01(float.IsFinite(value) ? value : 0f) * 255f);
            if (IsServer && modeHelp.Value != packed) modeHelp.Value = packed;
        }

        /// <summary>Server: the mode's handling help on this car (easier to drive and turn), or back to normal.</summary>
        public void SetHandlingBoost(bool value) => SetHandling(value ? CarHandling.Agile : RoundHandling);

        /// <summary>The handling every car has this round: normal, or the round's twist (drift physics).</summary>
        public static CarHandling RoundHandling =>
            GameManager.Instance && GameManager.Instance.Mutator == RoundMutator.DriftPhysics ? CarHandling.Drift : CarHandling.Normal;

        /// <summary>Server: the mode's handling setup on this car for the round (<see cref="CarHandling"/>).</summary>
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

        /// <summary>
        /// Server: moves the car. The owner simulates it, so the owner applies the teleport. A
        /// <paramref name="freshStart"/> (a new round, back in the room) also fills an empty boost tank at once.
        /// </summary>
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

    /// <summary>A machine's progress with a map change: the change's token (GameManager.MapToken) and the percent done.</summary>
    public struct LoadMark : INetworkSerializeByMemcpy, IEquatable<LoadMark>
    {
        public int Token;
        public byte Percent;

        public bool Equals(LoadMark other) => Token == other.Token && Percent == other.Percent;
        public override bool Equals(object obj) => obj is LoadMark other && Equals(other);
        public override int GetHashCode() => (Token * 397) ^ Percent;
    }
}
