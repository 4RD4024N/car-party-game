using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Gladyatör Kolezyumu: sand ellipse, spina down the long axis, four ramp lifts (<see cref="DerbyColosseumRig"/>); the place itself is PartyDerby.py's.</summary>
    public partial class DerbyMode
    {
        const int ColosseumArena = 2;
        const string ColosseumArenaName = "Gladyatör Kolezyumu";

        // spina runs (x of middles, 10 m long, on z = 0) and the ways through (gap middles, passes past the ends)
        static readonly float[] ColosseumRuns = { -34f, -15f, 15f, 34f };
        static readonly float[] ColosseumWays = { -44.5f, -24.5f, 0f, 24.5f, 44.5f };
        const float ColosseumRunHalf = 5f;

        // lift position and lip direction; 0 and 2 throw over the spina, 1 and 3 along the lanes
        // clear of every spawn (GetSpawnPose's oval at 0.78) and kit spot
        static readonly (Vector2 at, Vector2 lip)[] ColosseumLifts =
        {
            (new Vector2(15f, 14f), new Vector2(0f, -1f)),
            (new Vector2(-20f, 14f), new Vector2(1f, 0f)),
            (new Vector2(-15f, -14f), new Vector2(0f, 1f)),
            (new Vector2(20f, -14f), new Vector2(-1f, 0f)),
        };

        void BuildColosseum()
        {
            LoadMap("derby_colosseum", "DerbyColosseum");
            if (!map) return;
            var rig = root.gameObject.AddComponent<DerbyColosseumRig>();
            rig.Begin(this, ArenaKit.Glow(new Color(1f, 0.42f, 0.1f, 0.9f), 3.5f));
            ColosseumLiftsBuild(rig);
        }

        // the deck box reaches well below the sand so nothing gets under it
        void ColosseumLiftsBuild(DerbyColosseumRig rig)
        {
            const float deck = 5.85f;    // short of 6 m: the end leans out as it tilts and lands on the lip
            const float depth = 2.5f;
            const float hatchTop = 0.05f;
            for (int i = 0; i < ColosseumLifts.Length; i++)
            {
                var (at, lip) = ColosseumLifts[i];
                Vector3 mid = center + new Vector3(at.x, 0f, at.y);
                Vector3 forward = new(lip.x, 0f, lip.y);
                var flat = Quaternion.LookRotation(forward);
                float half = DerbyColosseumRig.Run * 0.5f;

                var lamps = new List<Renderer>();
                foreach (var (x, z) in new[] { (0f, 3.185f), (0f, -3.185f), (3.185f, 0f), (-3.185f, 0f) })
                {
                    bool across = z != 0f;
                    var lamp = ArenaKit.Box(root, "ColosseumLiftLamp", mid + new Vector3(x, hatchTop + 0.015f, z),
                        new Vector3(across ? 5.4f : 0.18f, 0.02f, across ? 0.18f : 5.4f), Color.white, collider: false);
                    var look = lamp.GetComponent<Renderer>();
                    look.sharedMaterial = rig.LampMaterial;
                    look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lamps.Add(look);
                }

                var hinge = new GameObject("ColosseumLiftBody");
                hinge.transform.SetParent(root, false);
                // deck top sits 1 cm under the sand when flat
                hinge.transform.SetPositionAndRotation(mid - forward * half + Vector3.down * 0.01f, flat);
                var box = hinge.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, -depth * 0.5f, deck * 0.5f);
                box.size = new Vector3(DerbyColosseumRig.Run, depth, deck);
                hinge.AddComponent<CameraPassThrough>();
                var body = hinge.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                rig.AddLift(i, body, flat, map.Moving("lift" + i), new Vector3(mid.x, center.y, mid.z), lamps.ToArray());
            }
        }

        // reroutes a straight line through a spina run via the nearest gap or end pass
        BotGoal ColosseumBotGoal(NetworkPlayer bot, BotGoal goal)
        {
            if (!goal.Active || !bot) return goal;
            Vector3 from = bot.transform.position - center, to = goal.Target - center;
            if (from.z * to.z >= 0f) return goal;
            float across = from.x + (to.x - from.x) * from.z / (from.z - to.z);
            if (!ColosseumOnRun(across, 1.5f)) return goal;
            float best = float.MaxValue, way = 0f;
            foreach (float x in ColosseumWays)
            {
                var point = new Vector3(x, 0f, 0f);
                float length = Vector3.Distance(new Vector3(from.x, 0f, from.z), point) + Vector3.Distance(point, new Vector3(to.x, 0f, to.z));
                if (length < best)
                {
                    best = length;
                    way = x;
                }
            }
            goal.Target = center + new Vector3(way, 0f, 0f);
            return goal;
        }

        static bool ColosseumOnRun(float x, float margin)
        {
            foreach (float run in ColosseumRuns)
                if (Mathf.Abs(x - run) < ColosseumRunHalf + margin) return true;
            return false;
        }

        Vector3 ColosseumClearSpot(Vector3 world)
        {
            Vector3 local = world - center;
            const float liftReach = 5.5f;
            foreach (var (at, _) in ColosseumLifts)
            {
                float dx = local.x - at.x, dz = local.z - at.y;
                if (Mathf.Abs(dx) >= liftReach || Mathf.Abs(dz) >= liftReach) continue;
                if (Mathf.Abs(dx) > Mathf.Abs(dz)) local.x = at.x + Mathf.Sign(dx) * liftReach;
                else local.z = at.y + Mathf.Sign(dz) * liftReach;
            }
            const float spinaReach = 3.6f;
            if (Mathf.Abs(local.z) < spinaReach && ColosseumOnRun(local.x, 2.5f))
                local.z = (local.z >= 0f ? 1f : -1f) * spinaReach;
            return center + new Vector3(local.x, world.y - center.y, local.z);
        }

        // language table key, null for nothing to say
        string ColosseumLiftKey() => DerbyColosseumRig.Notice(this) switch
        {
            0 => "hud.derby.lift.rising",
            1 => "hud.derby.lift.ramp",
            _ => null,
        };
    }
}
