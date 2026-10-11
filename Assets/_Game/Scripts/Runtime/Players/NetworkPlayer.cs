using System;
using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Networking;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>
    /// The networked player (one per connected client), living on its car.
    /// The host simulates the car; the owner only sends input. Name, slot, ready and score are
    /// server-written and replicated to everyone.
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
        readonly NetworkVariable<byte> boostLevel = new(BoostSteps);
        readonly NetworkVariable<CarInputState> input =
            new(writePerm: NetworkVariableWritePermission.Owner);

        CarController car;
        CarInput localInput;
        NetworkTransform networkTransform;

        public CarController Car => car;
        public string DisplayName => displayName.Value.ToString();
        public ulong SteamId => steamId.Value;
        public int Slot => slot.Value;
        public Color Color => slot.Value >= 0 ? SlotColors[slot.Value % SlotColors.Length] : Color.white;
        public bool IsReady => ready.Value;
        public int Score => score.Value;
        public bool IsInWorld => inWorld.Value;
        public float BoostNormalized => boostLevel.Value / (float)BoostSteps;
        public bool IsBoosting => input.Value.Boost && boostLevel.Value > 0;
        public bool IsHostPlayer => OwnerClientId == NetworkManager.ServerClientId;

        void Awake()
        {
            car = GetComponent<CarController>();
            localInput = GetComponent<CarInput>();
            networkTransform = GetComponent<NetworkTransform>();
        }

        public override void OnNetworkSpawn()
        {
            car.Simulate = IsServer;
            if (localInput) localInput.enabled = IsOwner;

            slot.OnValueChanged += OnSlotChanged;
            inWorld.OnValueChanged += OnInWorldChanged;

            if (IsServer)
            {
                var approved = SessionManager.Instance ? SessionManager.Instance.GetApprovedPlayer(OwnerClientId) : null;
                slot.Value = approved?.Slot ?? all.Count;
                displayName.Value = Truncate(approved?.Payload.playerName ?? $"Oyuncu {slot.Value + 1}");
                steamId.Value = approved?.Payload.steamId ?? 0;
            }

            ApplySlot();
            car.SetInWorld(inWorld.Value);
            if (IsOwner) Local = this;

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
            all.Remove(this);
            if (Local == this) Local = null;
            Despawned?.Invoke(this);
        }

        void Update()
        {
            if (!IsSpawned) return;

            if (IsOwner && localInput && localInput.enabled)
            {
                var state = localInput.ReadState();
                if (!state.Equals(input.Value)) input.Value = state;

                if (localInput.ReadyPressedThisFrame) ToggleReady();
            }

            // Host drives physics with it; clients use it only to animate the steering wheels.
            var current = input.Value;
            car.SetInput(current.Throttle, current.Steer, current.Handbrake, current.Boost);

            if (IsServer)
            {
                var level = (byte)Mathf.RoundToInt(car.BoostNormalized * BoostSteps);
                if (level != boostLevel.Value) boostLevel.Value = level;
            }
        }

        void OnSlotChanged(int previous, int current)
        {
            ApplySlot();
            all.Sort((a, b) => a.Slot.CompareTo(b.Slot));
        }

        void OnInWorldChanged(bool previous, bool current) => car.SetInWorld(current);

        void ApplySlot() => car.SetColor(Color);

        static FixedString64Bytes Truncate(string name)
        {
            name = string.IsNullOrWhiteSpace(name) ? "Oyuncu" : name.Trim();
            // FixedString64Bytes holds 61 UTF-8 bytes; keep a safe margin for multi-byte characters.
            if (name.Length > 24) name = name.Substring(0, 24);
            return new FixedString64Bytes(name);
        }

        // ================= Owner -> server requests =================

        public void ToggleReady()
        {
            if (IsOwner) ToggleReadyRpc();
        }

        [Rpc(SendTo.Server)]
        void ToggleReadyRpc()
        {
            if (GameManager.Instance && GameManager.Instance.State == GameState.Lobby)
                ready.Value = !ready.Value;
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
            if (IsServer) inWorld.Value = value;
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (!IsServer) return;
            car.Teleport(position, rotation);
            networkTransform.Teleport(position, rotation, transform.localScale);
        }
    }
}
