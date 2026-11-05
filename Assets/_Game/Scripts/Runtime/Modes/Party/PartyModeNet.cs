using System;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// One point of a light trail (Tron): whose (the car's slot), where (decimetres from the arena's middle), whether a
    /// new run of the trail starts here (not joined to that owner's point before), and when it was laid (the server's
    /// clock): the trail fades away from its old end, the same on every machine.
    /// </summary>
    public struct TrailPoint : IEquatable<TrailPoint>, INetworkSerializeByMemcpy
    {
        public byte Owner;
        public bool Break;
        public short X, Z;
        public float LaidAt;

        public Vector3 Local => new(X * 0.1f, 0f, Z * 0.1f);

        public static TrailPoint At(int owner, Vector3 local, bool newRun, double laidAt) => new()
        {
            Owner = (byte)Mathf.Clamp(owner, 0, 255),
            Break = newRun,
            X = (short)Mathf.Clamp(Mathf.RoundToInt(local.x * 10f), short.MinValue, short.MaxValue),
            Z = (short)Mathf.Clamp(Mathf.RoundToInt(local.z * 10f), short.MinValue, short.MaxValue),
            LaidAt = (float)laidAt,
        };

        public bool Equals(TrailPoint other) =>
            Owner == other.Owner && Break == other.Break && X == other.X && Z == other.Z && LaidAt.Equals(other.LaidAt);
        public override bool Equals(object obj) => obj is TrailPoint other && Equals(other);
        public override int GetHashCode() => (Owner << 24) ^ (X << 12) ^ Z ^ (Break ? 1 << 30 : 0);
    }

    /// <summary>
    /// What the procedural party modes (labyrinth, collapsing floor, number floor, capture the flag, stunt race, the
    /// traffic hunt, the paint war, the red light, Tron) show everyone, written by the host and replicated: the
    /// labyrinth's seed and the stunt map, a timed phase with a picked number, one byte per floor cell, the two flags,
    /// the light trails, and the street traffic (its seed, and where every car is, sent often and unreliably). Only one
    /// of those modes runs at a time, so they share it. Lives on GameSystems next to the modes; each mode's client side
    /// reads it and draws its world to match.
    /// </summary>
    [GenerateSerializationForType(typeof(TrailPoint))]
    [GenerateSerializationForType(typeof(ArenaHazard))]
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
        // The arena's live hazard (any mode with one: the bomb factory's crane, sumo's wind and boulder).
        readonly NetworkVariable<ArenaHazard> hazard = new();
        NetworkList<byte> cells;
        // Parking: zero is empty; a nonzero appearance seed identifies a parked car in that bay.
        NetworkList<byte> parkedCars;
        NetworkList<double> cellDeadlines;
        NetworkList<TrailPoint> trail;
        // A small count per player slot, for the HUD (a cop's spike strips, a robber's paint bombs); -1 unset.
        NetworkList<sbyte> slotItems;

        /// <summary>
        /// The kinds of <see cref="Splash"/>: a zap of light (caught at the red light), a burst of paint, a spike strip
        /// lying on the road (cops and robbers: the size is its length, and the colour parameter is reused as its yaw
        /// in degrees, 0-359, not a colour).
        /// </summary>
        public const byte SplashZap = 0, SplashPaint = 1, SplashSpikes = 2;

        /// <summary>Any machine: a <see cref="Splash"/> came in (its kind, where, how big, a colour index).</summary>
        public static event Action<byte, Vector3, float, int> Splashed;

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
            parkedCars = new NetworkList<byte>();
            cellDeadlines = new NetworkList<double>();
            trail = new NetworkList<TrailPoint>();
            slotItems = new NetworkList<sbyte>();
            if (!GetComponent<ArenaHazardView>()) gameObject.AddComponent<ArenaHazardView>();
        }

        /// <summary>The arena's live hazard now (Kind none: none), as the host set it.</summary>
        public ArenaHazard Hazard => hazard.Value;

        /// <summary>Host: the arena's live hazard (see <see cref="HazardClock"/>); default for none.</summary>
        public void SetHazard(ArenaHazard value)
        {
            if (IsServer && !hazard.Value.Equals(value)) hazard.Value = value;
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
        public int ParkedCarCount => parkedCars != null ? parkedCars.Count : 0;
        public byte ParkedCar(int index) => parkedCars != null && index >= 0 && index < parkedCars.Count ? parkedCars[index] : (byte)0;

        public void ResetParkedCars(int count)
        {
            if (!IsServer) return;
            parkedCars.Clear();
            for (int i = 0; i < count; i++) parkedCars.Add(0);
        }

        public void SetParkedCar(int index, byte appearance)
        {
            if (IsServer && index >= 0 && index < parkedCars.Count && parkedCars[index] != appearance)
                parkedCars[index] = appearance;
        }
        public int TrailCount => trail != null ? trail.Count : 0;

        /// <summary>Any machine: the item count the host set for <paramref name="slot"/> (<see cref="SetItem"/>), or -1.</summary>
        public int Item(int slot) => slotItems != null && slot >= 0 && slot < slotItems.Count ? slotItems[slot] : -1;

        /// <summary>Host: a player slot's item count for every machine's HUD (a mode's own meaning; -1 clears it).</summary>
        public void SetItem(int slot, int count)
        {
            if (!IsServer || !IsSpawned || slot < 0 || slot >= MaxSlots) return;
            while (slotItems.Count <= slot) slotItems.Add(-1);
            sbyte value = (sbyte)Mathf.Clamp(count, -1, sbyte.MaxValue);
            if (slotItems[slot] != value) slotItems[slot] = value;
        }

        /// <summary>Host: every slot's item count cleared (a round's start).</summary>
        public void ClearItems()
        {
            if (!IsServer || !IsSpawned) return;
            slotItems.Clear();
        }

        const int MaxSlots = 16;
        public TrailPoint Trail(int index) => trail[index];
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

        /// <summary>Host: the light trails start over (a new round).</summary>
        public void ClearTrail()
        {
            if (IsServer) trail.Clear();
        }

        /// <summary>Host: one more point of a light trail.</summary>
        public void AddTrailPoint(TrailPoint point)
        {
            if (IsServer) trail.Add(point);
        }

        /// <summary>Host: an effect everyone sees and hears at <paramref name="point"/> (see <see cref="SplashZap"/>).</summary>
        public void Splash(byte kind, Vector3 point, float size, int color = 0)
        {
            if (IsServer && IsSpawned) SplashRpc(kind, point, size, color);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void SplashRpc(byte kind, Vector3 point, float size, int color)
        {
            if (!float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z) || !float.IsFinite(size)) return;
            size = Mathf.Clamp(size, 0.2f, 30f);
            PartyFx.Splash(kind, point, size, color);
            Splashed?.Invoke(kind, point, size, color);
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

        /// <summary>Host: a mine explosion with a sand plume, reproduced locally for everyone.</summary>
        public void MineBoom(Vector3 point, float size)
        {
            if (IsServer && IsSpawned) MineBoomRpc(point, size);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void MineBoomRpc(Vector3 point, float size)
        {
            if (!float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z) || !float.IsFinite(size)) return;
            PartyFx.MineExplosion(point, Mathf.Clamp(size, 0.5f, 20f));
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
