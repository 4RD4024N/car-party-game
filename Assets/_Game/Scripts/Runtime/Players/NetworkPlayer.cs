using System;
using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Fx;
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
        public static readonly Color[] SlotColors =
        {
            new(0.95f, 0.26f, 0.21f),
            new(0.13f, 0.59f, 0.95f),
            new(1.00f, 0.80f, 0.10f),
            new(0.30f, 0.80f, 0.31f),
            new(0.61f, 0.15f, 0.69f),
            new(1.00f, 0.60f, 0.00f),
            new(0.00f, 0.74f, 0.83f),
            new(0.91f, 0.12f, 0.39f),
        };

        const byte BoostSteps = 20;
        const float TeleportRetryDelay = 1f;
        static readonly List<NetworkPlayer> all = new();

        /// <summary>All spawned players, ordered by slot.</summary>
        public static IReadOnlyList<NetworkPlayer> All => all;
        public static NetworkPlayer Local { get; private set; }

        public static event Action<NetworkPlayer> Spawned;
        public static event Action<NetworkPlayer> Despawned;

        readonly NetworkVariable<FixedString64Bytes> displayName = new();
        readonly NetworkVariable<ulong> steamId = new();
        readonly NetworkVariable<int> slot = new(-1);
        readonly NetworkVariable<bool> ready = new();
        readonly NetworkVariable<int> score = new();
        readonly NetworkVariable<bool> inWorld = new(true);
        readonly NetworkVariable<bool> inputEnabled = new(true);
        readonly NetworkVariable<FixedString32Bytes> badge = new();
        readonly NetworkVariable<int> modeValue = new();
        readonly NetworkVariable<byte> carModel = new();
        readonly NetworkVariable<sbyte> colorIndex = new(PlayerProfile.AutoColor);
        /// <summary>Mode override (football team colour); alpha 0 means none.</summary>
        readonly NetworkVariable<Color32> teamColor = new();
        /// <summary>Mode override of the car model (the police car); -1 means the player's own.</summary>
        readonly NetworkVariable<sbyte> modelOverride = new(-1);
        readonly NetworkVariable<bool> isBot = new();
        readonly NetworkVariable<byte> boostLevel =
            new(BoostSteps, writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<CarInputState> input =
            new(writePerm: NetworkVariableWritePermission.Owner);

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

        public CarController Car => car;
        public string DisplayName => displayName.Value.ToString();
        public ulong SteamId => steamId.Value;
        public int Slot => slot.Value;
        public Color Color =>
            teamColor.Value.a > 0 ? teamColor.Value
            : colorIndex.Value >= 0 ? SlotColors[colorIndex.Value % SlotColors.Length]
            : slot.Value >= 0 ? SlotColors[slot.Value % SlotColors.Length] : Color.white;
        public int CarModel => carModel.Value;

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

        /// <summary>Owner: seconds left with the controls turned backwards (an EMP), 0 when they are fine.</summary>
        public float ScrambledFor => Mathf.Max(0f, scrambledUntil - Time.time);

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
            teamColor.OnValueChanged += OnLookChanged;
            modelOverride.OnValueChanged += OnLookChanged;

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
                if (approved != null) ApplyLookChoice(approved.Payload.carModel, approved.Payload.colorIndex);
            }

            ApplyLook();
            car.SetInWorld(inWorld.Value);
            car.InputEnabled = inputEnabled.Value;
            if (IsOwner && !bot) Local = this;
            // Clients: pass through host-simulated prop proxies (see NetworkProp).
            if (IsOwner && !IsServer && !bot) gameObject.layer = NetworkProp.LocalCarLayer;
            // Hits are felt by the owner and replayed on every machine (see OnBumped).
            if (fx) fx.HandlesOwnBumps = false;
            if (IsOwner) car.Bumped += OnBumped;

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
            teamColor.OnValueChanged -= OnLookChanged;
            modelOverride.OnValueChanged -= OnLookChanged;
            car.Bumped -= OnBumped;
            all.Remove(this);
            if (Local == this) Local = null;
            Despawned?.Invoke(this);
        }

        void Update()
        {
            if (!IsSpawned) return;

            if (IsOwner && !IsBot)
            {
                if (localInput && localInput.enabled)
                {
                    var state = localInput.ReadState();
                    if (!state.Equals(input.Value)) input.Value = state;
                    if (localInput.ReadyPressedThisFrame) ToggleReady();
                    if (CarInput.ResetPressedThisFrame) RespawnRpc();
                }
            }
            if (IsOwner)
            {
                var level = (byte)Mathf.RoundToInt(car.BoostNormalized * BoostSteps);
                if (level != boostLevel.Value) boostLevel.Value = level;
            }

            // The owner drives its physics with it; proxies use it only to animate the steering wheels.
            var current = input.Value;
            // Hit by an EMP: the car obeys backwards (W brakes, A steers right) until it wears off. The owner drives the
            // physics, so only there; a bot is owned by the host and gets it too.
            bool scrambled = IsOwner && Time.time < scrambledUntil;
            car.SetInput(scrambled ? -current.Throttle : current.Throttle, scrambled ? -current.Steer : current.Steer,
                current.Handbrake, current.Boost);
            if (!lights) lights = GetComponent<CarLights>();
            if (lights) lights.ApplyState(current);
            car.SetProxyBoosting(IsBoosting && InputEnabled);
        }

        // ================= Effects (replayed everywhere) =================

        const float MaxImpact = 60f;      // m/s: no real crash closes faster
        const float MaxKnock = 40f;       // m/s of velocity change from one weapon hit
        const float MaxSpin = 12f;        // rad/s of yaw from one weapon hit

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        void OnBumped(CarController other, float impact)
        {
            var by = other ? other.GetComponent<NetworkPlayer>() : null;
            HitFxRpc(car.LastHitPoint, impact, by ? by.NetworkObjectId : ulong.MaxValue);
        }

        // Sent by the car's own machine (its crashes) or the host (weapons) - nobody else - and bounded on arrival:
        // a NaN or a huge impact would break the dents and the camera shake for good.
        [Rpc(SendTo.Everyone)]
        void HitFxRpc(Vector3 point, float impact, ulong byObjectId, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId && sender != NetworkManager.ServerClientId) return;
            if (!Finite(point) || !float.IsFinite(impact)) return;
            impact = Mathf.Clamp(impact, 0f, MaxImpact);
            if (fx) fx.PlayHit(point, impact);
            bool involvesMe = this == Local || (Local && Local.NetworkObjectId == byObjectId);
            if (involvesMe) CameraShake.Add(Mathf.Clamp01(impact / 25f));
        }

        /// <summary>Server: a hit's sparks, sound and dent on every machine (weapons, as a crash would).</summary>
        public void PlayHitEverywhere(Vector3 point, float impact)
        {
            if (IsServer) HitFxRpc(point, impact, ulong.MaxValue);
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

        /// <summary>Server: turn this car's controls backwards for <paramref name="seconds"/> (an EMP), where it is driven.</summary>
        public void Scramble(float seconds)
        {
            if (!IsServer) return;
            if (IsOwner) scrambledUntil = Time.time + seconds;
            else ScrambleRpc(seconds);
        }

        // Host only: these move or blind another player's car.
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void ScrambleRpc(float seconds)
        {
            if (!float.IsFinite(seconds)) return;
            scrambledUntil = Time.time + Mathf.Clamp(seconds, 0f, 10f);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void KnockRpc(Vector3 velocityChange, float yawChange, float keepSpeed, bool refillBoost) =>
            ApplyKnock(velocityChange, yawChange, keepSpeed, refillBoost);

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

        void OnLookChanged<T>(T previous, T current) => ApplyLook();

        void ApplyLook()
        {
            car.SetColor(Color);
            if (!visuals) return;
            visuals.SetModel(DrivenModel);
            visuals.SetColor(Color);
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

        /// <summary>Owner, in the room: change car model and paint (remembered for next time).</summary>
        public void ChangeLook(int model, int color)
        {
            if (!IsOwner) return;
            PlayerProfile.CarModel = model;
            PlayerProfile.ColorIndex = color;
            ChangeLookRpc(model, color);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void ChangeLookRpc(int model, int color)
        {
            if (GameManager.Instance && GameManager.Instance.State == GameState.Lobby) ApplyLookChoice(model, color);
        }

        void ApplyLookChoice(int model, int color)
        {
            int models = visuals && visuals.Library ? visuals.Library.Count : 1;
            carModel.Value = (byte)Mathf.Clamp(model, 0, models - 1);
            colorIndex.Value = (sbyte)(color >= 0 && color < SlotColors.Length ? color : PlayerProfile.AutoColor);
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
            if (IsOwner && IsBot && !state.Equals(input.Value)) input.Value = state;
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

        public void SetInputEnabled(bool value)
        {
            if (!IsServer) return;
            inputEnabled.Value = value;
            car.InputEnabled = value;
        }

        /// <summary>Server: moves the car. The owner simulates it, so the owner applies the teleport.</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (!IsServer) return;
            lastTeleportRequest = Time.time;
            if (IsOwner) ApplyTeleport(position, rotation);
            else TeleportRpc(position, rotation);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void TeleportRpc(Vector3 position, Quaternion rotation) => ApplyTeleport(position, rotation);

        void ApplyTeleport(Vector3 position, Quaternion rotation)
        {
            if (!Finite(position) || !float.IsFinite(rotation.x) || !float.IsFinite(rotation.y)
                || !float.IsFinite(rotation.z) || !float.IsFinite(rotation.w)) return;
            rotation = Quaternion.Normalize(rotation);
            car.Teleport(position, rotation);
            networkTransform.Teleport(position, rotation, transform.localScale);
        }
    }
}
