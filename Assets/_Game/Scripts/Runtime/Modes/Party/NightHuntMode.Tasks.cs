using System.Collections.Generic;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The hiders' jobs: a few spots on the map (from the patrol points, the same on every machine) to sit in until
    /// the work is done, several hiders on one go faster. All done: the hiders who are still free win at once; time up
    /// with work left: the hunters win. A hider sitting still anywhere else is shown to the hunters after a while.
    /// Synced in PartyModeNet's cells: the first half the spots' patrol indices, the second half each one's progress (0..100)</summary>
    public partial class NightHuntMode
    {
        const float TaskRadius = 5f;          // m round a spot a car works it from
        const float TaskWorkSpeed = 4f;       // m/s: slower than this counts as working
        const float TaskShare = 0.45f;        // of the round one hider alone needs for all of them
        const float TaskHelp = 0.5f;          // each extra hider on the same spot adds this much speed
        const float TaskSpawnClear = 30f;     // m kept between a spot and the hunters' den
        const float StillSpeed = 1.2f;        // m/s: slower is sitting still
        const float StillSeconds = 10f;       // s sat still (not working) before the hunters see it
        const float StillRevealHold = 2.5f;   // s it shows each time
        const float StillRevealEvery = 4f;    // s between showings while it keeps still
        const float StillWarnAhead = 3f;      // s of warning on its own screen first

        static readonly Color TaskGreen = new(0.3f, 1f, 0.45f);
        static readonly Color TaskDoneColor = new(0.75f, 0.8f, 0.85f);

        float[] taskWork;
        int taskCount;
        float taskSeconds = 12f;
        readonly Dictionary<NetworkPlayer, float> stillFor = new();
        readonly Dictionary<NetworkPlayer, float> nextStillReveal = new();

        int TasksFor(int hiders) => Mathf.Clamp(hiders + 1, 2, 5);

        /// <summary>Host: the round's spots, spread over the map and away from the hunters' den.</summary>
        void PickTasks(int hiders)
        {
            taskWork = null;
            taskCount = 0;
            stillFor.Clear();
            nextStillReveal.Clear();
            var net = PartyModeNet.Instance;
            if (!net) return;
            var free = new List<int>();
            for (int i = 0; i < patrol.Count && i < 256; i++)
            {
                bool nearDen = false;
                foreach (var den in hunterSpots)
                    if (Flat(patrol[i] - den).magnitude < TaskSpawnClear) nearDen = true;
                if (!nearDen) free.Add(i);
            }
            int want = Mathf.Min(TasksFor(hiders), free.Count);
            var picked = new List<int>();
            if (want > 0) picked.Add(free[Random.Range(0, free.Count)]);
            // each next one the furthest from those already picked, a little shuffled so rounds differ
            while (picked.Count < want)
            {
                int best = -1;
                float bestScore = -1f;
                foreach (int i in free)
                {
                    if (picked.Contains(i)) continue;
                    float nearest = float.MaxValue;
                    foreach (int j in picked) nearest = Mathf.Min(nearest, Flat(patrol[i] - patrol[j]).magnitude);
                    float score = nearest * Random.Range(0.8f, 1f);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = i;
                    }
                }
                if (best < 0) break;
                picked.Add(best);
            }
            taskCount = picked.Count;
            taskWork = new float[taskCount];
            taskSeconds = Mathf.Clamp(roundTimeLimit * TaskShare / Mathf.Max(1, taskCount), 8f, 18f);
            net.ResetCells(taskCount * 2);
            for (int i = 0; i < taskCount; i++) net.SetCell(i, (byte)picked[i]);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        bool HasTasks => taskWork != null && taskCount > 0;
        bool TasksDone
        {
            get
            {
                if (!HasTasks) return false;
                foreach (float w in taskWork) if (w < 1f) return false;
                return true;
            }
        }

        /// <summary>Host, each tick while playing: work on the spots, and the still ones shown.</summary>
        void TickTasks(float deltaTime)
        {
            var net = PartyModeNet.Instance;
            if (HasTasks && net && net.CellCount == taskCount * 2)
            {
                for (int t = 0; t < taskCount; t++)
                {
                    if (taskWork[t] >= 1f) continue;
                    Vector3 spot = patrol[net.Cell(t)];
                    int workers = 0;
                    foreach (var p in hiding)
                        if (WorksOn(p, spot)) workers++;
                    if (workers == 0) continue;
                    taskWork[t] = Mathf.Min(1f, taskWork[t] + deltaTime / taskSeconds * (1f + TaskHelp * (workers - 1)));
                    net.SetCell(taskCount + t, (byte)Mathf.FloorToInt(taskWork[t] * 100f));
                }
            }

            // sitting still anywhere but on work: the hunters are shown where, now and then, until it moves
            if (!hadHunters || Time.time < releaseAt) return;
            float now = Time.time;
            foreach (var p in hiding)
            {
                if (!p || !p.IsInWorld || !p.Car) continue;
                bool still = Flat(p.Car.Velocity).magnitude < StillSpeed && !OnOpenTask(p.transform.position);
                float t = still ? stillFor.GetValueOrDefault(p) + deltaTime : 0f;
                stillFor[p] = t;
                if (!still)
                {
                    nextStillReveal.Remove(p);
                    continue;
                }
                if (t < StillSeconds || now < nextStillReveal.GetValueOrDefault(p)) continue;
                nextStillReveal[p] = now + StillRevealEvery;
                p.Reveal(StillRevealHold);
            }
        }

        static bool WorksOn(NetworkPlayer p, Vector3 spot)
        {
            if (!p || !p.IsInWorld || !p.Car) return false;
            Vector3 d = p.transform.position - spot;
            return Mathf.Abs(d.y) < 4f && Flat(d).magnitude < TaskRadius && Flat(p.Car.Velocity).magnitude < TaskWorkSpeed;
        }

        // any machine: inside an unfinished spot's circle (read from the synced cells)
        bool OnOpenTask(Vector3 position)
        {
            for (int t = 0; t < SyncedTaskCount; t++)
            {
                if (SyncedProgress(t) >= 1f) continue;
                Vector3 d = position - SyncedSpot(t);
                if (Mathf.Abs(d.y) < 4f && Flat(d).magnitude < TaskRadius) return true;
            }
            return false;
        }

        // ---- every machine: the synced spots ----

        int SyncedTaskCount
        {
            get
            {
                var gm = GameManager.Instance;
                var net = PartyModeNet.Instance;
                if (!gm || gm.Mode != this || !net || net.CellCount < 2 || net.CellCount % 2 != 0) return 0;
                int count = net.CellCount / 2;
                for (int t = 0; t < count; t++)
                    if (net.Cell(t) >= patrol.Count) return 0;
                return count;
            }
        }

        Vector3 SyncedSpot(int t) => patrol[PartyModeNet.Instance.Cell(t)];

        float SyncedProgress(int t)
        {
            var net = PartyModeNet.Instance;
            return net.Cell(net.CellCount / 2 + t) / 100f;
        }

        int SyncedDone
        {
            get
            {
                int done = 0, count = SyncedTaskCount;
                for (int t = 0; t < count; t++) if (SyncedProgress(t) >= 1f) done++;
                return done;
            }
        }

        // ---- every machine: the spots on the map ----

        sealed class TaskMarker
        {
            public int spot;
            public GameObject root;
            public Material pad, column;
            public Light lamp;
        }

        readonly List<TaskMarker> taskMarkers = new();
        static readonly int LightColumnColorId = Shader.PropertyToID("_Color");
        static readonly int PadProgressId = Shader.PropertyToID("_Progress"), PadStrengthId = Shader.PropertyToID("_Strength");
        static readonly Vector3 TaskRigSize = new(4.6f, 3.5f, 1.33f);

        void UpdateTaskMarkers(bool round)
        {
            int count = round ? SyncedTaskCount : 0;
            bool same = count == taskMarkers.Count;
            for (int t = 0; same && t < count; t++) same = taskMarkers[t].spot == PartyModeNet.Instance.Cell(t);
            if (!same)
            {
                ClearTaskMarkers();
                for (int t = 0; t < count; t++) taskMarkers.Add(MakeTaskMarker(PartyModeNet.Instance.Cell(t)));
            }
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 3f);
            for (int t = 0; t < taskMarkers.Count; t++)
            {
                var m = taskMarkers[t];
                float progress = SyncedProgress(t);
                bool done = progress >= 1f;
                if (m.pad)
                {
                    m.pad.SetColor(LightColumnColorId, done ? TaskDoneColor : TaskGreen);
                    m.pad.SetFloat(PadProgressId, progress);
                    m.pad.SetFloat(PadStrengthId, done ? 0.35f : 1.2f + 0.3f * pulse);
                }
                // the work lamp stutters while the job waits, steadies as it goes, is switched off when done
                if (m.lamp) m.lamp.intensity = done ? 0f : TaskLamp * Mathf.Lerp(Mathf.PerlinNoise(Time.time * 5f, t * 7f) < 0.3f ? 0.35f : 1f, 1f, progress);
                if (m.column) m.column.SetColor(LightColumnColorId, done ? Color.clear : new Color(TaskGreen.r, TaskGreen.g, TaskGreen.b, 0.22f * pulse));
            }
        }

        TaskMarker MakeTaskMarker(int spot)
        {
            Vector3 at = patrol[spot];
            var m = new TaskMarker { spot = spot, root = new GameObject("NightTask") };
            if (root) m.root.transform.SetParent(root, false);
            m.root.transform.position = at;
            // the ring to sit in with its dial, a work site at its edge, a column of light to find it by in the fog
            var padShader = Shader.Find("CarParty/Night Task Pad");
            var pad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            pad.name = "TaskPad";
            Destroy(pad.GetComponent<Collider>());
            pad.transform.SetParent(m.root.transform, false);
            pad.transform.SetPositionAndRotation(at + Vector3.up * 0.05f, Quaternion.Euler(90f, 0f, 0f));
            pad.transform.localScale = Vector3.one * (TaskRadius * 2f / 0.95f);
            m.pad = padShader && padShader.isSupported ? new Material(padShader) { name = "NightTaskPad" } : ArenaKit.Glow(new Color(TaskGreen.r, TaskGreen.g, TaskGreen.b, 0.4f), 0.9f);
            pad.GetComponent<Renderer>().sharedMaterial = m.pad;
            AddTaskRig(m, at);
            var shader = Shader.Find("CarParty/Fx Light Column");
            if (shader && shader.isSupported)
            {
                var column = ArenaKit.Cylinder(m.root.transform, "TaskColumn", at + Vector3.up * 14f, 1.3f, 28f, TaskGreen);
                m.column = new Material(shader) { name = "NightTaskColumn" };
                column.GetComponent<Renderer>().sharedMaterial = m.column;
                column.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (var r in m.root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return m;
        }

        const float TaskLamp = 5f;

        // a generator, a lamp on a mast and tools on the first free side of the ring, looking in; none free: only the ring
        void AddTaskRig(TaskMarker m, Vector3 at)
        {
            if (!ArenaKit.HasModel("HauntTaskRig")) return;
            float first = Mathf.Atan2(at.x - center.x, at.z - center.z) * Mathf.Rad2Deg;
            for (int i = 0; i < 12; i++)
            {
                var outward = Quaternion.Euler(0f, first + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 30f, 0f);
                Vector3 foot = at + outward * Vector3.forward * (TaskRadius + 1.1f);
                bool free = true;
                foreach (var other in Physics.OverlapBox(foot + Vector3.up * 1.9f, TaskRigSize * 0.5f, outward, ~0, QueryTriggerInteraction.Ignore))
                    if (!other.attachedRigidbody) free = false;
                if (!free) continue;
                var inward = outward * Quaternion.Euler(0f, 180f, 0f);
                var rig = ArenaKit.Box(m.root.transform, "TaskRig", foot + Vector3.up * (TaskRigSize.y * 0.5f - 0.01f), TaskRigSize, IronTeal, inward, false, "HauntTaskRig");
                var stop = new GameObject("TaskRigSolid");
                stop.transform.SetParent(m.root.transform, false);
                stop.transform.SetPositionAndRotation(foot + Vector3.up * 0.7f, inward);
                stop.AddComponent<BoxCollider>().size = new Vector3(TaskRigSize.x, 1.4f, TaskRigSize.z);
                var lamp = new GameObject("TaskLamp").AddComponent<Light>();
                lamp.transform.SetParent(rig.transform.parent, false);
                lamp.transform.position = foot + inward * new Vector3(1.1f, 3.3f, 0.7f);
                lamp.type = LightType.Point;
                lamp.color = new Color(1f, 0.9f, 0.7f);
                lamp.range = 11f;
                lamp.intensity = TaskLamp;
                lamp.shadows = LightShadows.None;
                m.lamp = lamp;
                return;
            }
        }

        void ClearTaskMarkers()
        {
            foreach (var m in taskMarkers)
            {
                if (m.root) Destroy(m.root);
                if (m.pad) Destroy(m.pad);
                if (m.column) Destroy(m.column);
            }
            taskMarkers.Clear();
        }

        // ---- every machine: the hider's own screen ----

        float hudStillSince = -1f;
        int hudTasksDone = -1;

        /// <summary>Called from ObserveHud: a spot finished, all of them, and the local hider's still clock.</summary>
        void ObserveTasks(bool quiet)
        {
            int count = SyncedTaskCount, done = SyncedDone;
            if (count == 0 || quiet) hudTasksDone = done;
            if (count > 0 && done > hudTasksDone && hudTasksDone >= 0)
            {
                bool all = done >= count;
                HudEvents.Raise(HudEvent.Center(new HudText(all ? "hud.night.tasks.all" : "hud.night.task.done"),
                    new HudText(all ? "hud.night.tasks.all.sub" : "hud.night.task.done.sub", count - done)));
            }
            hudTasksDone = done;

            var local = NetworkPlayer.Local;
            if (IsHider(local) && local.Car && !HuntersWaiting && Flat(local.Car.Velocity).magnitude < StillSpeed
                && !OnOpenTask(local.transform.position))
            {
                if (hudStillSince < 0f) hudStillSince = Time.time;
            }
            else hudStillSince = -1f;
        }

        /// <summary>The local hider is on an unfinished spot (its progress), or -1.</summary>
        float LocalTaskProgress(NetworkPlayer local)
        {
            if (!IsHider(local)) return -1f;
            for (int t = 0; t < SyncedTaskCount; t++)
            {
                if (SyncedProgress(t) >= 1f) continue;
                Vector3 d = local.transform.position - SyncedSpot(t);
                if (Mathf.Abs(d.y) < 4f && Flat(d).magnitude < TaskRadius) return SyncedProgress(t);
            }
            return -1f;
        }

        /// <summary>0..1 through the last seconds before sitting still shows the car.</summary>
        float LocalStillShare => !LocalStillWarning ? 0f : Mathf.Clamp((Time.time - hudStillSince - StillSeconds + StillWarnAhead) / StillWarnAhead, 0.02f, 0.99f);

        bool LocalStillWarning => hudStillSince >= 0f && Time.time - hudStillSince > StillSeconds - StillWarnAhead;
    }
}
