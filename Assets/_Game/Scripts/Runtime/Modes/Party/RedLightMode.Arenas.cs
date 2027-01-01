using System.Linq;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The gorgon's four maps, same rules on each (ArtSource/Maps/_build/PartyRedLight.py): temple avenue, drowned sanctuary, overgrown garden,
    /// moonlit canyon. How far a car has come is measured along the recipe's route, from the start line to the goal.</summary>
    public partial class RedLightMode
    {
        static readonly string[] Recipes = { "medusa_temple", "medusa_grotto", "medusa_garden", "medusa_canyon" };
        protected override int CodeMapCount => Recipes.Length;
        public override string MapOptionKey(int option) => "map.redlight." + option;
        int Arena => Mathf.Abs(MapChoice) % Recipes.Length;
        int lastArena = -1;
        [Tooltip("Always this arena (0 temple, 1 drowned sanctuary, 2 garden, 3 canyon), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        Transform root;
        PartyMap map;
        MedusaRig medusa;
        Pose[] starts = System.Array.Empty<Pose>();
        Vector3[] way = System.Array.Empty<Vector3>();
        float[] wayAt = System.Array.Empty<float>();
        BotNavGraph navigation;

        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Recipes.Length;
            int pick = Random.Range(0, lastArena >= 0 ? Recipes.Length - 1 : Recipes.Length);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        protected override bool BuildsMap => true;

        protected override void BuildMap()
        {
            root = ArenaKit.Root("MedusaArena");
            map = PartyMap.Load(Recipes[Arena], root, center);
            if (!map) return;
            starts = map.Points("start").ToArray();
            way = map.Points("route").Select(p => p.position).ToArray();
            wayAt = new float[way.Length];
            for (int i = 1; i < way.Length; i++) wayAt[i] = wayAt[i - 1] + Flat(way[i] - way[i - 1]).magnitude;
            medusa = MedusaRig.On(map);
            shownPhase = -1;
        }

        protected override void ClearMap()
        {
            if (root) Destroy(root.gameObject);
            root = null;
            map = null;
            medusa = null;
            navigation = null;
            starts = System.Array.Empty<Pose>();
            way = System.Array.Empty<Vector3>();
            wayAt = System.Array.Empty<float>();
        }

        public override Pose GetSpawnPose(int slot)
        {
            int i = Mathf.Abs(slot);
            return starts.Length > 0 ? starts[i % starts.Length] : new Pose(center + new Vector3((i % 6 - 2.5f) * 5f, 0.6f, i / 6 * -7f), Quaternion.identity);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        /// <summary>Metres from the start line to the goal along the way.</summary>
        float RouteLength => wayAt.Length > 1 ? wayAt[^1] : 1f;

        /// <summary>Just past the goal, in the middle of it.</summary>
        public Vector3 FinishPoint => way.Length > 1 ? way[^1] + Flat(way[^1] - way[^2]).normalized * 8f : center;

        // metres from the start line, and the road's height there; below 0 at the starts
        (float along, float height) OnRoute(Vector3 position)
        {
            float best = float.MaxValue;
            (float, float) found = (0f, center.y);
            for (int i = 1; i < way.Length; i++)
            {
                Vector3 leg = Flat(way[i] - way[i - 1]), off = Flat(position - way[i - 1]);
                float t = Vector3.Dot(off, leg) / Mathf.Max(0.01f, leg.sqrMagnitude);
                float on = Mathf.Clamp01(t), far = (off - leg * on).sqrMagnitude;
                if (far >= best) continue;
                best = far;
                found = (wayAt[i - 1] + (i == 1 ? Mathf.Min(t, 1f) : on) * leg.magnitude, Mathf.Lerp(way[i - 1].y, way[i].y, on));
            }
            return found;
        }

        // down a cliff or in the water
        bool OffRoute(Vector3 position) => way.Length > 1 && position.y < OnRoute(position).height - 3f;

        bool PastFinish(Vector3 position)
        {
            if (way.Length < 2) return false;
            Vector3 off = Flat(position - way[^1]);
            return Vector3.Dot(off, Flat(way[^1] - way[^2]).normalized) > 0f && off.sqrMagnitude < 60f * 60f;
        }

        int RoutePercent(Vector3 position) => Mathf.Clamp(Mathf.FloorToInt(OnRoute(position).along * 100f / RouteLength), 0, 99);

        public override BotNavGraph Navigation
        {
            get
            {
                if (navigation != null || !map) return navigation;
                Physics.SyncTransforms();
                return navigation = new BotNavGraph(map.Points("nav").Select(p => p.position), 15f);
            }
        }
    }
}
