using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>TRON's arenas: each is a <see cref="Map"/> in its own TronMode.Map.*.cs, built in code on every machine. Positions are (x, z) from the middle.</summary>
    public partial class TronMode
    {
        static readonly System.Func<Map>[] Maps =
        {
            () => new CircuitMap(),
            () => new NeonCityMap(),
            () => new CalderaMap(),
            () => new OrbitMap(),
        };

        static int Arenas => Maps.Length;
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.tron." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        int lastArena = -1;
        [Tooltip("Always this arena (0 Devre Kartı, 1 Neon Şehir, 2 Volkan Kalderası, 3 Yörünge), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        Map map;
        int mapFor = -1;

        /// <summary>The arena of the current map choice, made once per choice</summary>
        Map Current
        {
            get
            {
                if (map == null || mapFor != Arena)
                {
                    map?.Dispose();
                    map = Maps[Arena]();
                    map.Mode = this;
                    mapFor = Arena;
                }
                return map;
            }
        }

        /// <summary>Host, before a round: another arena than last time</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        /// <summary>
        /// One arena: its floor, scenery and light, the shape of its deadly edge and any obstacles on the floor.
        /// Hits are judged on the host from the cars' paths (no colliders), so an obstacle must exist twice: as a model
        /// and as the maths in <see cref="HitsObstacle"/> / <see cref="RayToObstacle"/> (bots look along rays with the latter).
        /// Everything runs on every machine; the edge closes from <see cref="half"/> to <see cref="minHalf"/> on the shared clock.
        /// </summary>
        abstract class Map
        {
            public TronMode Mode;

            /// <summary>Floor (with a collider: cars drive on it, top at center.y), scenery, light. Under <see cref="root"/>.</summary>
            public abstract void Build();
            /// <summary>Colour of the glowing deadly edge (it pulses to red while closing)</summary>
            public virtual Color EdgeColor => Edge;
            /// <summary>True when the map draws its own edge in <see cref="ShowEdge"/>; otherwise a square glowing edge and a solid stop wall are built for it</summary>
            public virtual bool OwnEdge => false;
            /// <summary>Every frame with the edge's half size now: only for maps with <see cref="OwnEdge"/></summary>
            public virtual void ShowEdge(float edge, bool closing) { }
            /// <summary>Past the deadly edge of half size <paramref name="edge"/> (default a square)</summary>
            public virtual bool PastEdge(Vector2 p, float edge) => Mathf.Abs(p.x) > edge || Mathf.Abs(p.y) > edge;
            /// <summary>Metres from p in to the edge (negative: past it)</summary>
            public virtual float RoomToEdge(Vector2 p, float edge) => edge - Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
            /// <summary>Free distance along a ray (d normalised) to the edge, up to best</summary>
            public virtual float RayToEdge(Vector2 p, Vector2 d, float edge, float best) => RayToSquare(p, d, edge, best);
            /// <summary>The car's nose (or middle) inside an obstacle</summary>
            public virtual bool HitsObstacle(Vector2 nose, Vector2 middle) => false;
            /// <summary>Free distance along a ray to the nearest obstacle, up to best</summary>
            public virtual float RayToObstacle(Vector2 p, Vector2 d, float best) => best;
            /// <summary>Start of the car ranked <paramref name="rank"/> of <paramref name="count"/>, clear of obstacles; null for the default ring</summary>
            public virtual Pose? SpawnPose(int rank, int count) => null;
            public virtual ScreenGrade? Grade => null;
            /// <summary>Loc key of a one-line hint added to the rules, or null</summary>
            public virtual string TipKey => null;
            /// <summary>Every frame while the map is shown: motion and effects</summary>
            public virtual void Frame() { }
            /// <summary>Frees what the map made outside <see cref="root"/></summary>
            public virtual void Dispose() { }
        }

        static float RayToSquare(Vector2 p, Vector2 d, float edge, float best)
        {
            if (d.x > 1e-4f) best = Mathf.Min(best, (edge - p.x) / d.x);
            if (d.x < -1e-4f) best = Mathf.Min(best, (-edge - p.x) / d.x);
            if (d.y > 1e-4f) best = Mathf.Min(best, (edge - p.y) / d.y);
            if (d.y < -1e-4f) best = Mathf.Min(best, (-edge - p.y) / d.y);
            return best;
        }

        bool PastEdge(Vector2 p, float edge) => Current.PastEdge(p, edge);
        bool HitsObstacle(Vector2 nose, Vector2 middle) => Current.HitsObstacle(nose, middle);
        float RoomToEdge(Vector2 p, float edge) => Current.RoomToEdge(p, edge);
        float RayFree(Vector2 p, Vector2 d, float edge, float best) => Current.RayToObstacle(p, d, Current.RayToEdge(p, d, edge, best));
    }
}
