using System;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What the procedural party modes (labyrinth, collapsing floor, number floor, capture the flag, stunt race, the
    /// traffic hunt) show everyone, written by the host and replicated: the labyrinth's seed and the stunt map, a timed
    /// phase with a picked number, one byte per floor cell, the two flags, and the street traffic (its seed, and where
    /// every car is, sent often and unreliably). Only one of those modes runs at a time, so they share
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
        readonly NetworkVariable<int> trafficSeed = new();
        NetworkList<byte> cells;
        NetworkList<double> cellDeadlines;

        /// <summary>Any machine: the labyrinth's layout changed (a new round's maze).</summary>
        public event Action<int> MazeSeedChanged;

        public int MazeSeed => mazeSeed.Value;
        /// <summary>This round's street traffic (which cars, in which paint, how many), 0 for none.</summary>
        public int TrafficSeed => trafficSeed.Value;

        /// <summary>Clients: where the street cars are, as the host sent it (its clock, then the packed cars).</summary>
        public event Action<double, byte[]> TrafficReceived;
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
            cellDeadlines = new NetworkList<double>();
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
        /// <summary>Server-clock deadline, 0 for cells without a timed collapse.</summary>
        public double CellDeadline(int index) => cellDeadlines != null && index >= 0 && index < cellDeadlines.Count ? cellDeadlines[index] : 0;
        public double ServerNow => IsSpawned ? NetworkManager.ServerTime.Time : 0;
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

        public void SetTrafficSeed(int seed)
        {
            if (IsServer) trafficSeed.Value = seed;
        }

        /// <summary>Host: where the street cars are now, to everyone else (often; a lost one is replaced by the next).</summary>
        public void SendTraffic(byte[] cars)
        {
            if (IsServer && IsSpawned && NetworkManager.ConnectedClientsIds.Count > 1) TrafficRpc(NetworkManager.ServerTime.Time, cars);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
        void TrafficRpc(double time, byte[] cars)
        {
            if (cars != null && cars.Length <= 4096) TrafficReceived?.Invoke(time, cars);
        }

        /// <summary>Host: an explosion everyone sees and hears (a car wrecked in the derby, a mine going off).</summary>
        public void Boom(Vector3 point, float size)
        {
            if (IsServer && IsSpawned) BoomRpc(point, size);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void BoomRpc(Vector3 point, float size)
        {
            if (!float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z) || !float.IsFinite(size)) return;
            PartyFx.Explosion(point, Mathf.Clamp(size, 0.5f, 20f));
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
            cellDeadlines.Clear();
            for (int i = 0; i < count; i++)
            {
                cells.Add(Solid);
                cellDeadlines.Add(0);
            }
        }

        /// <summary>Host: start a timed warning once; driving over it again cannot postpone collapse.</summary>
        public void WarnCell(int index, double deadline)
        {
            if (!IsServer || index < 0 || index >= cells.Count || StateOf(cells[index]) != Solid) return;
            cellDeadlines[index] = deadline;
            SetCell(index, MakeCell(Warning, 0));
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
