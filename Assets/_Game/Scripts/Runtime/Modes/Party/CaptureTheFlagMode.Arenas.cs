using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The flag's four fields, each built by its own file: the golf club (the reference layout: greens for bases, sunk
    /// bunkers, carts, a clubhouse), the forest camp (a river gully across the middle, three bridges, ramps down), the base
    /// on the red planet (bases on mesas, a crater bowl, habitat tubes) and the pirate cove (bases on the decks of two
    /// beached ships, a skull rock island, a shallow lagoon, rope bridges). All 140 x 76 and fair to both teams.
    /// What differs in the mode's own rules (how high a flag lies, where a reset puts a car, how bots find their way)
    /// is asked of the field here.
    /// </summary>
    public partial class CaptureTheFlagMode
    {
        const int Arenas = 4;
        const int GolfArena = 0, ForestArena = 1, MarsArena = 2, PirateArena = 3;
        static readonly string[] ArenaNames = { "Golf Kulübü", "Orman Kampı", "Mars Üssü", PirateArenaName };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this field (0 golf club, 1 forest camp, 2 Mars base, 3 pirate cove), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        /// <summary>Host, before a round: another field than last time.</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        protected override void BuildMap()
        {
            switch (Arena)
            {
                case GolfArena: BuildCtfGolf(); break;
                case ForestArena: BuildForestRiver(); break;
                case MarsArena: BuildCtfMarsMesa(); break;
                case PirateArena: BuildPirate(); break;
            }
        }

        // Bots: the Mars base has levels a one-floor grid cannot read, so it has its road graph; every mesa edge is railed
        // and its ramp tops and crater rim would only make them brake. The others use the grid; the forest's cell lines
        // are placed so two lanes fit each narrow bridge.
        public override BotNavGraph Navigation => Arena == MarsArena ? CtfMarsMesaNav : null;
        public override bool BotsMindTheEdge => Arena != MarsArena;
        public override Bounds BotArea => Arena == ForestArena ? ForestRiverBotArea : base.BotArea;

        // How far under the field's floor a dropped flag counts as off the arena: the gully and the crater are in play.
        float FlagLostBelow => Arena == ForestArena ? 6f : Arena == MarsArena ? 5f : 2f;

        // The height a flag dropped at this point lies at.
        float FlagDropY(Vector3 at)
        {
            if (OnPirate) return PirateDropY(at);
            if (Arena == ForestArena) return ForestRiverFlagY(at);
            return (Arena == MarsArena ? CtfMarsMesaGroundY(at) : center.y) + 0.1f;
        }

        // Where the reset key puts a car that is here: over the ground it is on, not lifted to or sunk through the field's floor.
        Vector3 ResetSpotAt(Vector3 at)
        {
            if (Arena == ForestArena) return ForestRiverResetSpot(at);
            return new Vector3(at.x, (Arena == MarsArena ? CtfMarsMesaGroundY(at) : ResetFloorY(at)) + 0.8f, at.z);
        }

        // A prop for looks, outside the field or out of the way: no collider.
        GameObject Prop(string name, Vector3 at, Vector3 boxSize, Color colour, float yaw, string art)
        {
            var go = ArenaKit.Box(root, name, at + Vector3.up * boxSize.y * 0.5f, boxSize, colour, Quaternion.Euler(0f, yaw, 0f), collider: false, art: art);
            if (!ArenaKit.HasModel(art)) go.SetActive(false);
            return go;
        }

        void Air(Vector3 sunAngles, Color sun, float strength, Color fog, float density, Color sky, Color ambientSky, Color ambientEquator,
            Color ambientGround, float ambient)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky()
                .Configure(sunAngles, sun, strength, fog, density, sky, ambientSky, ambientEquator, ambientGround, ambient);
        }
    }
}
