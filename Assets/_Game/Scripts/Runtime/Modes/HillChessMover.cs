using System;
using CarParty.Audio;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The giant chessboard's moving pieces (Map_Hill_03, "Dev Satranç Parkı" of TAÇ KAPMA). Six big pieces each walk
    /// their own few squares, there and back, one square a move; every <see cref="Period"/> seconds the next of them
    /// moves. The square it is going to glows <see cref="Warn"/> seconds first (<see cref="target"/>), then it slides
    /// there - the knight hops its L - as a kinematic body, shoving any car in its way.
    /// <para>
    /// Everything is a function of the server's clock (as <see cref="Rotator"/>), so every machine shows the same piece
    /// on the same square at the same moment without anything being synced; the walks are fixed, so a piece's square at
    /// any time is worked out directly from how many moves it has made. No walk crosses another's squares, the starts,
    /// the dais or its ramps.
    /// </para>
    /// </summary>
    public class HillChessMover : MonoBehaviour
    {
        /// <summary>Seconds between moves (one piece each time), the warning before one, and how long it takes.</summary>
        public const float Period = 10f, Warn = 2f, SlideTime = 1.5f, HopTime = 1.3f, HopHeight = 3f;

        /// <summary>
        /// The pieces, in the order they move, by the model each one is (Art/Arenas/&lt;key&gt;.fbx): the white rook on
        /// the a-file, the black knight, the black pawn, the white bishop, the black rook on the h-file, the white pawn.
        /// </summary>
        public static readonly string[] PieceModels =
        {
            "HillChessRook", "HillChessKnightDark", "HillChessPawnDark", "HillChessBishop", "HillChessRookDark", "HillChessPawn",
        };

        // Each piece's squares (file, rank; a1 = 0, 0), walked from the first to the last and back. The knight's are
        // knight's moves apart and it hops; the rest slide to the next square (the bishop along a diagonal).
        static readonly Vector2Int[][] Walks =
        {
            new[] { new Vector2Int(0, 4), new Vector2Int(0, 5), new Vector2Int(0, 6), new Vector2Int(0, 7) },
            new[] { new Vector2Int(5, 5), new Vector2Int(6, 7), new Vector2Int(7, 5), new Vector2Int(5, 6), new Vector2Int(7, 7) },
            new[] { new Vector2Int(5, 2), new Vector2Int(5, 1), new Vector2Int(5, 0) },
            new[] { new Vector2Int(3, 0), new Vector2Int(2, 1), new Vector2Int(1, 2), new Vector2Int(0, 3) },
            new[] { new Vector2Int(7, 0), new Vector2Int(7, 1), new Vector2Int(7, 2), new Vector2Int(7, 3) },
            new[] { new Vector2Int(2, 5), new Vector2Int(2, 6), new Vector2Int(2, 7) },
        };
        const int Knight = 1;

        [Serializable]
        public class Piece
        {
            public Rigidbody body;
            [Tooltip("The model's facing in the piece's own space (the knight turns to where it hops); zero: never turns.")]
            public Vector3 localForward;
        }

        [SerializeField] Piece[] pieces = Array.Empty<Piece>();
        [Tooltip("World centre of square a1 on the board's top, and the step to the next file / rank.")]
        [SerializeField] Vector3 a1, fileStep = new(6f, 0f, 0f), rankStep = new(0f, 0f, 6f);
        [Tooltip("The glowing frame shown on the square a piece is about to move to.")]
        [SerializeField] Transform target;
        [SerializeField] Light glow;
        [SerializeField] float glowIntensity = 30f;
        [SerializeField] float targetLift = 0.05f;

        Renderer[] targetRenderers = Array.Empty<Renderer>();
        long shownStep = long.MinValue;
        bool landedSound;

#if UNITY_EDITOR
        /// <summary>Editor (the map's builder): the pieces, the board's frame and the target.</summary>
        public void Configure(Piece[] pieces, Vector3 a1, Vector3 fileStep, Vector3 rankStep, Transform target, Light glow)
        {
            this.pieces = pieces;
            this.a1 = a1;
            this.fileStep = fileStep;
            this.rankStep = rankStep;
            this.target = target;
            this.glow = glow;
        }
#endif

        /// <summary>World position of a square's centre on the board's top.</summary>
        public Vector3 Square(Vector2Int s) => a1 + fileStep * s.x + rankStep * s.y;

        /// <summary>Where piece <paramref name="index"/> stands before any move (for the builder's layout).</summary>
        public static Vector2Int StartSquare(int index) => Walks[index][0];

        void Awake()
        {
            foreach (var p in pieces)
            {
                if (p == null || !p.body) continue;
                p.body.isKinematic = true;
                p.body.interpolation = RigidbodyInterpolation.Interpolate;
                Fx.SurfaceLibrary.AttachToObject(p.body.gameObject); // its surfaces slide with it
            }
            if (target) targetRenderers = target.GetComponentsInChildren<Renderer>(true);
            ShowTarget(false, 0f);
            Place(Now(), teleport: true);
        }

        void FixedUpdate() => Place(Now(), teleport: false);

        void Update()
        {
            // The warning frame and its light: a cosmetic pulse, on every machine from the same clock.
            double now = Now();
            long step = (long)Math.Floor(now / Period);
            float phase = (float)(now - step * (double)Period);
            int mover = (int)(((step % Walks.Length) + Walks.Length) % Walks.Length);
            if (mover >= pieces.Length) return;
            long moves = Moves(mover, step);
            var from = At(mover, moves - 1);
            var to = At(mover, moves);
            float travel = mover == Knight ? HopTime : SlideTime;
            bool showing = from != to && phase < Warn + travel;
            if (showing && target)
            {
                target.position = Square(to) + Vector3.up * targetLift;
                target.rotation = Quaternion.LookRotation(rankStep.normalized, Vector3.up);
                float urgency = Mathf.Clamp01(phase / Warn);
                float pulse = 0.5f + 0.5f * Mathf.Sin(phase * Mathf.Lerp(8f, 22f, urgency));
                float fade = phase > Warn ? 1f - Mathf.Clamp01((phase - Warn) / travel) : 1f;
                target.localScale = Vector3.one * (1f + 0.06f * pulse);
                ShowTarget(true, (0.4f + 0.6f * pulse) * fade);
                if (shownStep != step)
                {
                    shownStep = step;
                    landedSound = false;
                    SoundBank.PlayAt(SoundBank.Ding, target.position, 0.5f);
                }
            }
            else ShowTarget(false, 0f);
            if (from != to && !landedSound && shownStep == step && phase >= Warn + travel)
            {
                landedSound = true;
                SoundBank.PlayAt(SoundBank.Bump, Square(to), 1f);
            }
        }

        void ShowTarget(bool on, float strength)
        {
            foreach (var r in targetRenderers)
                if (r) r.enabled = on;
            if (glow)
            {
                glow.enabled = on;
                glow.intensity = glowIntensity * strength;
                if (target) glow.transform.position = target.position + Vector3.up * 2f;
            }
        }

        static double Now()
        {
            var network = NetworkManager.Singleton;
            return network && network.IsListening ? network.ServerTime.FixedTime : Time.fixedTimeAsDouble;
        }

        // How many moves piece i has made up to and including step k (piece i moves on the steps i, i + 6, ...).
        static long Moves(int i, long step)
        {
            long since = step - i;
            if (since < 0) return 0;
            return since / Walks.Length + 1;
        }

        // The square after a number of moves: there and back along the walk.
        static Vector2Int At(int i, long moves)
        {
            var walk = Walks[i];
            int n = walk.Length;
            if (n <= 1 || moves <= 0) return walk[0];
            long cycle = 2L * (n - 1);
            int p = (int)(moves % cycle);
            return walk[p < n ? p : (int)(cycle - p)];
        }

        void Place(double now, bool teleport)
        {
            long step = (long)Math.Floor(now / Period);
            float phase = (float)(now - step * (double)Period);
            int mover = (int)(((step % Walks.Length) + Walks.Length) % Walks.Length);
            for (int i = 0; i < pieces.Length && i < Walks.Length; i++)
            {
                var piece = pieces[i];
                if (piece == null || !piece.body) continue;
                long moves = Moves(i, step);
                var to = At(i, moves);
                Vector3 position = Square(to);
                Vector3 heading = Vector3.zero, before = Vector3.zero;
                if (moves > 1) before = Square(At(i, moves - 1)) - Square(At(i, moves - 2));
                if (moves > 0)
                {
                    var from = At(i, moves - 1);
                    heading = Square(to) - Square(from);
                    // Turning to the new way while the warning shows (from the last move's way).
                    if (i == mover && phase < Warn && before.sqrMagnitude > 1e-4f)
                    {
                        float yaw = Mathf.LerpAngle(Mathf.Atan2(before.x, before.z) * Mathf.Rad2Deg,
                            Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg, Mathf.Clamp01(phase / 0.8f));
                        heading = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    }
                    if (i == mover && from != to)
                    {
                        // This step's move: waiting on the old square (a nervous wobble), then sliding / hopping over.
                        float travel = i == Knight ? HopTime : SlideTime;
                        float u = Mathf.Clamp01((phase - Warn) / travel);
                        float eased = u * u * (3f - 2f * u);
                        position = Vector3.Lerp(Square(from), Square(to), eased);
                        if (i == Knight) position += Vector3.up * (Mathf.Sin(u * Mathf.PI) * HopHeight);
                    }
                }
                Quaternion rotation = Facing(piece, heading, i, mover, phase);
                if (teleport)
                {
                    piece.body.position = position;
                    piece.body.rotation = rotation;
                    piece.body.transform.SetPositionAndRotation(position, rotation);
                }
                else
                {
                    piece.body.MovePosition(position);
                    piece.body.MoveRotation(rotation);
                }
            }
        }

        // The knight looks along its last hop (toward the board's middle before its first); the round pieces keep
        // still but for a little rock while the warning shows.
        Quaternion Facing(Piece piece, Vector3 heading, int i, int mover, float phase)
        {
            Quaternion yaw = Quaternion.identity;
            Vector3 f = piece.localForward;
            f.y = 0f;
            if (f.sqrMagnitude > 1e-4f)
            {
                Vector3 look = heading;
                look.y = 0f;
                if (look.sqrMagnitude < 1e-4f)
                {
                    Vector3 middle = a1 + (fileStep + rankStep) * 3.5f;
                    look = middle - piece.body.position;
                    look.y = 0f;
                }
                if (look.sqrMagnitude > 1e-4f)
                {
                    float angle = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg - Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                    yaw = Quaternion.Euler(0f, angle, 0f);
                }
            }
            if (i == mover && phase < Warn)
            {
                float wobble = Mathf.Sin(phase * 25f) * Mathf.Lerp(0.5f, 2.5f, phase / Warn);
                yaw = Quaternion.AngleAxis(wobble, fileStep.normalized) * yaw;
            }
            return yaw;
        }
    }
}
