using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Host-driven street traffic: cars follow lanes through crossings, keep their distance, hoot, and now and then pull onto the pavement or into a car park. Looks come from a shared seed, positions from the host 10 times a second</summary>
    public sealed class TrafficSim
    {
        /// <summary>Street car paints, the hiders' too (so a colour gives nobody away)</summary>
        public static readonly Color[] Palette =
        {
            new(0.92f, 0.92f, 0.9f), new(0.12f, 0.12f, 0.13f), new(0.62f, 0.64f, 0.67f), new(0.38f, 0.4f, 0.43f),
            new(0.13f, 0.2f, 0.42f), new(0.62f, 0.1f, 0.09f), new(0.78f, 0.7f, 0.55f), new(0.16f, 0.32f, 0.2f),
            new(0.95f, 0.75f, 0.1f), new(0.85f, 0.4f, 0.1f), new(0.45f, 0.62f, 0.8f), new(0.4f, 0.16f, 0.12f),
        };

        const float Brake = 6f, Accel = 2.6f, Look = 38f, CarLength = 4.6f, Gap = 2.2f;
        const float LockReach = 20f, LockPatience = 5f, LockMaxHold = 12f;
        const float TurnRight = 5.5f, TurnLeft = 7f, OffRoad = 6f, InLot = 5.5f;
        const float SendInterval = 0.1f, Delay = 0.15f;
        const float ParkChance = 0.4f, PullOverChance = 0.15f;
        const float Open = 99f; // no limit on straights, the car's own cruise holds it
        const int AudibleCars = 6;
        const float AudibleRange = 80f;
        const int BytesPerCar = 10;
        const float Span = 256f;
        const float LevelApart = 4.5f;

        struct Waypoint
        {
            public Vector3 p;
            public float limit;
            public int stop; // stop line of this crossing, -1 none
            public int leave; // past this crossing, -1 none
        }

        sealed class Agent
        {
            public int id, model;
            public Color paint;
            public TrafficCar view;
            public readonly List<Waypoint> path = new();
            public int next;
            public Vector3 pos, fwd;
            public float speed, cruise, yaw;
            public float pace, nextPace; // own pace (cruise wanders around it), and when it next changes
            public int lane;
            public float waiting, blocked, nextHorn;
            public bool horn;
        }

        readonly TrafficCity city;
        readonly bool host;
        readonly Transform root;
        readonly CarModelLibrary library;
        int made;
        readonly List<Agent> agents = new();
        readonly int[] locks;
        readonly float[] lockSince;
        readonly System.Random random;
        float nextSend, nextAudio;
        readonly List<Vector3> obstacles = new();
        readonly List<bool> obstacleIsPlayer = new();
        readonly List<Vector3> samples = new();
        readonly List<float> sampleDistance = new();

        // clients: the host's last reports (clock, then per car x, z, yaw, speed, flags, height)
        readonly List<(double time, float[] x, float[] z, float[] yaw, float[] speed, byte[] flags, float[] y)> reports = new();
        double lastHornReport;

        /// <summary>The number of cars a seed stands for (its low byte)</summary>
        public static int CountOf(int seed) => seed & 0xFF;

        public static int NewSeed(int count) => (Random.Range(1, 1 << 22) << 8) | Mathf.Clamp(count, 0, 255);

        public int Count => agents.Count;

        public TrafficSim(TrafficCity city, int seed, bool host, CarModelLibrary library)
        {
            this.city = city;
            this.host = host;
            this.library = library;
            random = new System.Random(seed);
            locks = new int[city.Nodes.Count];
            lockSince = new float[city.Nodes.Count];
            for (int i = 0; i < locks.Length; i++) locks[i] = -1;
            root = new GameObject("TrafficCars").transform;
            if (city.Root) root.SetParent(city.Root, false);

            var selectable = new List<int>();
            if (library)
                for (int i = 0; i < library.Count; i++)
                    if (library.IsSelectable(i)) selectable.Add(i);
            int count = CountOf(seed);
            for (int i = 0; i < count; i++)
            {
                int model = selectable.Count > 0 ? selectable[random.Next(selectable.Count)] : 0;
                var paint = Palette[random.Next(Palette.Length)];
                float pace = Pace(random);
                agents.Add(new Agent { id = i, model = model, paint = paint, pace = pace, cruise = pace });
            }
        }

        /// <summary>Host: the cars are on their lanes and drive.</summary>
        public bool Placed { get; private set; }

        /// <summary>Makes the next few cars, hidden until they have a place; a model still being read holds them up. Until all are there.</summary>
        public void Build(int most)
        {
            for (; made < agents.Count && most > 0; most--)
            {
                if (library && !CarLodTable.Ready(library[agents[made].model].model)) return;
                Make(agents[made++]);
            }
        }

        void Make(Agent a)
        {
            var go = new GameObject($"TrafficCar_{a.id}");
            go.transform.SetParent(root, false);
            a.view = go.AddComponent<TrafficCar>();
            if (library) a.view.Setup(a.id, library, a.model, a.paint);
            go.SetActive(false);
        }

        /// <summary>A driver's own pace in m/s: dawdlers 22-32 km/h, most 36-50, hurried 54-68, so a hider can't just match the stream</summary>
        static float Pace(System.Random random)
        {
            double kind = random.NextDouble();
            float u = (float)random.NextDouble();
            return kind < 0.22 ? 6f + 3f * u : kind < 0.75 ? 10f + 4f * u : 15f + 4f * u;
        }

        public void Destroy()
        {
            if (root) Object.Destroy(root.gameObject);
            agents.Clear();
            reports.Clear();
        }

        /// <summary>Host: every car somewhere on a lane, away from keepClear and from each other</summary>
        public void Place(IReadOnlyList<Vector3> keepClear)
        {
            if (!host) return;
            while (made < agents.Count) Make(agents[made++]);
            foreach (var a in agents) a.view.gameObject.SetActive(true);
            Placed = true;
            var placed = new List<Vector3>();
            foreach (var a in agents)
            {
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    var lane = city.Lanes[random.Next(city.Lanes.Count)];
                    float t = 6f + (float)random.NextDouble() * Mathf.Max(0f, lane.length - 12f);
                    Vector3 p = lane.start + lane.dir * t;
                    bool free = true;
                    foreach (var k in keepClear) if ((k - p).sqrMagnitude < 18f * 18f) { free = false; break; }
                    if (free) foreach (var q in placed) if ((q - p).sqrMagnitude < 12f * 12f) { free = false; break; }
                    if (!free && attempt < 59) continue;
                    a.pos = p;
                    a.fwd = lane.dir;
                    a.yaw = Yaw(lane.dir);
                    a.lane = lane.index;
                    a.speed = a.cruise * 0.6f;
                    a.path.Clear();
                    a.next = 0;
                    a.path.Add(new Waypoint { p = lane.end, limit = Open, stop = lane.to, leave = -1 });
                    placed.Add(p);
                    a.view.Move(a.pos, a.yaw);
                    break;
                }
            }
        }

        /// <summary>Host, every physics step: drive every car, now and then send positions</summary>
        public void HostStep(float dt, IReadOnlyList<NetworkPlayer> players)
        {
            if (!host || !Placed) return;
            float now = Time.time;
            for (int i = 0; i < locks.Length; i++)
                if (locks[i] >= 0 && now - lockSince[i] > LockMaxHold) locks[i] = -1;

            obstacles.Clear();
            obstacleIsPlayer.Clear();
            foreach (var a in agents)
            {
                obstacles.Add(a.pos);
                obstacleIsPlayer.Add(false);
            }
            if (players != null)
                foreach (var p in players)
                {
                    if (!p || !p.IsInWorld) continue;
                    obstacles.Add(p.transform.position);
                    obstacleIsPlayer.Add(true);
                }
            city.Istanbul?.AddObstacles(obstacles, obstacleIsPlayer);

            foreach (var a in agents) Drive(a, dt, now);

            if (now >= nextSend)
            {
                nextSend = now + SendInterval;
                if (PartyModeNet.Instance) PartyModeNet.Instance.SendTraffic(Pack());
                foreach (var a in agents) a.horn = false;
            }
            UpdateAudio(now);
        }

        void Drive(Agent a, float dt, float now)
        {
            if (now >= a.nextPace)
            {
                a.nextPace = now + 6f + (float)random.NextDouble() * 12f;
                a.cruise = a.pace * (0.85f + 0.3f * (float)random.NextDouble());
            }
            while (Remaining(a) < Look + 40f) Extend(a);

            float target = a.cruise;
            float s = 0f;
            Vector3 previous = a.pos;
            bool crossing = false;
            float gap = Ahead(a, out bool player);
            for (int i = a.next; i < a.path.Count && s < Look; i++)
            {
                var w = a.path[i];
                s += Vector3.Distance(previous, w.p);
                previous = w.p;
                target = Mathf.Min(target, Mathf.Sqrt(w.limit * w.limit + 2f * Brake * s));
                if (w.stop < 0 || crossing) continue;
                crossing = true;
                if (!MayEnter(a, w.stop, s, gap >= s, dt, now)) target = Mathf.Min(target, Mathf.Sqrt(2f * Brake * Mathf.Max(0f, s - 0.5f)));
            }
            if (gap < Look) target = Mathf.Min(target, Mathf.Sqrt(2f * Brake * Mathf.Max(0f, gap - Gap)));

            if (player && gap < 8f && a.speed < 0.5f)
            {
                a.blocked += dt;
                if (a.blocked > 2f && now >= a.nextHorn)
                {
                    a.nextHorn = now + 3.5f;
                    a.horn = true;
                    a.view.Honk();
                }
            }
            else a.blocked = 0f;

            a.speed = Mathf.MoveTowards(a.speed, target, (target > a.speed ? Accel : Brake * 1.5f) * dt);

            float travel = a.speed * dt;
            while (travel > 0f && a.next < a.path.Count)
            {
                var w = a.path[a.next];
                Vector3 delta = w.p - a.pos;
                delta.y = 0f;
                float d = delta.magnitude;
                if (d <= travel)
                {
                    a.pos = w.p;
                    travel -= d;
                    Pass(a, w);
                    a.next++;
                }
                else
                {
                    // follow the waypoint's height (a ramp); level maps stay level
                    float rise = (w.p.y - a.pos.y) * (travel / d);
                    a.pos += delta / d * travel;
                    a.pos.y += rise;
                    travel = 0f;
                }
            }
            if (city.Istanbul != null) a.pos.y = city.Istanbul.CarY(a.pos.x, a.pos.z);
            if (a.next > 24)
            {
                a.path.RemoveRange(0, a.next);
                a.next = 0;
            }

            // face a little ahead along the path so it turns into a bend smoothly
            Vector3 look = PointAhead(a, 3f) - a.pos;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
            {
                a.fwd = look.normalized;
                a.yaw = Mathf.MoveTowardsAngle(a.yaw, Yaw(a.fwd), 140f * dt);
            }
            a.view.Move(a.pos, a.yaw);
        }

        static float Yaw(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

        float Remaining(Agent a)
        {
            float s = 0f;
            Vector3 previous = a.pos;
            for (int i = a.next; i < a.path.Count; i++)
            {
                s += Vector3.Distance(previous, a.path[i].p);
                previous = a.path[i].p;
            }
            return s;
        }

        Vector3 PointAhead(Agent a, float distance)
        {
            Vector3 previous = a.pos;
            for (int i = a.next; i < a.path.Count; i++)
            {
                float d = Vector3.Distance(previous, a.path[i].p);
                if (d >= distance) return previous + (a.path[i].p - previous) / Mathf.Max(d, 1e-4f) * distance;
                distance -= d;
                previous = a.path[i].p;
            }
            return previous + a.fwd * distance;
        }

        // nearest car or player ahead on the path (bumper-to-bumper gap)
        float Ahead(Agent a, out bool player)
        {
            player = false;
            samples.Clear();
            sampleDistance.Clear();
            Vector3 previous = a.pos;
            float s = 0f;
            for (int i = a.next; i < a.path.Count && s < Look; i++)
            {
                Vector3 to = a.path[i].p;
                float d = Vector3.Distance(previous, to);
                for (float k = 1.5f; k <= d && s + k < Look; k += 1.5f)
                {
                    samples.Add(previous + (to - previous) * (k / d));
                    sampleDistance.Add(s + k);
                }
                s += d;
                previous = to;
            }

            float best = float.MaxValue;
            for (int o = 0; o < obstacles.Count; o++)
            {
                if (o == a.id) continue;
                Vector3 other = obstacles[o];
                // on another level (under or over the expressway) is not in the way
                if (Mathf.Abs(other.y - a.pos.y) > LevelApart) continue;
                Vector3 rel = other - a.pos;
                rel.y = 0f;
                if (rel.sqrMagnitude > (Look + 3f) * (Look + 3f) || Vector3.Dot(rel, a.fwd) < 0f) continue;
                float reach = obstacleIsPlayer[o] ? 2.5f : 2.1f;
                for (int k = 0; k < samples.Count; k++)
                {
                    Vector3 d = samples[k] - other;
                    d.y = 0f;
                    if (d.sqrMagnitude > reach * reach) continue;
                    float gap = sampleDistance[k] - CarLength;
                    if (gap < best)
                    {
                        best = gap;
                        player = obstacleIsPlayer[o];
                    }
                    break;
                }
            }
            return best;
        }

        // one car in a crossing at a time: the first at its stop line takes it, others wait (not for ever)
        bool MayEnter(Agent a, int node, float distance, bool front, float dt, float now)
        {
            if (locks[node] == a.id) return true;
            if (distance > LockReach || !front) return true;
            if (locks[node] < 0)
            {
                locks[node] = a.id;
                lockSince[node] = now;
                a.waiting = 0f;
                return true;
            }
            a.waiting += dt;
            return a.waiting > LockPatience;
        }

        void Pass(Agent a, Waypoint w)
        {
            if (w.leave >= 0 && locks[w.leave] == a.id) locks[w.leave] = -1;
            if (w.stop >= 0) a.waiting = 0f;
        }

        void Extend(Agent a)
        {
            var last = city.Lanes[a.lane];
            var options = city.Out[last.to];
            int pick = -1;
            float total = 0f;
            foreach (int l in options)
            {
                var lane = city.Lanes[l];
                if (lane.to == last.from && options.Count > 1) continue;
                total += Vector3.Dot(lane.dir, last.dir) > 0.9f ? 2f : 1f;
            }
            float roll = (float)random.NextDouble() * total;
            foreach (int l in options)
            {
                var lane = city.Lanes[l];
                if (lane.to == last.from && options.Count > 1) continue;
                roll -= Vector3.Dot(lane.dir, last.dir) > 0.9f ? 2f : 1f;
                pick = l;
                if (roll <= 0f) break;
            }
            var next = city.Lanes[pick];

            float turn = Vector3.SignedAngle(last.dir, next.dir, Vector3.up);
            if (Mathf.Abs(turn) < 10f) Add(a, next.start, Open, leave: last.to);
            else
            {
                Vector3 corner = last.end + last.dir * Vector3.Dot(next.start - last.end, last.dir);
                corner.y = (last.end.y + next.start.y) * 0.5f;
                bool bend = city.Istanbul != null && Mathf.Abs(turn) < 35f;
                float limit = Mathf.Abs(turn) > 135f ? 4f : bend ? 11f : turn > 0f ? TurnRight : TurnLeft;
                for (int k = 1; k <= 6; k++)
                {
                    float t = k / 6f;
                    Vector3 p = (1 - t) * (1 - t) * last.end + 2 * (1 - t) * t * corner + t * t * next.start;
                    Add(a, p, limit, leave: k == 6 ? last.to : -1);
                }
            }

            double choice = random.NextDouble();
            if (next.detour != null && choice < ParkChance)
                foreach (var p in next.detour) Add(a, p, InLot);
            else if (choice > 1.0 - PullOverChance && next.length > 40f)
            {
                float from = 6f + (float)random.NextDouble() * (next.length - 38f);
                float side = TrafficCity.RoadHalf + 1.8f - TrafficCity.LaneOffset;
                Add(a, next.start + next.dir * from, Open);
                Add(a, next.start + next.dir * (from + 8f) + next.right * side, OffRoad);
                Add(a, next.start + next.dir * (from + 20f) + next.right * side, OffRoad);
                Add(a, next.start + next.dir * (from + 28f), OffRoad + 2f);
            }
            Add(a, next.end, Open, stop: next.to);
            a.lane = next.index;
        }

        static void Add(Agent a, Vector3 p, float limit, int stop = -1, int leave = -1) =>
            a.path.Add(new Waypoint { p = p, limit = limit, stop = stop, leave = leave });

        byte[] Pack()
        {
            var data = new byte[agents.Count * BytesPerCar];
            int o = 0;
            foreach (var a in agents)
            {
                Vector3 d = a.pos - city.Center;
                Write16(data, ref o, Quantize(d.x));
                Write16(data, ref o, Quantize(d.z));
                Write16(data, ref o, (ushort)Mathf.RoundToInt(Mathf.Repeat(a.yaw, 360f) / 360f * 65535f));
                data[o++] = (byte)Mathf.Clamp(Mathf.RoundToInt(a.speed * 8f), 0, 255);
                data[o++] = (byte)(a.horn ? 1 : 0);
                Write16(data, ref o, Quantize(d.y));
            }
            return data;
        }

        static ushort Quantize(float v) => (ushort)Mathf.Clamp(Mathf.RoundToInt((v + Span) / (Span * 2f) * 65535f), 0, 65535);
        static float Unquantize(int q) => q / 65535f * Span * 2f - Span;

        static void Write16(byte[] data, ref int o, ushort v)
        {
            data[o++] = (byte)(v & 0xFF);
            data[o++] = (byte)(v >> 8);
        }

        static int Read16(byte[] data, int o) => data[o] | (data[o + 1] << 8);

        /// <summary>Client: the host's report of where the cars are</summary>
        public void Receive(double time, byte[] data)
        {
            if (host || data == null || data.Length != agents.Count * BytesPerCar) return;
            if (reports.Count > 0 && time <= reports[reports.Count - 1].time) return; // late, out of order
            int n = agents.Count;
            var report = (time, new float[n], new float[n], new float[n], new float[n], new byte[n], new float[n]);
            for (int i = 0, o = 0; i < n; i++, o += BytesPerCar)
            {
                report.Item2[i] = Unquantize(Read16(data, o));
                report.Item3[i] = Unquantize(Read16(data, o + 2));
                report.Item4[i] = Read16(data, o + 4) / 65535f * 360f;
                report.Item5[i] = data[o + 6] / 8f;
                report.Item6[i] = data[o + 7];
                report.Item7[i] = Unquantize(Read16(data, o + 8));
            }
            reports.Add(report);
            while (reports.Count > 12) reports.RemoveAt(0);
        }

        /// <summary>Client, every physics step: cars where the host had them a moment ago</summary>
        public void ClientStep()
        {
            if (host || reports.Count == 0 || !NetworkManager.Singleton) return;
            double at = NetworkManager.Singleton.ServerTime.Time - Delay;
            int later = reports.FindIndex(r => r.time >= at);
            var newest = reports[reports.Count - 1];
            for (int i = 0; i < agents.Count; i++)
            {
                Vector3 p;
                float yaw;
                if (later > 0)
                {
                    var a = reports[later - 1];
                    var b = reports[later];
                    float t = (float)((at - a.time) / System.Math.Max(1e-4, b.time - a.time));
                    p = new Vector3(Mathf.Lerp(a.x[i], b.x[i], t), Mathf.Lerp(a.y[i], b.y[i], t), Mathf.Lerp(a.z[i], b.z[i], t));
                    yaw = Mathf.LerpAngle(a.yaw[i], b.yaw[i], t);
                }
                else if (later == 0)
                {
                    var a = reports[0];
                    p = new Vector3(a.x[i], a.y[i], a.z[i]);
                    yaw = a.yaw[i];
                }
                else
                {
                    float ahead = Mathf.Min((float)(at - newest.time), 0.4f);
                    var forward = Quaternion.Euler(0f, newest.yaw[i], 0f) * Vector3.forward;
                    p = new Vector3(newest.x[i], newest.y[i], newest.z[i]) + forward * newest.speed[i] * ahead;
                    yaw = newest.yaw[i];
                }
                var view = agents[i].view;
                if (!view) continue;
                if (!view.gameObject.activeSelf) view.gameObject.SetActive(true);
                Vector3 world = city.Center + p;
                if (city.Istanbul != null) world.y = city.Istanbul.CarY(world.x, world.z);
                view.Move(world, yaw);
            }
            foreach (var r in reports)
            {
                if (r.time <= lastHornReport || r.time > at) continue;
                lastHornReport = r.time;
                for (int i = 0; i < agents.Count; i++)
                    if ((r.flags[i] & 1) != 0 && agents[i].view) agents[i].view.Honk();
            }
            UpdateAudio(Time.time);
        }

        // only the nearest few engines sound (each is a voice synthesised on the audio thread)
        void UpdateAudio(float now)
        {
            if (now < nextAudio) return;
            nextAudio = now + 0.5f;
            var listener = Camera.main ? Camera.main.transform.position : city.Center;
            agents.Sort((x, y) => Distance(x, listener).CompareTo(Distance(y, listener)));
            for (int i = 0; i < agents.Count; i++)
            {
                var view = agents[i].view;
                if (view) view.SetAudible(i < AudibleCars && Distance(agents[i], listener) < AudibleRange);
            }
            agents.Sort((x, y) => x.id.CompareTo(y.id));
        }

        static float Distance(Agent a, Vector3 p) => a.view ? Vector3.Distance(a.view.transform.position, p) : float.MaxValue;
    }
}
