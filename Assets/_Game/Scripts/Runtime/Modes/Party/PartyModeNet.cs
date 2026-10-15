using System;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What the procedural party modes (labyrinth, collapsing floor, number floor, capture the flag, stunt race) show
    /// everyone, written by the host and replicated: the labyrinth's seed and the stunt map, a timed phase with a
    /// picked number, one byte per floor cell, and the two flags. Only one of those modes runs at a time, so they share
    /// it. Lives on GameSystems next to the modes; each mode's client side reads it and draws its world to match.
    /// </summary>
    public class PartyModeNet : NetworkBehaviour
    {
        public const ulong Nobody = ulong.MaxValue;

        /// <summary>Cell byte: low two bits the state, the next three a label (0 none, 1-4 the number on it).</summary>
        public const byte Solid = 0, Warning = 1, Gone = 2, Fading = 3;

        public static PartyModeNet Instance { get; private set; }

        readonly NetworkVariable<int> mazeSeed = new();
        readonly NetworkVariable<byte> stuntMap = new();
        readonly NetworkVariable<byte> phase = new();
        readonly NetworkVariable<double> phaseEndsAt = new();
        readonly NetworkVariable<byte> pick = new();
        readonly NetworkVariable<Vector3> redFlag = new();
        readonly NetworkVariable<Vector3> blueFlag = new();
        readonly NetworkVariable<ulong> redCarrier = new(Nobody);
        readonly NetworkVariable<ulong> blueCarrier = new(Nobody);
        NetworkList<byte> cells;

        /// <summary>Any machine: the labyrinth's layout changed (a new round's maze).</summary>
        public event Action<int> MazeSeedChanged;

        public int MazeSeed => mazeSeed.Value;
        public int StuntMap => stuntMap.Value;
        public int Phase => phase.Value;
        public int Pick => pick.Value;
        public float PhaseRemaining => IsSpawned ? Mathf.Max(0f, (float)(phaseEndsAt.Value - NetworkManager.ServerTime.Time)) : 0f;
        public int CellCount => cells != null ? cells.Count : 0;
        public Vector3 RedFlag => redFlag.Value;
        public Vector3 BlueFlag => blueFlag.Value;
        public ulong RedCarrier => redCarrier.Value;
        public ulong BlueCarrier => blueCarrier.Value;

        void Awake()
        {
            Instance = this;
            cells = new NetworkList<byte>();
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            mazeSeed.OnValueChanged += OnMazeSeed;
            if (mazeSeed.Value != 0) MazeSeedChanged?.Invoke(mazeSeed.Value);
        }

        public override void OnNetworkDespawn() => mazeSeed.OnValueChanged -= OnMazeSeed;

        void OnMazeSeed(int previous, int current) => MazeSeedChanged?.Invoke(current);

        public byte Cell(int index) => cells != null && index >= 0 && index < cells.Count ? cells[index] : (byte)0;
        public static int StateOf(byte cell) => cell & 3;
        public static int LabelOf(byte cell) => (cell >> 2) & 7;
        public static byte MakeCell(int state, int label) => (byte)((state & 3) | ((label & 7) << 2));

        // ================= Host =================

        public void SetMazeSeed(int seed)
        {
            if (!IsServer) return;
            if (seed == 0) seed = 1;
            mazeSeed.Value = seed;
            // The host draws it now: the round's spawns are placed in it straight after.
            if (!IsSpawned) MazeSeedChanged?.Invoke(seed);
        }

        public void SetStuntMap(int map)
        {
            if (IsServer) stuntMap.Value = (byte)Mathf.Clamp(map, 0, 255);
        }

        public void SetPhase(int value, float duration, int picked = 0)
        {
            if (!IsServer) return;
            phase.Value = (byte)value;
            pick.Value = (byte)picked;
            phaseEndsAt.Value = NetworkManager.ServerTime.Time + duration;
        }

        /// <summary>Host: a fresh floor of <paramref name="count"/> cells, all solid.</summary>
        public void ResetCells(int count)
        {
            if (!IsServer) return;
            cells.Clear();
            for (int i = 0; i < count; i++) cells.Add(Solid);
        }

        public void SetCell(int index, byte value)
        {
            if (!IsServer || index < 0 || index >= cells.Count) return;
            if (cells[index] != value) cells[index] = value;
        }

        public void SetFlags(Vector3 red, ulong redHeldBy, Vector3 blue, ulong blueHeldBy)
        {
            if (!IsServer) return;
            if ((redFlag.Value - red).sqrMagnitude > 0.0001f) redFlag.Value = red;
            if ((blueFlag.Value - blue).sqrMagnitude > 0.0001f) blueFlag.Value = blue;
            if (redCarrier.Value != redHeldBy) redCarrier.Value = redHeldBy;
            if (blueCarrier.Value != blueHeldBy) blueCarrier.Value = blueHeldBy;
        }
    }
}
