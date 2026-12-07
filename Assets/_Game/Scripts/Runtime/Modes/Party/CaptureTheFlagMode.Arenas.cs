using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The flag's fields: each of mapScenes is one, a whole scene modelled in Blender (golf club, forest camp, Mars base, pirate cove).
    /// The scene's MapLinks hand the mode its two base markers (flag home, capture spot) and each team's starts; ground is read off the scene's colliders.
    /// </summary>
    public partial class CaptureTheFlagMode
    {
        static readonly Dictionary<string, string> SceneArenaNames = new()
        {
            ["Map_Ctf_Golf"] = "Golf Kulübü",
            ["Map_Ctf_Forest"] = "Orman Kampı",
            ["Map_Ctf_Mars"] = "Mars Üssü",
            ["Map_Ctf_Pirate"] = "Korsan Koyu",
        };

        [Header("Field (set by the scene's map links)")]
        [Tooltip("Red's flag home and capture spot: the marker sits on the ground where the flag stands.")]
        [SerializeField] Transform redBase;
        [SerializeField] Transform blueBase;
        [Tooltip("Red's starts, facing the way to drive off; used in order, wrapping when there are more cars.")]
        [SerializeField] Transform[] redSpawns = System.Array.Empty<Transform>();
        [SerializeField] Transform[] blueSpawns = System.Array.Empty<Transform>();

        [Tooltip("Always this field (its index in mapScenes: 0 golf club, 1 forest camp, 2 Mars base, 3 pirate cove), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        // how far under its base a field lets a dropped flag fall before it goes home
        const float FlagLostBelow = 8f;
        // a carrier this far above or below its base marker isn't on the capture spot (raised decks, mesas)
        const float CaptureHeight = 3f;

        int Arenas => Mathf.Max(1, MapSceneCount);
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.ctf." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaScene => MapSceneAt(Arena);
        string ArenaName => SceneArenaNames.TryGetValue(ArenaScene, out var name) ? name : ArenaScene;
        int lastArena = -1;

        protected override bool BuildsOverSceneFor(int choice) => true;
        protected override int SceneIndexFor(int choice) => Mathf.Abs(choice) % Arenas;

        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            if (Arenas <= 1) return 0;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        // the scene brings the field; the mode adds only the two flags
        protected override void BuildMap()
        {
            root = ArenaKit.Root("FlagArena");
            // the golf club keeps its pin flags; the other fields fly the plain ones
            string art = ArenaScene == "Map_Ctf_Golf" ? "CtfGolfFlag_" : "Flag_";
            redVisual = FlagVisual(Red, art + "Red");
            blueVisual = FlagVisual(Blue, art + "Blue");
        }

        public override BotNavGraph Navigation => null;
        public override Bounds BotArea => new(center, new Vector3(size.x + 30f, 40f, size.y + 30f));

        public Vector3 BaseOf(string team)
        {
            var marker = team == RedTeam ? redBase : blueBase;
            if (marker) return marker.position;
            return center + Vector3.right * (team == RedTeam ? -baseDistance : baseDistance);
        }

        // where a flag stands at home: just over its base marker
        Vector3 FlagHomeOf(string team) => BaseOf(team) + Vector3.up * 0.1f;

        bool OnCaptureSpot(NetworkPlayer carrier, string team) =>
            Mathf.Abs(carrier.transform.position.y - BaseOf(team).y) < CaptureHeight;

        Pose SpawnOf(string team, int index)
        {
            var starts = team == RedTeam ? redSpawns : blueSpawns;
            if (starts != null && starts.Length > 0)
            {
                var start = starts[index % starts.Length];
                if (start)
                {
                    // a second lap of starts goes a little behind the first
                    Vector3 back = index >= starts.Length ? -start.forward * 7f : Vector3.zero;
                    return new Pose(start.position + back + Vector3.up * 0.6f, ArenaKit.Flat(start.forward));
                }
            }
            Vector3 home = BaseOf(team);
            Vector3 toCenter = Flat(center - home).normalized;
            float lane = (index % 4 - 1.5f) * 9f;
            return new Pose(home + toCenter * 12f + Vector3.forward * lane + Vector3.up * 0.6f, ArenaKit.Flat(toCenter));
        }

        static readonly RaycastHit[] GroundHits = new RaycastHit[16];

        // the first static collider under a point a little above this one (cars and loose props skipped), so under a bridge is under it; the base's height when there is none
        float GroundY(Vector3 at)
        {
            float top = at.y + 4f;
            int n = Physics.RaycastNonAlloc(new Vector3(at.x, top, at.z), Vector3.down, GroundHits, 120f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                var body = GroundHits[i].collider.attachedRigidbody;
                if (body && !body.isKinematic) continue;
                if (GroundHits[i].point.y > best) best = GroundHits[i].point.y;
            }
            return float.IsNegativeInfinity(best) ? BaseOf(RedTeam).y : best;
        }

        float FlagDropY(Vector3 at) => GroundY(at) + 0.1f;

        // reset puts a car over the ground it is on, not lifted to or sunk through the floor
        Vector3 ResetSpotAt(Vector3 at) => new(at.x, GroundY(at) + 0.8f, at.z);
    }
}
