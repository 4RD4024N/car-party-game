using System.Linq;
using CarParty.Players;
using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The king's four places, out of recipes (PartyMap, ArtSource/Maps/_build/PartyKing.py): red's half to the south, blue's the same turned round</summary>
    public partial class KingCarMode
    {
        static readonly string[] Recipes = { "king_castle", "king_desert", "king_monastery", "king_harbour" };
        protected override int CodeMapCount => Recipes.Length;
        public override string MapOptionKey(int option) => "map.king." + option;
        int Arena => Mathf.Abs(MapChoice) % Recipes.Length;
        int lastArena = -1;
        [Tooltip("Always this place (0 castle, 1 caravan town, 2 monastery, 3 harbour), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        PartyMap map;
        // red's, then blue's
        Pose[] thrones = System.Array.Empty<Pose>();
        readonly Pose[][] guards = { System.Array.Empty<Pose>(), System.Array.Empty<Pose>() };

        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Recipes.Length;
            int pick = Random.Range(0, lastArena >= 0 ? Recipes.Length - 1 : Recipes.Length);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        protected override void BuildMap()
        {
            root = ArenaKit.Root("KingArena");
            map = PartyMap.Load(Recipes[Arena], root, center);
            if (!map) return;
            thrones = map.Points("king").ToArray();
            guards[0] = map.Points("red").ToArray();
            guards[1] = map.Points("blue").ToArray();
        }

        /// <summary>Where a side's king starts.</summary>
        Pose Throne(bool isRed)
        {
            int side = isRed ? 0 : 1;
            float s = isRed ? -1f : 1f;
            return side < thrones.Length ? thrones[side] : new Pose(At(0f, s * 73f, 0.6f), Quaternion.LookRotation(new Vector3(0f, 0f, -s)));
        }

        Pose GuardPost(bool isRed, int index)
        {
            var posts = guards[isRed ? 0 : 1];
            if (posts.Length > 0) return posts[index % posts.Length];
            var throne = Throne(isRed);
            return new Pose(throne.position + throne.rotation * new Vector3((index % 6 - 2.5f) * 6f, 0f, 16f + index / 6 * 7f), throne.rotation);
        }

        static readonly RaycastHit[] Ground = new RaycastHit[12];

        // put back on its wheels where it is, on whichever level it was on; off the floor altogether it starts again
        void SetUpright(NetworkPlayer player)
        {
            Vector3 position = player.transform.position;
            int count = Physics.RaycastNonAlloc(position + Vector3.up * 2f, Vector3.down, Ground, 9f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            for (int i = 0; i < count; i++)
                if (Ground[i].point.y > best && Ground[i].collider.transform.IsChildOf(root) && Ground[i].collider.TryGetComponent<DriveSurfaceTag>(out _))
                    best = Ground[i].point.y;
            if (best > float.MinValue) player.Teleport(new Vector3(position.x, best + 0.8f, position.z), ArenaKit.Flat(player.transform.forward));
            else PlaceAtSpawn(player);
        }
    }
}
