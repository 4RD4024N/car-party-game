using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The bomb's modelled arenas: each of mapScenes is one more arena after the four built in code. The first is Fişekhane
    /// (Map_Bomb_Fisekhane, put together in the editor from the project's prefabs and models, its land a generated terrain): a fireworks
    /// works on a hilltop at golden hour, 144 m across, its middle at <see cref="FisekhaneCenter"/>. The scene holds everything that stands or
    /// is seen; the mode only gets the bots' road points from it (MapLinks, <see cref="modelledNav"/>). The cars start on the
    /// ring road (<see cref="GetSpawnPose"/>'s first ring is clear there), and there is no arena hazard: the map's ramps, the
    /// overpass, the shed and the berms are the play.
    /// </summary>
    public partial class BombMode
    {
        /// <summary>Where the modelled arenas' scenes are built (the yard's floor centre, floor top at its height).</summary>
        public static readonly Vector3 FisekhaneCenter = new(4200f, 300f, 2400f);

        [Tooltip("A modelled arena's road points for the bots (its MK_NAV_ markers), set by the loaded scene's map links.")]
        [SerializeField] Transform[] modelledNav = System.Array.Empty<Transform>();

        static ScreenGrade FisekhaneGrade => new()
        {
            Temperature = 18f, Tint = 2f, Saturation = 10f, Contrast = 10f, Exposure = 0.05f, Vignette = 0.08f,
            Filter = new Color(1.06f, 0.97f, 0.9f),
        };

        // every 7-12 s a stray firework shell dives in (3 s warning ring) and bursts: on a car more often than not, never under a roof;
        // whoever is in the ring when it lands is thrown, nothing stays
        const float ShellWarn = 3f, ShellFall = 0.5f, ShellRadius = 6f;
        readonly HazardClock shells = new(new Vector2(7f, 12f));
        static readonly RaycastHit[] ShellHits = new RaycastHit[16];

        void TickModelledHazards(PartyModeNet net)
        {
            if (net.ServerNow >= landsAt)
            {
                landsAt = double.MaxValue;
                foreach (var p in alive)
                {
                    if (!p || !p.IsInWorld) continue;
                    Vector3 off = Blasts.HullPoint(p, landsOn) - landsOn;
                    if (Mathf.Abs(off.y) > 4f) continue;
                    off.y = 0f;
                    if (off.magnitude < ShellRadius - 1f) Blasts.Strike(p, landsOn, 10f, 7f, 0.4f);
                }
            }
            if (!shells.Due) return;
            if (!ShellSpot(out Vector3 at)) return;
            var hazard = shells.Start(new ArenaHazard
            {
                Kind = ArenaHazard.Shell, Warn = ShellWarn, Duration = ShellFall, B = at, Size = ShellRadius, Yaw = Random.Range(0f, 360f),
            });
            landsAt = hazard.StartsAt + hazard.Duration;
            landsOn = at;
        }

        // near a car still in (six times in ten), else anywhere in the yard; on open ground or a deck, not under the shed's roof
        bool ShellSpot(out Vector3 at)
        {
            for (int tries = 0; tries < 8; tries++)
            {
                Vector3 local;
                var target = alive.Count > 0 && Random.value < 0.6f ? alive[Random.Range(0, alive.Count)] : null;
                if (target && target.IsInWorld)
                {
                    Vector2 jitter = Random.insideUnitCircle * 7f;
                    local = target.transform.position - center + new Vector3(jitter.x, 0f, jitter.y);
                }
                else
                {
                    Vector2 spot = Random.insideUnitCircle * 62f;
                    local = new Vector3(spot.x, 0f, spot.y);
                }
                // inside the octagon, short of its walls
                local.x = Mathf.Clamp(local.x, -64f, 64f);
                local.z = Mathf.Clamp(local.z, -64f, 64f);
                float over = Mathf.Abs(local.x) + Mathf.Abs(local.z) - 118f;
                if (over > 0f) local -= new Vector3(Mathf.Sign(local.x), 0f, Mathf.Sign(local.z)) * (over * 0.5f);
                // the top of what is there: the shed's roof or the rocket mean try again
                Vector3 from = center + new Vector3(local.x, 20f, local.z);
                int count = Physics.RaycastNonAlloc(from, Vector3.down, ShellHits, 30f, ~0, QueryTriggerInteraction.Ignore);
                float top = float.NegativeInfinity;
                for (int i = 0; i < count; i++)
                    if (!ShellHits[i].collider.attachedRigidbody) top = Mathf.Max(top, ShellHits[i].point.y);
                if (float.IsNegativeInfinity(top) || top - center.y > 6f) continue;
                at = new Vector3(from.x, top, from.z);
                return true;
            }
            at = default;
            return false;
        }

        // the scene is the arena: only a root to hang the round's own things on (and to say the map is up)
        void BuildModelled() => arenaRoot = ArenaKit.Root("BombModelled");

        BotNavGraph ModelledNavigation()
        {
            var points = new List<Vector3>();
            if (modelledNav != null)
                foreach (var t in modelledNav)
                    if (t) points.Add(t.position);
            if (points.Count > 0) return new BotNavGraph(points);
            // no links (an older scene): a ring round the middle
            for (int k = 0; k < 8; k++)
            {
                Vector3 p = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 27f;
                points.Add(At(p.x, p.z, 0.5f));
            }
            return new BotNavGraph(points);
        }
    }
}
