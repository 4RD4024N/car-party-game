using System.Collections.Generic;
using CarParty.Core;
using CarParty.Players;
using Unity.Collections;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The paint war's fine floor: every physics step each grounded car paints its footprint (one size for every car) and the way it came since the last step.
    /// The host's grid is the score. A client paints its own from the cars it sees, with the same code, and the host keeps it true:
    /// rows of its grid in turn (the whole floor every few seconds), the whole floor to a late joiner and at the whistle, a bomb's splash as an event.
    /// </summary>
    public partial class PaintMode
    {
        /// <summary>Paint texels along one mask cell: 0.5 m texels on 3 m cells, 240 a side.</summary>
        public const int TexelsPerCell = 6;
        public const int FineSide = ModelledCells * TexelsPerCell;

        [Header("Footprint")]
        [Tooltip("What a car paints under itself (m), centred on it along its heading: the same for every car, whatever its model.")]
        [SerializeField] float footprintWidth = 2f;
        [SerializeField] float footprintLength = 4.5f;

        // the host's rows to the clients: this many every so often (the whole floor in 4 s), and how long a client's own fresh paint outlasts them (physics steps)
        const int SliceRows = 15, HoldTicks = 50;
        const float SliceEvery = 0.25f, MaxSweep = 10f;

        PaintGrid grid;
        string gridScene;

        float TexelSize => cellSize / TexelsPerCell;

        /// <summary>The fine floor, masked for this round's arena.</summary>
        PaintGrid Grid
        {
            get
            {
                string scene = ArenaScene;
                if (grid != null && gridScene == scene) return grid;
                grid ??= new PaintGrid(FineSide, TexelSize);
                gridScene = scene;
                grid.SetMask(Mask, Side, TexelsPerCell, MaskSolid);
                return grid;
            }
        }

        /// <summary>Texels held by each paint ([0] bare): the score on the host.</summary>
        int[] Counts => Grid.Counts;

        /// <summary>Texels of the floor that can take paint: what a share is a share of.</summary>
        public int PaintableTexels => Grid.Paintable;

        /// <summary>Square metres one texel stands for.</summary>
        public float TexelArea => TexelSize * TexelSize;

        public float FootprintWidth => footprintWidth;
        public float FootprintLength => footprintLength;

        /// <summary>The paint on the floor under a point (0 bare, 1-8), on this machine's grid.</summary>
        public int PaintAt(Vector3 position) => Grid.AtPoint(position.x - center.x + Half, position.z - center.z + Half);

        /// <summary>The paint in the middle of a mask cell: the coarse look the bombs' aim and the bots go by.</summary>
        int CoarsePaint(int cell) =>
            Grid.At(cell % Side * TexelsPerCell + TexelsPerCell / 2, cell / Side * TexelsPerCell + TexelsPerCell / 2);

        struct Track
        {
            public float X, Z, Yaw;
            public int Step;
        }

        // by player slot: where each car was painted last, and on which step
        readonly Track[] tracks = new Track[32];
        int stampStep;

        void FixedUpdate()
        {
            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned || gm.Mode != this || gm.State != GameState.Playing) return;
            bool host = gm.IsServer;
            if (host && !playing) return;
            var floor = Grid;
            floor.TrackStamps = !host;
            floor.NextTick();
            stampStep++;
            float halfWidth = footprintWidth * 0.5f, halfLength = footprintLength * 0.5f, fallY = center.y - fallDepth;
            float originX = center.x - Half, originZ = center.z - Half;
            var all = NetworkPlayer.All;
            for (int n = 0; n < all.Count; n++)
            {
                var p = all[n];
                if (!p) continue;
                int slot = p.Slot;
                if ((uint)slot >= (uint)tracks.Length) continue;
                ref Track track = ref tracks[slot];
                int paint = 0;
                // the rules for painting: in the round, not being put somewhere else, wheels on the ground
                if (p.IsInWorld && !p.TeleportPending && p.Car && p.Car.GroundedWheelCount > 0)
                    paint = host ? paintOf.TryGetValue(p, out int mine) ? mine : 0 : PaintOfLocal(p);
                var body = p.transform;
                Vector3 position = body.position;
                if (paint <= 0 || paint > PaintGrid.MaxPaint || position.y < fallY)
                {
                    track.Step = 0;
                    continue;
                }
                Vector3 forward = body.forward;
                float x = position.x - originX, z = position.z - originZ, yaw = Mathf.Atan2(forward.x, forward.z);
                float dx = x - track.X, dz = z - track.Z;
                if (track.Step == stampStep - 1 && dx * dx + dz * dz < MaxSweep * MaxSweep)
                    floor.StampSweep(track.X, track.Z, track.Yaw, x, z, yaw, halfWidth, halfLength, (byte)paint);
                else
                    floor.StampRect(x, z, Mathf.Sin(yaw), Mathf.Cos(yaw), halfWidth, halfLength, (byte)paint);
                track.X = x;
                track.Z = z;
                track.Yaw = yaw;
                track.Step = stampStep;
            }
        }

        /// <summary>Host: a bomb's splash, a disc in metres; the clients paint the same from the splash event.</summary>
        void SplashPaint(PartyModeNet net, Vector3 at, float radius, int paint)
        {
            Grid.StampDisc(at.x - center.x + Half, at.z - center.z + Half, radius, (byte)paint);
            net.Splash(PartyModeNet.SplashPaint, at + Vector3.up * 0.3f, radius, paint - 1);
        }

        // host: when each client is due the whole floor (float.MaxValue: has it)
        readonly Dictionary<ulong, float> floorDue = new();
        byte[] rowBuffer;
        float nextSliceAt;
        int sliceRow;

        /// <summary>Host: bare floor everywhere for a new round.</summary>
        void ResetPaint(PartyModeNet net)
        {
            Grid.Clear();
            System.Array.Clear(tracks, 0, tracks.Length);
            floorDue.Clear();
            sliceRow = 0;
            if (!net || !net.IsSpawned) return;
            var ids = net.NetworkManager.ConnectedClientsIds;
            for (int i = 0; i < ids.Count; i++) floorDue[ids[i]] = float.MaxValue;
            net.ClearPaint();
        }

        /// <summary>Host, while playing: the next rows to everyone, the whole floor to whoever joined since.</summary>
        void SyncPaint(PartyModeNet net)
        {
            if (!net.HasRemoteClients)
            {
                floorDue.Clear();
                return;
            }
            float now = Time.unscaledTime;
            var ids = net.NetworkManager.ConnectedClientsIds;
            ulong local = net.NetworkManager.LocalClientId;
            for (int i = 0; i < ids.Count; i++)
            {
                ulong id = ids[i];
                if (id == local) continue;
                // a moment after it shows up: its copy of the scene's objects is in by then
                if (!floorDue.TryGetValue(id, out float due)) floorDue[id] = now + 1f;
                else if (now >= due)
                {
                    floorDue[id] = float.MaxValue;
                    SendFloor(net, id);
                }
            }
            if (now < nextSliceAt) return;
            nextSliceAt = now + SliceEvery;
            SendRows(net, sliceRow, SliceRows, false, PartyModeNet.Nobody);
            sliceRow = (sliceRow + SliceRows) % FineSide;
        }

        void SendFloor(PartyModeNet net, ulong only)
        {
            for (int row = 0; row < FineSide; row += PartyModeNet.MaxPaintRows)
                SendRows(net, row, Mathf.Min(PartyModeNet.MaxPaintRows, FineSide - row), true, only);
        }

        void SendRows(PartyModeNet net, int firstRow, int rows, bool exact, ulong only)
        {
            var floor = Grid;
            rowBuffer ??= new byte[floor.EncodedMax(PartyModeNet.MaxPaintRows)];
            int length = floor.Encode(firstRow, rows, rowBuffer);
            var data = new byte[length];
            System.Buffer.BlockCopy(rowBuffer, 0, data, 0, length);
            net.SendPaintRows(firstRow, rows, data, exact, only);
        }

        void OnEnable()
        {
            PartyModeNet.PaintRows += OnPaintRows;
            PartyModeNet.PaintCleared += OnPaintCleared;
            PartyModeNet.Splashed += OnSplashed;
        }

        void OnDisable()
        {
            PartyModeNet.PaintRows -= OnPaintRows;
            PartyModeNet.PaintCleared -= OnPaintCleared;
            PartyModeNet.Splashed -= OnSplashed;
        }

        static bool OnAClient
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.IsSpawned && !gm.IsServer;
            }
        }

        void OnPaintRows(int firstRow, int rows, byte[] data, bool exact)
        {
            if (OnAClient) Grid.Decode(firstRow, rows, data, data.Length, exact ? 0 : HoldTicks);
        }

        void OnPaintCleared()
        {
            if (!OnAClient) return;
            Grid.Clear();
            System.Array.Clear(tracks, 0, tracks.Length);
        }

        void OnSplashed(byte kind, Vector3 point, float size, int color)
        {
            if (kind != PartyModeNet.SplashPaint || !OnAClient || GameManager.Instance.Mode != this) return;
            if (color < 0 || color >= PaintGrid.MaxPaint) return;
            Grid.StampDisc(point.x - center.x + Half, point.z - center.z + Half, size, (byte)(color + 1));
        }

        Texture2D texture, maskTexture;
        float[] grain;
        readonly Color32[] paintColours = new Color32[PaintGrid.MaxPaint + 1];

        // the paint's picture, a texel a grid texel: colour times its alpha (bare is clear black), so the layer's shader gets the true colour back at an edge;
        // and where paint can lie at all, for that shader to keep its wobbling edges off the solid things
        void BuildPaintTextures()
        {
            var floor = Grid;
            texture = new Texture2D(FineSide, FineSide, TextureFormat.RGBA32, false) { name = "PaintFloor", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            maskTexture = new Texture2D(FineSide, FineSide, TextureFormat.R8, false, true) { name = "PaintFloorMask", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            grain = new float[FineSide * FineSide];
            var random = new System.Random(4021);
            for (int i = 0; i < grain.Length; i++) grain[i] = 0.9f + (float)random.NextDouble() * 0.1f;
            for (int paint = 1; paint <= PaintGrid.MaxPaint; paint++) paintColours[paint] = PaintColor(paint);
            NativeArray<byte> open = maskTexture.GetRawTextureData<byte>();
            for (int z = 0; z < FineSide; z++)
            for (int x = 0; x < FineSide; x++)
                open[z * FineSide + x] = floor.IsSolid(x, z) ? (byte)0 : (byte)255;
            maskTexture.Apply(false);
            floor.MarkAllDirty();
            FlushPaint();
        }

        /// <summary>Redraws the texels changed since the last call (only those are written; nothing on a frame without paint).</summary>
        void FlushPaint()
        {
            if (!texture || grid == null || !grid.TakeDirty(out int x0, out int z0, out int x1, out int z1)) return;
            NativeArray<Color32> raw = texture.GetRawTextureData<Color32>();
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = z * FineSide + x;
                int paint = grid.At(x, z);
                if (paint == 0)
                {
                    raw[i] = default;
                    continue;
                }
                Color32 colour = paintColours[paint];
                float g = grain[i];
                raw[i] = new Color32((byte)(colour.r * g), (byte)(colour.g * g), (byte)(colour.b * g), 255);
            }
            texture.Apply(false);
        }
    }
}
