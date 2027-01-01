using CarParty.Localization;
using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Cars;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The minefield race: squares with hidden mines along a course (<see cref="MineField"/>), first car over the finish scores</summary>
    public partial class MineRaceMode : GameMode
    {
        [Header("Track")]
        [SerializeField] Vector3 center = new(-2800f, 300f, 0f);

        [Header("Rules")]
        [Tooltip("Share of the squares off the safe ways that hide a mine.")]
        [SerializeField, Range(0f, 0.6f)] float mineShare = 0.45f;
        [Tooltip("Seconds a car that set off a mine lies burning before its driver starts over from the start line.")]
        [SerializeField] float wreckSeconds = 2.6f;
        [Tooltip("Seconds the others get to finish once the first car is in.")]
        [SerializeField] float afterFirst = 20f;

        const byte Untouched = 0, Crossed = 1, Blown = 2;

        Transform root;
        byte[] shown;
        struct TyreSample { public Vector3 left, right, center, hub; public float distance; }
        readonly Dictionary<CarController.Wheel, TyreSample> tyreLast = new();
        readonly HashSet<CarController.Wheel> activeTyres = new();
        readonly List<CarController.Wheel> staleTyres = new();
        MineTyreMesh tyres;
        Material tyreMaterial;
        ParticleSystem sandSpray;
        readonly Dictionary<CarController.Wheel, float> sandEmission = new();
        bool wasTrailRound;
        CellWatch cellWatch;

        bool[] mines;
        Vector3[] minePositions;
        readonly List<NetworkPlayer> finished = new();
        readonly Dictionary<NetworkPlayer, Vector3> lastSafe = new();
        readonly Dictionary<NetworkPlayer, Pose> previousPosition = new();
        // blown apart and burning: when each starts over
        readonly Dictionary<NetworkPlayer, float> wreckedUntil = new();
        readonly Dictionary<NetworkPlayer, int> blownUp = new();
        bool playing;

        int CellCount => field ? field.Count : 0;
        static int Seed => PartyModeNet.Instance ? PartyModeNet.Instance.MazeSeed : 1;

        // over the ground, so that neither shows through the other (m)
        const float TrailLift = 0.035f;

        public override string DisplayName => Loc.T("mode.mine.name");
        public override string Instructions => ArenaInstructions;

        public override bool IsRoundOver
        {
            get
            {
                if (TimeRemaining <= 0f) return true;
                if (!playing) return false;
                var racing = (Players ?? new List<NetworkPlayer>()).Where(p => p && p.IsInWorld).ToList();
                return racing.Count > 0 && racing.All(finished.Contains);
            }
        }

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in finished)
                if (p) yield return ("feat.mine.finish", "featunit.mine.finish", p, 1f);
            foreach (var (p, count) in blownUp)
                if (p && count > 0) yield return ("feat.mine.blown", "featunit.mine.blown", p, count);
        }

        protected override bool BuildsMap => true;

        protected override void ClearMap()
        {
            if (root) Destroy(root.gameObject);
            root = null;
            field = null;
            route = null;
            nearMines.Clear();
            shown = null;
            tyreLast.Clear();
            activeTyres.Clear();
            sandEmission.Clear();
            sandSpray = null;
            if (tyres != null) Destroy(tyres.Mesh);
            if (tyreMaterial) Destroy(tyreMaterial);
            tyres = null;
            tyreMaterial = null;
            wasTrailRound = false;
        }

        void Update()
        {
            if (Generated && !field) AttachFront();
            if (!field) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd
                        && net.CellCount == CellCount;
            if (cellWatch.Due(net, mine, shown)) ShowCells(net, mine);
            bool trailRound = mine && gm.State == GameState.Playing;
            if (trailRound && !wasTrailRound)
            {
                tyreLast.Clear();
                sandEmission.Clear();
                if (sandSpray) sandSpray.Clear();
                tyres?.Clear();
            }
            wasTrailRound = trailRound;
            if (trailRound) UpdateTrails();
            else { tyreLast.Clear(); sandEmission.Clear(); }
        }

        void ShowCells(PartyModeNet net, bool mine)
        {
            List<int> newCraters = null, filled = null;
            for (int i = 0; i < CellCount; i++)
            {
                byte state = mine ? net.Cell(i) : Untouched;
                if (state == shown[i]) continue;
                if (state == Blown || shown[i] == Blown)
                {
                    if (state == Blown) (newCraters ??= new List<int>()).Add(i);
                    else (filled ??= new List<int>()).Add(i);
                }
                shown[i] = state;
            }
            if (newCraters == null && filled == null) return;
            field.Dig(newCraters ?? new List<int>(), filled ?? new List<int>(), Seed);
            ReprojectTyreTrails(newCraters?.ConvertAll(i => field.MinePosition(i, Seed)), newCraters);
        }

        void BuildTyreTrails()
        {
            var shader = Resources.Load<Shader>("Shaders/MineTyreTrace");
            if (!shader) return;
            tyreMaterial = new Material(shader) { name = "MineTyreTrace_Runtime" };
            tyreMaterial.SetColor("_TraceColor", field.Trail);
            var go = new GameObject("SandTyreTrails");
            go.transform.SetParent(root, false);
            tyres = new MineTyreMesh();
            go.AddComponent<MeshFilter>().sharedMesh = tyres.Mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = tyreMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void UpdateTrails()
        {
            if (tyres == null) return;
            activeTyres.Clear();
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.Car || !p.IsInWorld || p.TeleportPending) continue;
                var car = p.Car;
                Vector3 up = car.transform.up;
                foreach (var wheel in car.Wheels)
                {
                    if (wheel == null || !wheel.anchor || !wheel.grounded) continue;
                    int puffs = PuffsDue(car, wheel, up);
                    Vector3 hub = wheel.anchor.position - up * wheel.suspensionLength;
                    bool tracked = tyreLast.TryGetValue(wheel, out var last);
                    // the ground is looked up only when there is something to put on it
                    if (tracked && puffs == 0 && (hub - last.hub).sqrMagnitude < 0.3f * 0.3f) { activeTyres.Add(wheel); continue; }
                    if (!UnderWheel(car, wheel, out var point, out var normal)) continue;
                    activeTyres.Add(wheel);
                    if (puffs > 0) EmitSand(car, wheel, point, normal, puffs);
                    if (!tracked)
                    {
                        tyreLast[wheel] = new TyreSample { center = point, hub = hub };
                        continue;
                    }
                    Vector3 delta = point - last.center;
                    float length = delta.magnitude;
                    if (length < 0.35f) continue;
                    if (length > 3f) { tyreLast[wheel] = new TyreSample { center = point, hub = hub }; continue; }
                    Vector3 side = Vector3.Cross(normal, delta.normalized).normalized * 0.19f;
                    if (!SandPoint(point - side, out var left) || !SandPoint(point + side, out var right))
                    { tyreLast.Remove(wheel); continue; }
                    left += Vector3.up * TrailLift; right += Vector3.up * TrailLift;
                    if (last.left != Vector3.zero)
                    {
                        float slip = Mathf.Max(wheel.slide, Mathf.Clamp01(Mathf.Abs(Vector3.Dot(car.transform.right, car.Velocity)) / 6f));
                        tyres.Add(new TyreSegment { a = last.left, b = last.right, c = left, d = right,
                            center = (last.center + point) * 0.5f, v0 = last.distance, v1 = last.distance + length,
                            intensity = Mathf.Lerp(0.65f, 1f, Mathf.Clamp01(slip)) });
                    }
                    tyreLast[wheel] = new TyreSample { center = point, hub = hub, left = left, right = right, distance = last.distance + length };
                }
            }
            staleTyres.Clear();
            foreach (var wheel in tyreLast.Keys) if (!activeTyres.Contains(wheel)) staleTyres.Add(wheel);
            foreach (var wheel in staleTyres) tyreLast.Remove(wheel);
            staleTyres.Clear();
            foreach (var wheel in sandEmission.Keys) if (!activeTyres.Contains(wheel)) staleTyres.Add(wheel);
            foreach (var wheel in staleTyres) sandEmission.Remove(wheel);
            tyres.Upload();
        }

        // the course's ground where a wheel stands on it
        bool UnderWheel(CarController car, CarController.Wheel wheel, out Vector3 point, out Vector3 normal)
        {
            Vector3 foot = wheel.anchor.position - car.transform.up * (wheel.suspensionLength + car.WheelRadius);
            normal = Vector3.up;
            // on planks over a ditch there is nothing to mark
            if (!SandPoint(foot, out point) || foot.y > point.y + 0.35f) return false;
            normal = field.Normal(point);
            return true;
        }

        // how fast the wheel runs over the ground and how hard it throws sand
        static float SandThrow(CarController car, CarController.Wheel wheel, Vector3 normal, out Vector3 velocity, out float speed, out float slip)
        {
            velocity = Vector3.ProjectOnPlane(car.Velocity, normal);
            speed = velocity.magnitude;
            slip = Mathf.Max(wheel.slide, Mathf.Clamp01(Mathf.Abs(Vector3.Dot(car.transform.right, velocity)) / 6f));
            return Mathf.Clamp01(speed / 18f + slip * 0.55f);
        }

        int PuffsDue(CarController car, CarController.Wheel wheel, Vector3 up)
        {
            float strength = SandThrow(car, wheel, up, out _, out float speed, out float slip);
            if (speed < 1.5f && slip < 0.15f) { sandEmission.Remove(wheel); return 0; }
            float accumulated = sandEmission.GetValueOrDefault(wheel) + Mathf.Lerp(9f, 25f, strength) * Time.deltaTime;
            int count = Mathf.Min(5, Mathf.FloorToInt(accumulated));
            sandEmission[wheel] = Mathf.Min(1f, accumulated - count);
            return count;
        }

        // one shared world-space system, to bound particle cost
        void EmitSand(CarController car, CarController.Wheel wheel, Vector3 point, Vector3 normal, int count)
        {
            if (!sandSpray)
            {
                var fx = car.GetComponent<CarParty.Fx.CarFx>();
                if (!fx || !fx.SmokeMaterial || !root) return;
                var go = new GameObject("MineSandSpray");
                go.transform.SetParent(root, false);
                sandSpray = go.AddComponent<ParticleSystem>();
                sandSpray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = sandSpray.main;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 600;
                main.gravityModifier = 0.1f;
                var emission = sandSpray.emission;
                emission.enabled = false;
                var shape = sandSpray.shape;
                shape.enabled = false;
                var size = sandSpray.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.8f));
                var colour = sandSpray.colorOverLifetime;
                colour.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
                colour.color = gradient;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = fx.SmokeMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                sandSpray.Play();
            }
            float strength = SandThrow(car, wheel, normal, out var velocity, out float speed, out _);
            Vector3 backward = speed > 0.3f ? -velocity.normalized : -car.transform.forward;
            Color dust = field.Dust;
            for (int i = 0; i < count; i++)
            {
                var puff = new ParticleSystem.EmitParams
                {
                    position = point + normal * 0.24f + backward * Random.Range(0.2f, 0.5f),
                    velocity = backward * Random.Range(1.5f, 3.0f) + normal * Random.Range(0.8f, 1.7f)
                               + car.transform.right * Random.Range(-0.55f, 0.55f),
                    startSize = Random.Range(0.4f, 0.65f) * Mathf.Lerp(0.85f, 1.25f, strength),
                    startLifetime = Random.Range(0.7f, 1.15f),
                    startColor = new Color(dust.r, dust.g, dust.b, Mathf.Lerp(0.42f, 0.65f, strength)),
                    rotation = Random.Range(0f, 360f),
                };
                sandSpray.Emit(puff, 1);
            }
        }

        bool SandPoint(Vector3 point, out Vector3 ground)
        {
            ground = field.OnGround(point);
            return field.Covers(point);
        }

        // keep surviving tracks on the new collider, crater slopes included
        void ReprojectTyreTrails(List<Vector3> changed, List<int> newCraters)
        {
            tyreLast.Clear();
            if (tyres == null || tyres.Count == 0 || changed == null || changed.Count == 0) return;
            bool any = false;
            var updated = new List<TyreSegment>(tyres.Count);
            for (int i = 0; i < tyres.Count; i++)
            {
                var segment = tyres[i];
                bool affected = false;
                for (int k = 0; k < changed.Count && !affected; k++)
                {
                    float dx = segment.center.x - changed[k].x, dz = segment.center.z - changed[k].z;
                    affected = dx * dx + dz * dz < 9f * 9f;
                }
                if (!affected) { updated.Add(segment); continue; }
                any = true;
                Vector3 start = (segment.a + segment.b) * 0.5f, end = (segment.c + segment.d) * 0.5f;
                int parts = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(start, end) / 0.5f), 1, 8);
                for (int part = 0; part < parts; part++)
                {
                    float t0 = (float)part / parts, t1 = (float)(part + 1) / parts;
                    Vector3 a = Vector3.Lerp(segment.a, segment.c, t0), b = Vector3.Lerp(segment.b, segment.d, t0);
                    Vector3 c = Vector3.Lerp(segment.a, segment.c, t1), d = Vector3.Lerp(segment.b, segment.d, t1);
                    Vector3 middle = (a + b + c + d) * 0.25f;
                    bool erased = false;
                    if (newCraters != null) foreach (int hole in newCraters)
                        if (field.Bowl(hole, middle) > 0.55f) { erased = true; break; }
                    if (erased || !SandPoint(a, out a) || !SandPoint(b, out b) || !SandPoint(c, out c) || !SandPoint(d, out d)) continue;
                    Vector3 lift = Vector3.up * TrailLift;
                    updated.Add(new TyreSegment { a = a + lift, b = b + lift, c = c + lift, d = d + lift,
                        center = (a + b + c + d) * 0.25f, v0 = Mathf.Lerp(segment.v0, segment.v1, t0),
                        v1 = Mathf.Lerp(segment.v0, segment.v1, t1), intensity = segment.intensity });
                }
            }
            if (any) tyres.Replace(updated);
        }

        public override Pose GetSpawnPose(int slot)
        {
            if (Generated && !field) AttachFront();
            return field ? field.Start(slot) : new Pose(center + Vector3.up * 2f, Quaternion.identity);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            finished.Clear();
            lastSafe.Clear();
            previousPosition.Clear();
            wreckedUntil.Clear();
            blownUp.Clear();
            playing = false;
            ResetRadar();
            if (Generated && !field) AttachFront();
            if (!field)
            {
                mines = null;
                Debug.LogError("[CarParty] The minefield has no map: " + ArenaName);
                return;
            }
            var net = PartyModeNet.Instance;
            if (net) { net.SetMazeSeed(Random.Range(1, int.MaxValue)); net.ResetCells(CellCount); }
            // drawn on the host alone: what the clients know of the round's seed must not give the mines away
            mines = field.LayMines(mineShare, Random.Range(1, int.MaxValue));
            minePositions = new Vector3[mines.Length];
            for (int i = 0; i < mines.Length; i++) minePositions[i] = field.MinePosition(i, Seed);
        }

        public override void OnPlayingStarted() => playing = true;

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!playing || !net || net.CellCount != CellCount || mines == null) return;
            TellMines();
            float now = Time.time;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                if (p.TeleportPending) { previousPosition.Remove(p); continue; }
                if (wreckedUntil.TryGetValue(p, out float until))
                {
                    if (now >= until) StartOver(p);
                    continue;
                }
                Vector3 position = p.transform.position;
                if (field.Lost(position))
                {
                    Respawn(p);
                    continue;
                }
                if (!finished.Contains(p) && field.PastFinish(position))
                {
                    finished.Add(p);
                    p.SetModeValue(100);
                    if (finished.Count == 1) TimeRemaining = Mathf.Min(TimeRemaining, afterFirst);
                    continue;
                }
                // home: nothing on the field can send it back
                if (finished.Contains(p)) continue;
                int index = field.CellAt(position);
                if (index < 0) { previousPosition.Remove(p); continue; }
                p.SetModeValue(Mathf.Max(p.ModeValue, field.Percent(index)));
                var current = new Pose(position, Quaternion.Euler(0f, p.transform.eulerAngles.y, 0f));
                Pose previous = previousPosition.TryGetValue(p, out var old) ? old : current;
                previousPosition[p] = current;
                if ((current.position - previous.position).sqrMagnitude > 400f) previous = current;
                // sweep the whole footprint between server samples so a safe-looking track never covers an armed mine
                Vector2 min = new(-1f, -2f), max = new(1f, 2f);
                float bottomOffset = -0.6f;
                if (p.Car)
                {
                    var bounds = p.Car.BodyBounds;
                    min = new Vector2(bounds.min.x, bounds.min.z);
                    max = new Vector2(bounds.max.x, bounds.max.z);
                    bottomOffset = bounds.min.y;
                    foreach (var wheel in p.Car.Wheels)
                    {
                        if (wheel == null || !wheel.anchor) continue;
                        Vector3 local = p.Car.transform.InverseTransformPoint(wheel.anchor.position);
                        bottomOffset = Mathf.Min(bottomOffset, local.y - wheel.suspensionLength - p.Car.WheelRadius);
                        min = Vector2.Min(min, new Vector2(local.x - 0.25f, local.z - 0.25f));
                        max = Vector2.Max(max, new Vector2(local.x + 0.25f, local.z + 0.25f));
                    }
                    var scale = p.Car.transform.lossyScale;
                    bottomOffset *= Mathf.Abs(scale.y);
                    min = new Vector2(min.x * Mathf.Abs(scale.x), min.y * Mathf.Abs(scale.z));
                    max = new Vector2(max.x * Mathf.Abs(scale.x), max.y * Mathf.Abs(scale.z));
                }
                min -= Vector2.one * 0.35f;
                max += Vector2.one * 0.35f;
                float travel = Vector3.Distance(previous.position, current.position);
                int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(travel / 0.5f, Quaternion.Angle(previous.rotation, current.rotation) / 8f)), 1, 64);
                int hit = -1;
                float first = float.MaxValue;
                for (int i = 0; i < mines.Length; i++)
                {
                    if (!mines[i]) continue;
                    Vector3 m = minePositions[i];
                    Vector2 a = new(previous.position.x, previous.position.z), b = new(current.position.x, current.position.z);
                    Vector2 q = new(m.x, m.z), ab = b - a;
                    float t = ab.sqrMagnitude > 0.001f ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude) : 0f;
                    float radius = new Vector2(Mathf.Max(Mathf.Abs(min.x), Mathf.Abs(max.x)), Mathf.Max(Mathf.Abs(min.y), Mathf.Abs(max.y))).magnitude + 0.5f;
                    if ((q - (a + t * ab)).sqrMagnitude > radius * radius) continue;
                    // craters may have changed the surface here
                    if (SandPoint(m, out var surface)) m.y = surface.y;
                    for (int step = 0; step <= steps; step++)
                    {
                        float at = (float)step / steps;
                        if (at >= first) break;
                        Vector3 sample = Vector3.Lerp(previous.position, current.position, at);
                        Quaternion turn = Quaternion.Slerp(previous.rotation, current.rotation, at);
                        if (!InsideMineFootprint(m, sample, turn, min, max, bottomOffset)) continue;
                        hit = i;
                        first = at;
                        break;
                    }
                }
                if (hit >= 0) { Blow(hit, p); continue; }
                if (net.Cell(index) == Untouched) net.SetCell(index, Crossed);
                if (SandPoint(position, out var ground) && position.y + bottomOffset <= ground.y + 0.4f)
                    lastSafe[p] = position;
            }
        }

        // footprint overlaps the mine and the car's bottom is near its surface
        static bool InsideMineFootprint(Vector3 mine, Vector3 position, Quaternion rotation, Vector2 min, Vector2 max, float bottomOffset)
        {
            if (position.y + bottomOffset > mine.y + 0.35f) return false;
            Vector3 local = Quaternion.Inverse(rotation) * (mine - position);
            return local.x >= min.x && local.x <= max.x && local.z >= min.y && local.z <= max.y;
        }

        void Blow(int index, NetworkPlayer victim)
        {
            var net = PartyModeNet.Instance;
            mines[index] = false;
            net.SetCell(index, Blown);
            Vector3 point = field.OnGround(minePositions[index]);
            net.MineBoom(point + Vector3.up * 0.2f, 5f);
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                // from the body, so a car beside the mine is hit by the nearest flank
                float d = Blasts.BodyDistance(p, point);
                float share = p == victim ? 1f : Mathf.Clamp01(1f - d / 6f);
                if (share <= 0f) continue;
                // nose-up under the nose, thrown aside by a flank
                Blasts.Strike(p, point, 6f * share, 9f * share, Mathf.Lerp(1f, 0.15f, share));
                // the wreck tumbles as it likes
                if (p == victim) continue;
                p.SettleAfterMine();
                p.PlayHitEverywhere(p.transform.position + Vector3.up * 0.5f, 10f + 20f * share);
            }
            blownUp[victim] = blownUp.GetValueOrDefault(victim) + 1;
            victim.BlowApart();
            victim.SetBurning(true);
            victim.SetInputEnabled(false);
            wreckedUntil[victim] = Time.time + wreckSeconds;
        }

        // one mine costs the whole way: a whole car again, back at the start line
        void StartOver(NetworkPlayer p)
        {
            wreckedUntil.Remove(p);
            lastSafe.Remove(p);
            previousPosition.Remove(p);
            p.SetBurning(false);
            p.MakeWhole();
            PlaceAtSpawn(p);
            p.SetModeValue(0);
            p.SetInputEnabled(true);
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (playing && player.IsInWorld && !wreckedUntil.ContainsKey(player)) Respawn(player);
        }

        void Respawn(NetworkPlayer p)
        {
            if (lastSafe.TryGetValue(p, out var safe)) p.Teleport(safe, field.Facing(safe));
            else PlaceAtSpawn(p);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            finished.Remove(player);
            lastSafe.Remove(player);
            previousPosition.Remove(player);
            wreckedUntil.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            foreach (var p in wreckedUntil.Keys.Where(p => p)) p.SetInputEnabled(true);
            wreckedUntil.Clear();
            var net = PartyModeNet.Instance;
            if (net) net.ResetCells(CellCount);
            if (finished.Count > 0) return new List<NetworkPlayer> { finished[0] };
            // nobody over the line: the furthest up the field
            var all = (Players ?? new List<NetworkPlayer>()).Where(p => p).ToList();
            int best = all.Count > 0 ? all.Max(p => p.ModeValue) : 0;
            return best > 0 ? all.Where(p => p.ModeValue == best).ToList() : new List<NetworkPlayer>();
        }

        public override float Placing(NetworkPlayer player)
        {
            int through = finished.IndexOf(player);
            if (through >= 0) return 1000f - through;
            return player ? player.ModeValue : 0f;
        }

        public override bool BotsUseGrid => false;

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var net = PartyModeNet.Instance;
            if (!playing || !field || !net || net.CellCount != CellCount) return BotGoal.None;
            if (finished.Contains(bot)) return BotGoal.DriveTo(field.Rest(bot.Slot), 0f).AvoidingCars();
            route ??= new MineRoute(field);
            var known = BotRadar(bot);
            Vector3 aim = route.Plan(bot.transform.position, Mathf.Lerp(6f, 2.5f, Aggression(bot)), net.Cell, known, out bool sure, out bool straight);
            return Threading(bot, aim, known, sure, straight);
        }

        // HUD from replicated state only: ModeValue is the share up the strip, 100 over the line

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1;
        int hudBooms;
        float hudStalledAt = -1f;

        public override HudArchetype HudLayout => HudArchetype.Race;

        float StripMetres => field ? field.Length : 0f;

        static bool Over(NetworkPlayer p) => p && p.ModeValue >= 100;

        // over the line first (in seen order), then by progress
        List<NetworkPlayer> HudOrder()
        {
            if (hudOrderFrame == Time.frameCount) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrder.Clear();
            hudOrder.AddRange(NetworkPlayer.All.Where(Over).OrderBy(p => hud.DoneAt(p) < 0f ? float.MaxValue : hud.DoneAt(p)));
            hudOrder.AddRange(NetworkPlayer.All.Where(p => p && p.IsInWorld && !Over(p)).OrderByDescending(p => p.ModeValue));
            return hudOrder;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            if (quiet)
            {
                hudBooms = 0;
                hudStalledAt = -1f;
            }
            var local = NetworkPlayer.Local;
            bool anyOver = NetworkPlayer.All.Any(p => hud.DoneAt(p) >= 0f);
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                bool over = Over(p);
                bool newlyOver = over && hud.DoneAt(p) < 0f;
                hud.MarkDone(p, over);
                if (newlyOver && !quiet)
                {
                    HudEvents.Raise(HudEvent.Feed(HudIcon.Finish, p));
                    if (!anyOver && p != local && local && !Over(local))
                        HudEvents.Raise(HudEvent.Center(new HudText("hud.race.firstin", player: p),
                            new HudText("hud.race.closing.sub", Mathf.Ceil(GameManager.Instance.RoundTimeRemaining))));
                    anyOver = true;
                }
                hud.Changed(p, p.ModeValue, out _);
                if (!hud.Stalled(p) || quiet || !p.IsInWorld) continue;
                HudEvents.Raise(HudEvent.Feed(HudIcon.Mine, p));
                if (p != local) continue;
                hudBooms++;
                hudStalledAt = Time.time;
                HudEvents.Raise(HudEvent.Center(new HudText("hud.mine.wrecked"), new HudText("hud.mine.wrecked.sub")));
            }
            hud.TrackLocal(local);
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            var order = HudOrder();
            int index = order.IndexOf(player);
            if (Over(player))
            {
                entry.Rank = index + 1;
                entry.State = HudRankState.Finished;
                entry.Progress = 1f;
                float at = hud.DoneAt(player);
                if (at >= 0f)
                {
                    entry.Kind = HudValueKind.Seconds;
                    entry.Value = at;
                }
                else entry.ValueKey = "hud.state.finished";
                return entry;
            }
            if (!player.IsInWorld)
            {
                entry.State = HudRankState.Watching;
                return entry;
            }
            // level on the strip: same place
            int first = index;
            while (first > 0 && !Over(order[first - 1]) && order[first - 1].ModeValue == player.ModeValue) first--;
            entry.Rank = first + 1;
            entry.Kind = HudValueKind.Metres;
            entry.Value = player.ModeValue / 100f * StripMetres;
            entry.Progress = Mathf.Clamp01(player.ModeValue / 100f);
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = MapOptionKey(Arena);
            var local = NetworkPlayer.Local;
            if (local && hudBooms > 0)
                into.Counters.Add(new HudCounter { Icon = HudIcon.Mine, Key = "hud.mine.booms", Value = hudBooms, Team = -1 });
            var gm = GameManager.Instance;
            if (gm && NetworkPlayer.All.Any(Over))
                into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.race.closing", gm.RoundTimeRemaining));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            var order = HudOrder();
            int rank = order.IndexOf(local) + 1;
            if (Over(local))
            {
                into.Main = rank == 1 ? new HudText("hud.race.won") : new HudText("hud.race.finished", rank);
                into.Done = true;
                into.Sub = new HudText("hud.race.watch");
                return;
            }
            into.Main = new HudText("hud.race.rank", rank, order.Count);
            into.Sub = new HudText("hud.race.metresleft", Mathf.Ceil((100 - local.ModeValue) / 100f * StripMetres));
            into.Trend = hud.Trend(rank);
            if (hud.StillFor > 3f) into.Hint = new HudText("hud.hint.safe");
            else if (HasRadar && local.ModeValue < 6) into.Hint = new HudText("hud.mine.radar.hint");
        }

        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            if (!local || local.InputEnabled || hudStalledAt < 0f) return;
            float left = 1f - (Time.time - hudStalledAt) / Mathf.Max(0.1f, wreckSeconds);
            if (left <= 0f) return;
            var slot = HudSlot.Make(HudIcon.Mine, null, "hud.mine.boom");
            slot.Cooldown = Mathf.Clamp01(left);
            into.Add(slot);
        }
    }
}
