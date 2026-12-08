using System.Collections.Generic;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// Big things seen from the road, never on it: the skin's landmarks (a hangar, a statue, a tower) set out on open
    /// ground well past the corridor, facing the road, spread round the lap. No colliders: no car reaches them.
    /// </summary>
    public static class Landmarks
    {
        const float NearRoad = 60f, FarRoad = 200f, Apart = 140f;

        public static int Place(CombatBuild build, int count, System.Func<Vector2, bool> blocked = null)
        {
            var plan = build.plan;
            var skin = plan.definition.skin;
            var choices = skin ? skin.For(CombatRoles.Landmark) : null;
            if (choices == null || choices.Count == 0 || build.land == null || count <= 0) return 0;
            var random = CombatSeed.Random(plan.seed, "landmarks");
            var placed = new List<Vector2>();
            int made = 0;
            // one slot per landmark round the lap, a few tries in each; a slot with no room is left empty
            for (int slot = 0; slot < count; slot++)
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float along = plan.length * (slot + random.Range(0f, 0.9f)) / count;
                var s = plan.samples[plan.SampleAt(along)];
                float side = random.NextDouble() < 0.5 ? -1f : 1f;
                var p = s.PointAt(side * random.Range(NearRoad, FarRoad));
                var flat = new Vector2(p.x, p.z);
                if (TooNear(plan, flat) || (blocked != null && blocked(flat))) continue;
                bool crowded = false;
                foreach (var q in placed)
                    if ((q - flat).sqrMagnitude < Apart * Apart) crowded = true;
                if (crowded || !build.occupancy.Free(flat, 8f) || build.land.SlopeAt(p.x, p.z) > 18f) continue;
                p.y = build.land.GroundAt(p.x, p.z);
                var prefab = choices[made % choices.Count];
                var go = CombatProps.PlaceAsIs(build, prefab, p, random, "Landmark", s.position);
                if (!go) continue;
                placed.Add(flat);
                build.occupancy.Add(flat, Mathf.Clamp(Footprint(go), 12f, 45f));
                made++;
                break;
            }
            return made;
        }

        // half the widest side of what was placed: the trees keep out of it
        static float Footprint(GameObject go)
        {
            var r = go.GetComponentInChildren<Renderer>();
            return r ? 0.5f * Mathf.Max(r.bounds.size.x, r.bounds.size.z) + 2f : 0f;
        }

        // too near any stretch of the road (the corridor and a margin)
        static bool TooNear(CombatPlan plan, Vector2 p)
        {
            for (int i = 0; i < plan.samples.Length; i += 4)
            {
                var d = new Vector2(plan.samples[i].position.x - p.x, plan.samples[i].position.z - p.y);
                if (d.sqrMagnitude < NearRoad * NearRoad * 0.8f) return true;
            }
            return false;
        }
    }
}
