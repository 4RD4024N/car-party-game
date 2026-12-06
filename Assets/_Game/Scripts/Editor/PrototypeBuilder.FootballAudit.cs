using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Numbers for every football pitch, no pictures: shell leaks, spawn fairness, where a ball ends up, draw cost. Lines start "[FootballAudit]".</summary>
    public static partial class PrototypeBuilder
    {
        const float AuditBallRadius = 1.5f;
        const float AuditStep = 0.02f;

        /// <summary>From the command line: <c>-executeMethod CarParty.EditorTools.PrototypeBuilder.AuditFootballMaps</c>.</summary>
        [MenuItem("Car Party/Maps/Football/Audit Pitches")]
        public static void AuditFootballMaps()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var mode = Physics.simulationMode;
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.simulationMode = SimulationMode.Script;
            Physics.queriesHitBackfaces = true;
            try
            {
                foreach (string scene in BuiltFootballScenes) AuditFootballMap(scene);
            }
            finally
            {
                Physics.simulationMode = mode;
                Physics.queriesHitBackfaces = backfaces;
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        /// <summary>From the command line: every pitch rebuilt from its model, then audited (<c>-executeMethod CarParty.EditorTools.PrototypeBuilder.RebuildAndAuditFootballMaps</c>).</summary>
        public static void RebuildAndAuditFootballMaps()
        {
            BuildFootballMaps();
            AuditFootballMaps();
        }

        static void AuditFootballMap(string sceneName)
        {
            var scene = EditorSceneManager.OpenScene($"{MapsFolder}/{sceneName}.unity", OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var field = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "FootballField");
            var ball = roots.SelectMany(r => r.GetComponentsInChildren<Rigidbody>(true)).FirstOrDefault(b => b.name == "Ball");
            var spawnRoot = roots.FirstOrDefault(r => r.name == "FootballSpawnPoints");
            if (!field || !ball)
            {
                Debug.LogError($"[FootballAudit] {sceneName}: no pitch frame or ball.");
                return;
            }
            Physics.SyncTransforms();
            var line = new StringBuilder($"[FootballAudit] {sceneName}: ");

            float stretch = field.lossyScale.x;
            Vector3 Local(Vector3 world) => Vector3.Scale(field.InverseTransformPoint(world), new Vector3(stretch, 1f, 1f));
            Vector3 World(Vector3 metres) => field.TransformPoint(new Vector3(metres.x / stretch, metres.y, metres.z));
            Vector3 Dir(Vector3 local) => field.TransformDirection(local).normalized;

            float Reach(Vector3 from, Vector3 dir) =>
                Physics.Raycast(World(from), Dir(dir), out var hit, 500f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : -1f;
            float ceiling = Reach(new Vector3(0f, 2f, 0f), Vector3.up) + 2f;
            float floor = 2f - Reach(new Vector3(8f, 2f, 8f), Vector3.down);
            line.Append($"goal line {FootballGoalLine * stretch:0.0} m, side wall at {Reach(new Vector3(0f, 1f, 0f), Vector3.forward):0.0}/{Reach(new Vector3(0f, 1f, 0f), Vector3.back):0.0} m, " +
                        $"end wall at {Reach(new Vector3(0f, 1f, 12f), Vector3.right):0.0}/{Reach(new Vector3(0f, 1f, 12f), Vector3.left):0.0} m, floor {floor:0.00}, ceiling {ceiling:0.0}");

            // leaks: rays from inside that meet no collider
            int leaks = 0, rays = 0;
            Vector3 firstLeak = Vector3.zero;
            float goalLine = FootballGoalLine * stretch;
            foreach (var origin in new[] { new Vector3(0f, 2.5f, 0f), new Vector3(0f, ceiling - 2f, 0f), new Vector3(goalLine - 6f, 2f, 0f), new Vector3(-goalLine + 6f, 2f, 0f),
                         new Vector3(10f, 2f, 15f), new Vector3(-10f, 2f, -15f) })
                for (int i = 0; i < 3000; i++)
                {
                    float y = 1f - 2f * (i + 0.5f) / 3000f, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996323f;
                    var dir = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    rays++;
                    if (Reach(origin, dir) >= 0f) continue;
                    if (leaks++ == 0) firstLeak = dir;
                }
            line.Append($"; leaks {leaks}/{rays}" + (leaks > 0 ? $" (first toward {firstLeak})" : ""));

            // spawns: on ground, and each side the other's mirror
            if (spawnRoot)
            {
                var spawns = spawnRoot.transform.Cast<Transform>().ToList();
                var red = spawns.Where(s => Local(s.position).x < 0f).ToList();
                var blue = spawns.Where(s => Local(s.position).x >= 0f).ToList();
                float worstGround = 0f, worstMirror = 0f, worstAim = 0f;
                foreach (var s in spawns)
                {
                    float ground = Physics.Raycast(s.position + Vector3.up, Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance - 1f : 99f;
                    worstGround = Mathf.Max(worstGround, ground);
                    Vector3 toCentre = Vector3.ProjectOnPlane(field.position - s.position, Vector3.up);
                    worstAim = Mathf.Max(worstAim, Vector3.Angle(Vector3.ProjectOnPlane(s.forward, Vector3.up), toCentre));
                }
                foreach (var s in red)
                {
                    var p = Local(s.position);
                    float best = blue.Count == 0 ? 99f : blue.Min(b =>
                    {
                        var q = Local(b.position);
                        return Mathf.Min(Vector3.Distance(q, new Vector3(-p.x, p.y, p.z)), Vector3.Distance(q, new Vector3(-p.x, p.y, -p.z)));
                    });
                    worstMirror = Mathf.Max(worstMirror, best);
                }
                line.Append($"; spawns {red.Count}v{blue.Count}, gap to ground {worstGround:0.00} m, mirror error {worstMirror:0.00} m, aim off centre {worstAim:0} deg");
            }

            // shots from the spot: where the ball goes and whether it comes back to the floor
            bool kinematic = ball.isKinematic;
            ball.isKinematic = false;
            ball.useGravity = true;
            float rest = floor + AuditBallRadius;
            int shots = 0, escaped = 0, perched = 0, inGoal = 0;
            float highest = 0f, hugTime = 0f;
            var notes = new List<string>();
            // settled: at rest for half a second (a bounce's top is slow for a frame or two only)
            Vector3 Fire(Vector3 from, Vector3 velocity, float seconds, bool scoring, out bool outside, out bool goal, out float hug, out bool settled)
            {
                ball.position = World(from);
                ball.transform.position = World(from);
                ball.linearVelocity = field.TransformDirection(velocity);
                ball.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();
                outside = goal = settled = false;
                hug = 0f;
                float still = 0f;
                Vector3 p = from;
                for (float t = 0f; t < seconds; t += AuditStep)
                {
                    Physics.Simulate(AuditStep);
                    p = Local(ball.position);
                    highest = Mathf.Max(highest, p.y);
                    if (p.y < floor - 3f || p.y > ceiling + 1f || Mathf.Abs(p.x) > 200f || Mathf.Abs(p.z) > 200f) { outside = true; break; }
                    if (scoring && Mathf.Abs(p.x) > goalLine + 0.8f && Mathf.Abs(p.z) < FootballGoalHalfWidth && p.y < 6f) { goal = true; break; }
                    // slow against a wall: the dead ball nobody can dig out
                    if (ball.linearVelocity.magnitude < 1.5f && Physics.CheckSphere(ball.position, AuditBallRadius + 0.35f, ~0, QueryTriggerInteraction.Ignore)
                        && WallNear(ball.position)) hug += AuditStep;
                    still = ball.linearVelocity.sqrMagnitude < 0.02f ? still + AuditStep : 0f;
                    if (still >= 0.5f) { settled = true; break; }
                }
                return p;
            }
            bool WallNear(Vector3 at)
            {
                for (int k = 0; k < 8; k++)
                {
                    var d = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
                    if (Physics.Raycast(at, d, out var hit, AuditBallRadius + 0.3f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.5f) return true;
                }
                return false;
            }
            foreach (float speed in new[] { 12f, 25f, 40f })
            foreach (float lift in new[] { 0f, 0.35f })
                for (int h = 0; h < 36; h++)
                {
                    float a = h * 10f * Mathf.Deg2Rad;
                    var v = new Vector3(Mathf.Cos(a), lift, Mathf.Sin(a)).normalized * speed;
                    var end = Fire(new Vector3(0f, rest + 0.1f, 0f), v, 12f, true, out bool outside, out bool goal, out float hug, out bool settled);
                    shots++;
                    hugTime += hug;
                    if (outside) { escaped++; if (notes.Count < 6) notes.Add($"out h{h * 10} v{speed:0} at {end}"); }
                    else if (goal) inGoal++;
                    else if (settled && end.y > rest + 0.8f) { perched++; if (notes.Count < 6) notes.Add($"perched h{h * 10} v{speed:0} at {end}"); }
                }
            line.Append($"; shots {shots}: out {escaped}, perched {perched}, goals {inGoal}, top {highest:0.0} m, slow by a wall {hugTime / shots:0.00} s a shot");

            // rain: a ball let go under the ceiling everywhere must end on the floor
            int drops = 0, stuck = 0;
            float top = ceiling - AuditBallRadius - 0.6f;
            for (float x = -goalLine - 12f; x <= goalLine + 12f; x += 3f)
                for (float z = -42f; z <= 42f; z += 3f)
                {
                    var from = new Vector3(x, top, z);
                    if (Physics.Linecast(World(new Vector3(0f, top, 0f)), World(from), ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.CheckSphere(World(from), AuditBallRadius, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var end = Fire(from, Vector3.zero, 16f, false, out bool outside, out _, out _, out bool settled);
                    drops++;
                    bool up = !outside && settled && end.y > rest + 0.8f;
                    if (!outside && !up) continue;
                    stuck++;
                    if (notes.Count < 10) notes.Add($"{(outside ? "fell out" : "stays up")} from ({x:0},{z:0}) at {end}");
                }
            line.Append($"; rain {drops}: not back on the floor {stuck}");
            ball.isKinematic = kinematic;

            // cost
            var renderers = roots.SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true)).Where(r => r.enabled).ToList();
            long tris = 0;
            foreach (var r in renderers)
                if (r.TryGetComponent(out MeshFilter f) && f.sharedMesh) tris += f.sharedMesh.triangles.Length / 3;
            long colliderTris = roots.SelectMany(r => r.GetComponentsInChildren<MeshCollider>(true)).Where(c => c.sharedMesh).Sum(c => (long)c.sharedMesh.triangles.Length / 3);
            int materials = renderers.SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().Count();
            int moving = renderers.Count(r => !r.gameObject.isStatic);
            int lights = roots.SelectMany(r => r.GetComponentsInChildren<Light>(true)).Count();
            line.Append($"; draws: {renderers.Count} renderers ({moving} not static), {materials} materials, {tris / 1000} k tris, {colliderTris} collider tris, {lights} lights");
            Debug.Log(line.ToString());
            foreach (string note in notes) Debug.Log($"[FootballAudit] {sceneName}:   {note}");
        }
    }
}
