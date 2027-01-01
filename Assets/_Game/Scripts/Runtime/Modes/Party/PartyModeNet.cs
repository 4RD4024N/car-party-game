using System;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>One light trail point (Tron): owner slot, position in decimetres from the arena middle, new-run flag, server-clock time laid</summary>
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

    /// <summary>Host-written replicated state shared by the procedural party modes (maze seed, floor cells, flags, trails, street traffic); lives on GameSystems</summary>
    [GenerateSerializationForType(typeof(TrailPoint))]
    [GenerateSerializationForType(typeof(ArenaHazard))]
    [GenerateSerializationForType(typeof(HillRing))]
    public class PartyModeNet : NetworkBehaviour
    {
        public const ulong Nobody = ulong.MaxValue;

        /// <summary>Cell byte: low two bits the state, the next three a label (0 none, 1-4 the number on it)</summary>
        public const byte Solid = 0, Warning = 1, Gone = 2, Fading = 3;

        public static PartyModeNet Instance { get; private set; }

        readonly NetworkVariable<int> mazeSeed = new();
        readonly NetworkVariable<byte> phase = new();
        readonly NetworkVariable<double> phaseEndsAt = new();
        readonly NetworkVariable<byte> pick = new();
        readonly NetworkVariable<Vector3> redFlag = new();
        readonly NetworkVariable<Vector3> blueFlag = new();
        readonly NetworkVariable<ulong> redCarrier = new(Nobody);
        readonly NetworkVariable<ulong> blueCarrier = new(Nobody);
        readonly NetworkVariable<int> trafficSeed = new();
        // the arena's live hazard (bomb factory crane, sumo wind and boulder)
        readonly NetworkVariable<ArenaHazard> hazard = new();
        // king of the hill: where the ring is, where it goes next and when
        readonly NetworkVariable<HillRing> hillRing = new();
        NetworkList<byte> cells;
        // the small pieces of a floor that breaks up piece by piece (Spleef); cells are its blocks then
        readonly FloorField floor = new();
        // Parking: zero is empty; a nonzero appearance seed identifies a parked car in that bay
        NetworkList<byte> parkedCars;
        NetworkList<double> cellDeadlines;
        NetworkList<TrailPoint> trail;
        // rising lava's climb: how high the lava is, and what falls or has fallen on the road
        readonly NetworkVariable<LavaTide> lava = new();
        NetworkList<ClimbFall> falls;
        // A small count per player slot, for the HUD; -1 unset
        NetworkList<sbyte> slotItems;
        // a gauge per player slot in percent (a robber's arrest)
        NetworkList<byte> slotGauges;
        // the other gauge of a slot (the bag a robber is loading)
        NetworkList<byte> slotSecondGauges;

        /// <summary>Kinds of Splash: zap, paint burst, ping (a map rig's own effect, colour says which), stone (Medusa's catch: slot and heading)</summary>
        public const byte SplashZap = 0, SplashPaint = 1, SplashPing = 3, SplashStone = 4;

        public static event Action<byte, Vector3, float, int> Splashed;

        public event Action<int> MazeSeedChanged;

        public int MazeSeed => mazeSeed.Value;
        public int TrafficSeed => trafficSeed.Value;

        public event Action<double, byte[]> TrafficReceived;
        public int Phase => phase.Value;
        public int Pick => pick.Value;
        public float PhaseRemaining => IsSpawned ? Mathf.Max(0f, (float)(phaseEndsAt.Value - NetworkManager.ServerTime.Time)) : 0f;
        public int CellCount => cells != null ? cells.Count : 0;
        /// <summary>Goes up with every change of the cells, on every machine (see <see cref="CellWatch"/>)</summary>
        public int CellsVersion { get; private set; }
        public Vector3 RedFlag => redFlag.Value;
        public Vector3 BlueFlag => blueFlag.Value;
        public ulong RedCarrier => redCarrier.Value;
        public ulong BlueCarrier => blueCarrier.Value;

        void Awake()
        {
            Instance = this;
            cells = new NetworkList<byte>();
            cells.OnListChanged += _ => CellsVersion++;
            parkedCars = new NetworkList<byte>();
            cellDeadlines = new NetworkList<double>();
            trail = new NetworkList<TrailPoint>();
            falls = new NetworkList<ClimbFall>();
            slotItems = new NetworkList<sbyte>();
            slotGauges = new NetworkList<byte>();
            slotSecondGauges = new NetworkList<byte>();
            if (!GetComponent<ArenaHazardView>()) gameObject.AddComponent<ArenaHazardView>();
        }

        public ArenaHazard Hazard => hazard.Value;

        /// <summary>Host: the arena's live hazard (see <see cref="HazardClock"/>); default for none.</summary>
        public void SetHazard(ArenaHazard value)
        {
            if (IsServer && !hazard.Value.Equals(value)) hazard.Value = value;
        }

        public HillRing HillRing => hillRing.Value;

        public void SetHillRing(HillRing value)
        {
            if (IsServer && !hillRing.Value.Equals(value)) hillRing.Value = value;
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

        public int Item(int slot) => slotItems != null && slot >= 0 && slot < slotItems.Count ? slotItems[slot] : -1;

        public void SetItem(int slot, int count)
        {
            if (!IsServer || !IsSpawned || slot < 0 || slot >= MaxSlots) return;
            while (slotItems.Count <= slot) slotItems.Add(-1);
            sbyte value = (sbyte)Mathf.Clamp(count, -1, sbyte.MaxValue);
            if (slotItems[slot] != value) slotItems[slot] = value;
        }

        public void ClearItems()
        {
            if (!IsServer || !IsSpawned) return;
            slotItems.Clear();
        }

        /// <summary>A player's gauge, 0..1.</summary>
        public float Gauge(int slot) => Read(slotGauges, slot);

        /// <summary>A player's other gauge, 0..1: both may run at once.</summary>
        public float SecondGauge(int slot) => Read(slotSecondGauges, slot);

        static float Read(NetworkList<byte> gauges, int slot) => gauges != null && slot >= 0 && slot < gauges.Count ? gauges[slot] * 0.01f : 0f;

        /// <summary>Host: a player's gauge, sent in steps of five percent.</summary>
        public void SetGauge(int slot, float share) => Write(slotGauges, slot, share);

        public void SetSecondGauge(int slot, float share) => Write(slotSecondGauges, slot, share);

        void Write(NetworkList<byte> gauges, int slot, float share)
        {
            if (!IsServer || !IsSpawned || slot < 0 || slot >= MaxSlots) return;
            byte value = (byte)(Mathf.CeilToInt(Mathf.Clamp01(share) * 20f) * 5);
            if (value == 0 && slot >= gauges.Count) return;
            while (gauges.Count <= slot) gauges.Add(0);
            if (gauges[slot] != value) gauges[slot] = value;
        }

        public void ClearGauges()
        {
            if (!IsServer || !IsSpawned) return;
            if (slotGauges.Count > 0) slotGauges.Clear();
            if (slotSecondGauges.Count > 0) slotSecondGauges.Clear();
        }

        const int MaxSlots = 16;
        public TrailPoint Trail(int index) => trail[index];
        public double CellDeadline(int index) => cellDeadlines != null && index >= 0 && index < cellDeadlines.Count ? cellDeadlines[index] : 0;
        public double ServerNow => IsSpawned ? NetworkManager.ServerTime.Time : 0;
        public static int StateOf(byte cell) => cell & 3;
        public static int LabelOf(byte cell) => (cell >> 2) & 7;
        public static byte MakeCell(int state, int label) => (byte)((state & 3) | ((label & 7) << 2));


        public void SetMazeSeed(int seed)
        {
            if (!IsServer) return;
            if (seed == 0) seed = 1;
            mazeSeed.Value = seed;
            // host draws it now: the round's spawns are placed in it right after
            if (!IsSpawned) MazeSeedChanged?.Invoke(seed);
        }

        public void SetTrafficSeed(int seed)
        {
            if (IsServer) trafficSeed.Value = seed;
        }

        /// <summary>Host: where the street cars are now (often; a lost update is replaced by the next)</summary>
        public void SendTraffic(byte[] cars)
        {
            if (IsServer && IsSpawned && NetworkManager.ConnectedClientsIds.Count > 1) TrafficRpc(NetworkManager.ServerTime.Time, cars);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
        void TrafficRpc(double time, byte[] cars)
        {
            if (cars != null && cars.Length <= 4096) TrafficReceived?.Invoke(time, cars);
        }

        /// <summary>The climb's lava over the start, moving on by itself between the host's updates.</summary>
        public float LavaLevel => lava.Value.At(ServerNow);

        /// <summary>Host: the lava is this high now and rises this fast (m/s).</summary>
        public void SetLava(float height, float speed)
        {
            if (IsServer) lava.Value = new LavaTide { Height = height, Speed = speed, Since = ServerNow };
        }

        public int FallCount => falls != null ? falls.Count : 0;
        public ClimbFall Fall(int index) => falls[index];

        public void AddFall(ClimbFall fall)
        {
            if (IsServer) falls.Add(fall);
        }

        public void RemoveFall(int index)
        {
            if (IsServer && index >= 0 && index < falls.Count) falls.RemoveAt(index);
        }

        public void ClearFalls()
        {
            if (IsServer && falls.Count > 0) falls.Clear();
        }

        public void ClearTrail()
        {
            if (IsServer) trail.Clear();
        }

        public void AddTrailPoint(TrailPoint point)
        {
            if (IsServer) trail.Add(point);
        }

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

        /// <summary>Paint war, clients: rows of the host's floor (first row, count, PaintGrid.Encode data, whether they overrule local paint), and the floor bared</summary>
        public static event Action<int, int, byte[], bool> PaintRows;
        public static event Action PaintCleared;

        /// <summary>Most rows of the paint floor in one message (240 texels a row, at most half a byte each: under 4 KB)</summary>
        public const int MaxPaintRows = 30;

        public bool HasRemoteClients => IsServer && IsSpawned && NetworkManager.ConnectedClientsIds.Count > 1;

        /// <summary>Host: the paint floor's rows to every client, or to one (a late joiner)</summary>
        public void SendPaintRows(int firstRow, int rows, byte[] data, bool exact, ulong only = Nobody)
        {
            if (!IsServer || !IsSpawned || data == null) return;
            if (only == Nobody) PaintRowsRpc((ushort)firstRow, (byte)rows, data, exact);
            else if (only != NetworkManager.LocalClientId && NetworkObject.IsNetworkVisibleTo(only))
                PaintRowsToRpc((ushort)firstRow, (byte)rows, data, exact, RpcTarget.Single(only, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        void PaintRowsRpc(ushort firstRow, byte rows, byte[] data, bool exact) => OnPaintRows(firstRow, rows, data, exact);

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void PaintRowsToRpc(ushort firstRow, byte rows, byte[] data, bool exact, RpcParams rpcParams) => OnPaintRows(firstRow, rows, data, exact);

        void OnPaintRows(int firstRow, int rows, byte[] data, bool exact)
        {
            if (IsServer || data == null || rows <= 0 || rows > MaxPaintRows || data.Length > 1 + MaxPaintRows * 128) return;
            PaintRows?.Invoke(firstRow, rows, data, exact);
        }

        /// <summary>Host: a new paint round, every client's floor bare</summary>
        public void ClearPaint()
        {
            if (IsServer && IsSpawned) PaintClearRpc();
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        void PaintClearRpc()
        {
            if (!IsServer) PaintCleared?.Invoke();
        }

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

        public void MineBoom(Vector3 point, float size)
        {
            if (IsServer && IsSpawned) MineBoomRpc(point, size);
        }

        /// <summary>The minefield, on a driver's own machine: the squares of the mines near it, for its radar</summary>
        public static event Action<ushort[]> MinesNear;

        /// <summary>Host: the mines near a player, to that player alone</summary>
        public void SendMinesNear(ulong client, ushort[] found)
        {
            if (IsServer && IsSpawned && found != null) MinesNearRpc(found, RpcTarget.Single(client, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void MinesNearRpc(ushort[] found, RpcParams rpcParams)
        {
            if (found == null || found.Length > 512) return;
            MinesNear?.Invoke(found);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void MineBoomRpc(Vector3 point, float size)
        {
            if (!float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z) || !float.IsFinite(size)) return;
            PartyFx.MineExplosion(point, Mathf.Clamp(size, 0.5f, 20f));
        }

        public void SetPhase(int value, float duration, int picked = 0)
        {
            if (!IsServer) return;
            phase.Value = (byte)value;
            pick.Value = (byte)picked;
            phaseEndsAt.Value = NetworkManager.ServerTime.Time + duration;
        }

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

        /// <summary>The small pieces of a floor that breaks up (Spleef)</summary>
        public FloorField Floor => floor;

        /// <summary>Host: start a timed warning once; driving over it again cannot postpone collapse</summary>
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
