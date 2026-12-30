using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using CarParty.Localization;

namespace CarParty.Modes
{
    /// <summary>The parking master: lit bays each turn, first car to park straight and still takes one. Host replicates parked cars and targets (cells: 0 inactive, 1 available, 2 + taker's slot)</summary>
    public class ParkingMode : GameMode
    {
        [Header("Car park")]
        [SerializeField] Vector3 center = new(-1200f, 300f, 2400f);

        [SerializeField] ParkingHallView hall;

        [Tooltip("Always this map (its scene's name, e.g. Map_Park_Arizona), to try one out; empty: another each time.")]
        [SerializeField] string onlyMap = string.Empty;

        [Header("Rules")]
        [Tooltip("Seconds a turn lasts at most (it ends sooner once every lit bay is taken).")]
        [SerializeField] float turnTime = 30f;
        [SerializeField] float breakTime = 4f;
        [Tooltip("Seconds a car must stand still in the bay to take it.")]
        [SerializeField] float holdTime = 1f;

        const float Half = 64f;
        const float BayWidth = 3.2f, BayDepth = 6f;
        const int Lit = 1, TakenBase = 2;
        const int Parking = 1, Break = 2;
        const int Points = 3;

        static readonly Color Concrete = new(0.42f, 0.42f, 0.44f);
        static readonly Color Line = new(0.92f, 0.92f, 0.9f);
        static readonly Color Pillar = new(0.62f, 0.6f, 0.56f);
        static readonly Color Barrier = new(0.85f, 0.7f, 0.15f);
        static readonly Color LitColor = new(0.3f, 1f, 0.45f);

        struct Bay
        {
            public Vector3 middle, into, right;
            public bool blocked;
        }

        readonly List<Bay> bays = new();
        readonly List<Pose> starts = new();
        Transform root;
        readonly List<Material> paint = new();

        readonly PartyMotion motion = new();
        readonly Dictionary<NetworkPlayer, (int bay, float since)> holding = new();
        readonly HashSet<NetworkPlayer> parkedThisTurn = new();
        readonly Dictionary<NetworkPlayer, int> backingOut = new();
        int turn;
        float phaseEnds;
        bool playing;

        readonly Dictionary<int, (GameObject marks, Material material, byte shown)> shownBays = new();
        readonly Dictionary<int, (GameObject car, Material material, byte appearance)> parkedCars = new();


        // scene name on screen (unknown: none); PrototypeBuilder.ParkMaps lists them
        static readonly Dictionary<string, string> MapNames = new()
        {
            { "Map_Park_Bolu", "Bolu Dağı Dinlenme Tesisi" },
            { "Map_Park_Antalya", "Antalya Havalimanı" },
            { "Map_Park_Canakkale", "Çanakkale İskelesi" },
            { "Map_Park_Istanbul", "İstanbul AVM" },
            { "Map_Park_Uludag", "Uludağ Kayak Merkezi" },
            { "Map_Park_Arizona", "Arizona Arabalı Sineması" },
            { "Map_Park_Izmir", "İzmir Lunaparkı" },
        };

        public string MapName => MapNames.ContainsKey(MapScene ?? string.Empty) ? Loc.T("map." + MapScene) : string.Empty;

        /// <summary>Host, before a round: the map set in <see cref="onlyMap"/>, or another than last time.</summary>
        public override int PickMapChoice()
        {
            if (!string.IsNullOrEmpty(onlyMap))
                for (int i = 0; i < MapSceneCount; i++)
                    if (MapSceneAt(i) == onlyMap) return i;
            return base.PickMapChoice();
        }

        /// <summary>Host, for bots: round start as any mode, and always over every bay (big lots reach far from starts)</summary>
        public override Bounds BotArea
        {
            get
            {
                var area = base.BotArea;
                if (!hall) return area;
                const float Margin = 12f;
                foreach (var bay in bays)
                {
                    area.Encapsulate(new Vector3(bay.middle.x - Margin, area.center.y, bay.middle.z - Margin));
                    area.Encapsulate(new Vector3(bay.middle.x + Margin, area.center.y, bay.middle.z + Margin));
                }
                return area;
            }
        }

        public override string DisplayName => Loc.T("mode.park.name");

        public override string RecordKey => "park";
        public override string RecordName => Loc.T("mode.park.record");
        public override string RecordUnit => Loc.T("mode.park.record.unit");
        public override string Instructions => Loc.T("mode.park.rules");
        public override bool IsRoundOver => TimeRemaining <= 0f;

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p && p.ModeValue > 0))
                yield return ("feat.park.points", "featunit.park.points", p, p.ModeValue);
        }

        protected override bool BuildsMap => !HasMapSceneSet;

        protected override void BuildMap() => BuildCarPark();

        protected override void ClearMap()
        {
            foreach (var bay in shownBays.Values)
            {
                if (bay.marks) Destroy(bay.marks);
                if (bay.material) Destroy(bay.material);
            }
            shownBays.Clear();
            ClearParkedCars();
            foreach (var m in paint) if (m) Destroy(m);
            paint.Clear();
            if (root) Destroy(root.gameObject);
            root = null;
            bays.Clear();
            starts.Clear();
        }


        void BindMall()
        {
            if (!hall || root) return;
            bays.Clear(); starts.Clear(); shownBays.Clear();
            root = new GameObject("ParkingRoundMarks").transform;
            root.SetParent(hall.transform, false);
            foreach (var point in hall.Bays)
            {
                Vector3 into = hall.transform.TransformDirection(point.into).normalized;
                bays.Add(new Bay { middle = hall.transform.TransformPoint(point.position), into = into,
                    right = new Vector3(into.z, 0, -into.x) });
            }
            foreach (var start in hall.Starts)
                starts.Add(new Pose(hall.transform.TransformPoint(start.position),
                    Quaternion.LookRotation(hall.transform.TransformDirection(start.forward))));
        }

        public override void PrepareRound() => BindMall();

        void BuildCarPark()
        {
            root = ArenaKit.Root("ParkingLot");
            var random = new System.Random(4321);
            var flat = new FlatMarks();
            ArenaKit.Box(root, "Floor", center + Vector3.down * 0.5f, new Vector3(Half * 2f + 4f, 1f, Half * 2f + 4f), Concrete, art: "ParkFloor");

            foreach (float rowMiddle in new[] { -38f, -4f, 30f })
            {
                for (float x = -46f; x <= 46.1f; x += BayWidth)
                {
                    AddBay(flat, new Vector3(x, 0f, rowMiddle - BayDepth * 0.5f), Vector3.forward);
                    AddBay(flat, new Vector3(x, 0f, rowMiddle + BayDepth * 0.5f), Vector3.back);
                }
                for (float x = -44.4f; x <= 44.5f; x += BayWidth * 4f)
                    ArenaKit.Box(root, "Pillar", center + new Vector3(x, 2f, rowMiddle), new Vector3(0.8f, 4f, 0.8f), Pillar, art: "ParkPillar");
            }
            for (float z = -50f; z <= 50.1f; z += BayWidth)
            {
                AddBay(flat, new Vector3(-Half + BayDepth * 0.5f + 0.6f, 0f, z), Vector3.left);
                AddBay(flat, new Vector3(Half - BayDepth * 0.5f - 0.6f, 0f, z), Vector3.right);
            }

            // parked cars in a third of the bays: never lit, just in the way
            var library = Library;
            for (int i = 0; i < bays.Count; i++)
            {
                if (random.NextDouble() > 0.32 || !library) continue;
                var bay = bays[i];
                bay.blocked = true;
                bays[i] = bay;
                ParkedCar(library, bay, random, out var material);
                if (material) paint.Add(material);
            }

            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                ArenaKit.Box(root, "Barrier", center + turn * new Vector3(0f, 0.6f, Half + 0.5f), new Vector3(1f, 1.2f, Half * 2f + 2f), Barrier,
                    turn * Quaternion.Euler(0f, 90f, 0f), art: "ParkBarrier");
                ArenaKit.Box(root, "Booth", center + turn * new Vector3(Half - 4f, 1.5f, Half - 4f), new Vector3(3f, 3f, 3f), new Color(0.3f, 0.45f, 0.7f),
                    turn * Quaternion.Euler(0f, 225f, 0f), art: "ParkBooth");
            }
            foreach (float z in new[] { -54f, -21f, 13f, 47f })
                foreach (float x in new[] { -30f, 0f, 30f })
                    ArenaKit.Box(root, "Lamp", center + new Vector3(x, 3.5f, z), new Vector3(0.3f, 7f, 0.3f), Pillar, art: "ParkLamp");

            flat.Build(root);

            for (int i = 0; i < 16; i++)
            {
                float z = i % 2 == 0 ? -21f : 13f;
                float x = -35f + (i / 2) * 10f;
                starts.Add(new Pose(center + new Vector3(x, 0.6f, z + (i % 4 < 2 ? -2.5f : 2.5f)), Quaternion.LookRotation(i % 4 < 2 ? Vector3.right : Vector3.left)));
            }
        }

        void AddBay(FlatMarks flat, Vector3 local, Vector3 into)
        {
            var bay = new Bay { middle = center + local, into = into, right = new Vector3(into.z, 0f, -into.x) };
            bays.Add(bay);
            float yaw = Mathf.Atan2(into.x, into.z) * Mathf.Rad2Deg;
            flat.Add(Line, bay.middle + Vector3.up * 0.02f + bay.right * BayWidth * 0.5f, 0.12f, BayDepth, yaw);
            flat.Add(Line, bay.middle + Vector3.up * 0.02f - bay.right * BayWidth * 0.5f, 0.12f, BayDepth, yaw);
            var stop = ArenaKit.Box(root, "WheelStop", bay.middle + into * (BayDepth * 0.5f - 0.5f) + Vector3.up * 0.075f, new Vector3(1.8f, 0.15f, 0.25f),
                Pillar, Quaternion.LookRotation(into), collider: false, art: "ParkWheelStop");
            stop.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        GameObject ParkedCar(CarModelLibrary library, Bay bay, System.Random random, out Material material)
        {
            int model = library.Selectable(random.Next(library.Count));
            var car = new GameObject("ParkedCar").transform;
            car.SetParent(root, false);
            bool reversed = random.NextDouble() < 0.4;
            car.SetPositionAndRotation(bay.middle, Quaternion.LookRotation(reversed ? -bay.into : bay.into));
            var bounds = TrafficCar.Dress(car, library, model, TrafficSim.Palette[random.Next(TrafficSim.Palette.Length)], out _, out material);
            var box = car.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            return car.gameObject;
        }

        const int CarsAFrame = 5;

        void ClearParkedCars()
        {
            foreach (var item in parkedCars.Values)
            {
                if (item.car) { item.car.SetActive(false); Destroy(item.car); }
                if (item.material) Destroy(item.material);
            }
            parkedCars.Clear();
        }

        // the cars the host chose, most of them new ones at a time
        void SyncParkedCars(PartyModeNet net, bool mine, int most)
        {
            if (!hall || !mine || net.ParkedCarCount != bays.Count)
            { ClearParkedCars(); return; }
            var library = Library;
            for (int i = 0; i < bays.Count; i++)
            {
                byte appearance = net.ParkedCar(i);
                if (parkedCars.TryGetValue(i, out var existing))
                {
                    if (existing.appearance == appearance && existing.car) continue;
                    if (existing.car) { existing.car.SetActive(false); Destroy(existing.car); }
                    if (existing.material) Destroy(existing.material);
                    parkedCars.Remove(i);
                }
                if (appearance == 0 || !library || library.Count == 0 || most-- <= 0) continue;
                var car = ParkedCar(library, bays[i], new System.Random((appearance * 48611) ^ (i * 7919)), out var material);
                car.name = $"ParkedCar_{i}";
                parkedCars[i] = (car, material, appearance);
            }
        }

        static CarModelLibrary Library
        {
            get
            {
                var visuals = FindAnyObjectByType<CarVisuals>();
                return visuals ? visuals.Library : null;
            }
        }

        void Update()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            BindMall();
            if (!root)
            {
                foreach (var shown in shownBays.Values) if (shown.material) Destroy(shown.material);
                shownBays.Clear();
                ClearParkedCars();
                return;
            }
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd
                        && net.CellCount == bays.Count;
            SyncParkedCars(net, mine || net && gm && gm.IsSpawned && gm.Mode == this && gm.State == GameState.Loading, CarsAFrame);
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 6f);
            for (int i = 0; i < bays.Count; i++)
            {
                byte cell = mine ? net.Cell(i) : (byte)0;
                // client gets targets and obstacles separately; never show a parked car's bay as available
                if (hall && mine && net.ParkedCar(i) != 0) cell = 0;
                if (hall) hall.ShowState(i, cell);
                shownBays.TryGetValue(i, out var shown);
                if (cell == 0)
                {
                    if (shown.marks)
                    {
                        Destroy(shown.marks);
                        if (shown.material) Destroy(shown.material);
                        shownBays.Remove(i);
                    }
                    continue;
                }
                if (!shown.marks || shown.shown != cell)
                {
                    if (shown.marks)
                    {
                        Destroy(shown.marks);
                        if (shown.material) Destroy(shown.material);
                    }
                    shown = (BayMarks(i, cell, out var material), material, cell);
                    shownBays[i] = shown;
                    if (cell >= TakenBase && NetworkPlayer.Local && NetworkPlayer.Local.Slot == cell - TakenBase)
                        Audio.SoundBank.Play2D(Audio.SoundBank.Ding, 0.8f);
                }
                if (cell == Lit && shown.material) ArenaKit.SetColor(shown.material, new Color(LitColor.r, LitColor.g, LitColor.b, 0.25f * pulse));
            }
        }

        GameObject BayMarks(int index, byte cell, out Material beam)
        {
            var bay = bays[index];
            var marks = new GameObject($"Bay_{index}");
            marks.transform.SetParent(root, false);
            Color color = cell == Lit ? LitColor : ColorOf(cell - TakenBase);
            var turn = Quaternion.LookRotation(bay.into);
            void Bar(Vector3 at, Vector3 size)
            {
                var go = ArenaKit.Box(marks.transform, "BayGlow", at, size, color, turn, collider: false);
                go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Vector3 m = bay.middle + Vector3.up * 0.04f;
            // side bars run past the corners, end bar between: no two bars share a top
            Bar(m + bay.right * BayWidth * 0.5f, new Vector3(0.25f, 0.05f, BayDepth + 0.25f));
            Bar(m - bay.right * BayWidth * 0.5f, new Vector3(0.25f, 0.05f, BayDepth + 0.25f));
            Bar(m + bay.into * BayDepth * 0.5f, new Vector3(BayWidth - 0.25f, 0.05f, 0.25f));
            Bar(m - bay.into * BayDepth * 0.5f, new Vector3(BayWidth - 0.25f, 0.05f, 0.25f));
            beam = null;
            if (cell == Lit && !hall)
            {
                beam = ArenaKit.Fade(new Color(LitColor.r, LitColor.g, LitColor.b, 0.25f));
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                DestroyImmediate(go.GetComponent<Collider>());
                go.name = "BayBeam";
                go.transform.SetParent(marks.transform, false);
                go.transform.position = bay.middle + Vector3.up * 12f;
                go.transform.localScale = new Vector3(2.4f, 12f, 2.4f);
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = beam;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (ArenaKit.Model(marks.transform, "ParkTargetSign") is { } sign)
                    sign.transform.position = bay.middle + Vector3.up * 3.5f;
            }
            return marks;
        }

        static Color ColorOf(int slot)
        {
            var p = NetworkPlayer.All.FirstOrDefault(q => q && q.Slot == slot);
            return p ? p.Color : Color.white;
        }


        public override Pose GetSpawnPose(int slot)
        {
            BindMall();
            if (starts.Count == 0) return new Pose(center + Vector3.up, Quaternion.identity);
            var pose = starts[Mathf.Abs(slot) % starts.Count];
            return new Pose(pose.position, pose.rotation);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            BindMall();
            base.BeginRound(players);
            motion.Clear();
            holding.Clear();
            parkedThisTurn.Clear();
            botClaims.Clear();
            backingOut.Clear();
            turn = 0;
            playing = false;
            var net = PartyModeNet.Instance;
            if (!net) return;
            net.ResetCells(bays.Count);
            for (int i = 0; i < bays.Count; i++) net.SetCell(i, 0);
            if (!laidOut || net.ParkedCarCount != (hall ? bays.Count : 0)) LayOut(net, players);
            laidOut = false;
            SyncParkedCars(net, true, int.MaxValue);
        }

        // host: this round's parked cars were chosen behind the loading screen
        bool laidOut;

        public override void StagePlayers(IReadOnlyList<NetworkPlayer> players)
        {
            BindMall();
            if (PartyModeNet.Instance) LayOut(PartyModeNet.Instance, players);
            laidOut = true;
        }

        void LayOut(PartyModeNet net, IReadOnlyList<NetworkPlayer> players)
        {
            net.ResetParkedCars(hall ? bays.Count : 0);
            PopulateParkedCars(net, players);
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            NextTurn();
        }

        void NextTurn()
        {
            var net = PartyModeNet.Instance;
            if (!net) return;
            turn++;
            holding.Clear();
            parkedThisTurn.Clear();
            botClaims.Clear();
            backingOut.Clear();
            for (int i = 0; i < bays.Count; i++) net.SetCell(i, 0);
            int count = Mathf.Max(1, (Players.Count(p => p) + 1) / 2);
            // not a bay a car already stands in (a leftover would take it for free)
            var free = Enumerable.Range(0, bays.Count).Where(i => !bays[i].blocked && net.ParkedCar(i) == 0 && !Occupied(bays[i]))
                .OrderBy(_ => Random.value).ToList();
            var picked = new List<int>();
            foreach (int i in free)
            {
                if (picked.Count >= count) break;
                if (picked.Any(j => Vector3.Distance(bays[j].middle, bays[i].middle) < 25f)) continue;
                picked.Add(i);
            }
            foreach (int i in picked) net.SetCell(i, Lit);
            net.SetPhase(Parking, turnTime);
            phaseEnds = Time.time + turnTime;
        }

        void PopulateParkedCars(PartyModeNet net, IReadOnlyList<NetworkPlayer> players)
        {
            if (!hall || net.ParkedCarCount != bays.Count || !Library) return;
            // layout chosen before the countdown; keep player spawn areas clear (a car just sent there may not have arrived)
            var spawns = players.Where(p => p).Select(p => GetSpawnPose(p.Slot).position).ToList();
            for (int i = 0; i < bays.Count; i++)
            {
                if (players.Any(p => p && p.IsInWorld && Near(bays[i], p.transform.position, 7f)) || spawns.Any(s => Near(bays[i], s, 7f))) continue;
                net.SetParkedCar(i, Random.value < .28f ? (byte)Random.Range(1, 256) : (byte)0);
            }
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            // out of the car park and falling: back to start
            if (Players != null)
                foreach (var p in Players)
                    if (p && p.IsInWorld && Fell(p, center.y - 10f)) PlaceAtSpawn(p);
            var net = PartyModeNet.Instance;
            if (!playing || !net || net.CellCount != bays.Count) return;
            float now = Time.time;
            motion.Sample(Players);

            if (net.Phase == Break)
            {
                if (now >= phaseEnds && TimeRemaining > breakTime + 6f) NextTurn();
                return;
            }

            bool anyLit = false;
            for (int i = 0; i < bays.Count; i++) if (net.Cell(i) == Lit) anyLit = true;
            if (!anyLit || now >= phaseEnds)
            {
                net.SetPhase(Break, breakTime);
                phaseEnds = now + breakTime;
                return;
            }

            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || parkedThisTurn.Contains(p)) continue;
                int bay = ParkedIn(p, net, out bool neat, out bool backwards);
                if (bay < 0 || motion.Speed(p) > 0.8f)
                {
                    holding.Remove(p);
                    continue;
                }
                if (!holding.TryGetValue(p, out var hold) || hold.bay != bay) holding[p] = hold = (bay, now);
                if (now - hold.since < holdTime) continue;
                net.SetCell(bay, (byte)Mathf.Min(255, TakenBase + p.Slot));
                parkedThisTurn.Add(p);
                holding.Remove(p);
                p.SetModeValue(p.ModeValue + Points + (neat ? 1 : 0) + (backwards ? 1 : 0));
                p.PlayHitEverywhere(p.transform.position + Vector3.up, 2f);
            }
        }

        /// <summary>The lit bay this car stands in, inside its lines and straight (-1 none)</summary>
        int ParkedIn(NetworkPlayer p, PartyModeNet net, out bool neat, out bool backwards)
        {
            neat = backwards = false;
            for (int i = 0; i < bays.Count; i++)
            {
                if (net.Cell(i) != Lit || net.ParkedCar(i) != 0 || bays[i].blocked) continue;
                if (Fit(p.transform, bays[i], out neat, out backwards) == Fitting.Parked) return i;
            }
            return -1;
        }

        enum Fitting { Outside, Crooked, Parked }

        /// <summary>How a car stands in a bay: outside; in but crooked or off the lines; or parked (neat: centred and dead straight)</summary>
        static Fitting Fit(Transform car, Bay bay, out bool neat, out bool backwards)
        {
            neat = backwards = false;
            Vector3 rel = car.position - bay.middle;
            float along = Vector3.Dot(rel, bay.into), across = Vector3.Dot(rel, bay.right);
            if (Mathf.Abs(across) > BayWidth * 0.5f || Mathf.Abs(along) > BayDepth * 0.5f) return Fitting.Outside;
            Vector3 forward = car.forward;
            forward.y = 0f;
            float angle = Vector3.Angle(forward, bay.into);
            float off = Mathf.Min(angle, 180f - angle);
            if (Mathf.Abs(across) > 0.75f || Mathf.Abs(along) > 1.2f || off > 15f) return Fitting.Crooked;
            neat = Mathf.Abs(across) < 0.3f && off < 5f;
            backwards = angle > 90f;
            return Fitting.Parked;
        }

        bool Occupied(Bay bay)
        {
            foreach (var p in Players)
                if (p && p.IsInWorld && Fit(p.transform, bay, out _, out _) != Fitting.Outside) return true;
            return false;
        }

        static bool Near(Bay bay, Vector3 point, float distance)
        {
            Vector3 delta = point - bay.middle;
            delta.y = 0f;
            return delta.sqrMagnitude < distance * distance;
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            motion.Forget(player);
            holding.Remove(player);
            parkedThisTurn.Remove(player);
            backingOut.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            var net = PartyModeNet.Instance;
            if (net)
            {
                for (int i = 0; i < net.CellCount; i++) net.SetCell(i, 0);
                net.ResetParkedCars(0);
            }
            var scored = (Players ?? new List<NetworkPlayer>()).Where(p => p).ToList();
            int best = scored.Count > 0 ? scored.Max(p => p.ModeValue) : 0;
            return best > 0 ? scored.Where(p => p.ModeValue == best).ToList() : new List<NetworkPlayer>();
        }

        public override float Placing(NetworkPlayer player) => player ? player.ModeValue : 0f;

        readonly Dictionary<NetworkPlayer, int> botClaims = new();

        // bots: nearest lit bay, in from the aisle, stop in it; bold ones block a rival's bay mouth or shove a crooked one out
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var net = PartyModeNet.Instance;
            if (!playing || !net || net.CellCount != bays.Count) return BotGoal.None;
            Vector3 position = bot.transform.position;
            if (parkedThisTurn.Contains(bot))
            {
                botClaims.Remove(bot);
                return Aggression(bot) > 0.6f ? BlockARival(bot, net, position) : BotGoal.None;
            }
            int best = -1;
            float bestCost = float.MaxValue;
            for (int i = 0; i < bays.Count; i++)
            {
                if (net.Cell(i) != Lit) continue;
                float d = Vector3.Distance(position, bays[i].middle);
                float rival = Players.Where(p => p && p != bot && p.IsInWorld && !parkedThisTurn.Contains(p))
                    .Select(p => Vector3.Distance(p.transform.position, bays[i].middle)).DefaultIfEmpty(float.MaxValue).Min();
                float cost = d + (rival < d - 6f ? 40f : 0f);
                foreach (var claim in botClaims)
                    if (claim.Key && claim.Key != bot && claim.Value == i && !parkedThisTurn.Contains(claim.Key)
                        && Vector3.Distance(claim.Key.transform.position, bays[i].middle) < d)
                    {
                        cost += 25f;
                        break;
                    }
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = i;
                }
            }
            if (best < 0) return BotGoal.None;
            botClaims[bot] = best;
            var bay = bays[best];
            if (Aggression(bot) > 0.6f)
            {
                var squatter = Players.FirstOrDefault(p => p && p != bot && p.IsInWorld && !parkedThisTurn.Contains(p)
                    && Fit(p.transform, bay, out _, out _) == Fitting.Crooked && Vector3.Distance(p.transform.position, position) < 12f);
                if (squatter) return BotGoal.DriveTo(squatter.transform.position, 9f);
            }
            Vector3 rel = position - bay.middle;
            rel.y = 0f;
            float outward = Vector3.Dot(rel, -bay.into);
            float lateral = Vector3.Dot(rel, bay.right);
            Vector3 forward = bot.transform.forward;
            forward.y = 0f;
            float heading = Vector3.Angle(forward, bay.into); // 0: nose in
            float speed = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            Vector3 aisle = bay.middle - bay.into * 8f;
            // stop exactly on its middle: BotDriver eases in all the way
            Vector3 stop = bay.middle;

            if (backingOut.TryGetValue(bot, out int backing) && backing != best) backingOut.Remove(bot);
            if (backingOut.ContainsKey(bot))
            {
                if (outward < 6f) return BotGoal.DriveTo(aisle, 4f);
                backingOut.Remove(bot);
            }
            var fit = Fit(bot.transform, bay, out _, out _);
            if (fit == Fitting.Crooked && speed < 1f)
            {
                if ((heading < 15f || heading > 165f) && Mathf.Abs(lateral) <= 0.75f) return BotGoal.DriveTo(stop, 0f).Precisely();
                backingOut[bot] = best;
                return BotGoal.DriveTo(aisle, 4f);
            }
            if (fit != Fitting.Outside && heading < 30f) return BotGoal.DriveTo(stop, 0f).Precisely();
            // in front, near its line: onto the line a few metres on, then straight in rather than swinging from the side
            if (outward > 2.5f && Mathf.Abs(lateral) < 2.4f && heading < 110f)
            {
                float aimOut = Mathf.Max(-1.5f, outward - 5f);
                return BotGoal.DriveTo(bay.middle - bay.into * aimOut, Mathf.Clamp(outward * 0.7f, 3f, 7f)).AvoidingCars();
            }
            float toAisle = Vector3.Distance(position, aisle);
            return BotGoal.DriveTo(aisle, Mathf.Clamp(toAisle * 0.45f, 7f, 22f), boost: toAisle > 40f).AvoidingCars();
        }

        BotGoal BlockARival(NetworkPlayer bot, PartyModeNet net, Vector3 position)
        {
            int target = -1;
            float best = 40f;
            foreach (var rival in Players)
            {
                if (!rival || rival == bot || !rival.IsInWorld || parkedThisTurn.Contains(rival)) continue;
                for (int i = 0; i < bays.Count; i++)
                {
                    if (net.Cell(i) != Lit) continue;
                    float d = Vector3.Distance(rival.transform.position, bays[i].middle);
                    if (d >= best || Vector3.Distance(position, bays[i].middle) > 45f) continue;
                    best = d;
                    target = i;
                }
            }
            if (target < 0) return BotGoal.None;
            var bay = bays[target];
            Vector3 mouth = bay.middle - bay.into * 4f;
            return BotGoal.DriveTo(mouth, Vector3.Distance(position, mouth) < 3f ? 0f : 16f).AvoidingCars();
        }


        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1, hudPhase = -1, hudHoldBay = -1;
        float hudHoldSince;
        byte[] hudCells = System.Array.Empty<byte>();

        public override HudArchetype HudLayout => HudArchetype.Points;

        bool BaysReady(PartyModeNet net) => net && net.CellCount == bays.Count && bays.Count > 0;

        List<NetworkPlayer> HudOrder()
        {
            if (hudOrderFrame == Time.frameCount) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrder.Clear();
            hudOrder.AddRange(NetworkPlayer.All.Where(p => p).OrderByDescending(p => p.ModeValue));
            return hudOrder;
        }

        int PlaceOf(NetworkPlayer p)
        {
            var order = HudOrder();
            int i = order.IndexOf(p);
            while (i > 0 && order[i - 1].ModeValue == p.ModeValue) i--;
            return i + 1;
        }

        int FreeBays(PartyModeNet net)
        {
            int free = 0;
            if (BaysReady(net)) for (int i = 0; i < bays.Count; i++) if (net.Cell(i) == Lit && net.ParkedCar(i) == 0) free++;
            return free;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            var net = PartyModeNet.Instance;
            var local = NetworkPlayer.Local;
            if (!BaysReady(net)) return;
            if (hudCells.Length != bays.Count)
            {
                hudCells = new byte[bays.Count];
                quiet = true;
            }
            int phase = net.Phase;
            if (!quiet && phase == Parking && hudPhase == Break) HudEvents.Raise(HudEvent.Center(new HudText("hud.park.newbays")));
            hudPhase = phase;
            for (int i = 0; i < bays.Count; i++)
            {
                byte now = net.Cell(i), was = hudCells[i];
                hudCells[i] = now;
                if (quiet || was != Lit || now < TakenBase || !local) continue;
                if (now == TakenBase + local.Slot)
                {
                    Fit(local.transform, bays[i], out bool neat, out bool backwards);
                    HudEvents.Raise(HudEvent.Center(new HudText("hud.park.parked")));
                    HudEvents.Raise(HudEvent.Popup(new HudText("hud.park.gain.park", Points), HudTone.Gain));
                    if (neat) HudEvents.Raise(HudEvent.Popup(new HudText("hud.park.gain.neat"), HudTone.Gain));
                    if (backwards) HudEvents.Raise(HudEvent.Popup(new HudText("hud.park.gain.back"), HudTone.Gain));
                }
                else if (local.IsInWorld && Fit(local.transform, bays[i], out _, out _) != Fitting.Outside)
                    HudEvents.Raise(HudEvent.Center(new HudText("hud.park.stolen")));
            }
            var order = HudOrder();
            var leader = order.Count > 0 && order[0].ModeValue > 0 && (order.Count == 1 || order[1].ModeValue < order[0].ModeValue) ? order[0] : null;
            if (hud.LeaderChanged(leader) && !quiet) HudEvents.Raise(HudEvent.Feed(HudIcon.Crown, leader));
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            entry.Rank = PlaceOf(player);
            entry.Kind = HudValueKind.Count;
            entry.Value = player.ModeValue;
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            if (MapNames.ContainsKey(MapScene ?? string.Empty)) into.MapKey = "map." + MapScene;
            var net = PartyModeNet.Instance;
            if (!BaysReady(net)) return;
            into.Counters.Add(new HudCounter { Icon = HudIcon.Parking, Key = "hud.park.free", Value = FreeBays(net), Team = -1 });
            into.Chips.Add(net.Phase == Break
                ? new HudChip(HudChipKind.Event, "hud.park.next", net.PhaseRemaining)
                : new HudChip(HudChipKind.Event, "hud.park.turn", net.PhaseRemaining));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            int place = PlaceOf(local);
            into.Main = new HudText("hud.park.score", local.ModeValue);
            into.Sub = new HudText("hud.race.rank", place, HudOrder().Count);
            into.Trend = hud.Trend(place);
        }

        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            var net = PartyModeNet.Instance;
            if (!local || !local.IsInWorld || !BaysReady(net) || net.Phase != Parking)
            {
                hudHoldBay = -1;
                return;
            }
            int bay = -1;
            for (int i = 0; i < bays.Count; i++)
                if (net.Cell(i) == Lit && net.ParkedCar(i) == 0 && Fit(local.transform, bays[i], out _, out _) == Fitting.Parked)
                {
                    bay = i;
                    break;
                }
            bool still = local.Car && local.Car.Velocity.magnitude < 0.8f;
            if (bay < 0 || !still)
            {
                hudHoldBay = -1;
                return;
            }
            if (bay != hudHoldBay)
            {
                hudHoldBay = bay;
                hudHoldSince = Time.time;
            }
            if (PlainHud) return; // the ring by the car
            var slot = HudSlot.Make(HudIcon.Parking, null, "hud.park.hold");
            slot.Cooldown = Mathf.Clamp01(1f - (Time.time - hudHoldSince) / Mathf.Max(0.1f, holdTime));
            into.Add(slot);
        }

        public override void FillHudSigns(NetworkPlayer local, List<HudSign> into)
        {
            if (local && hudHoldBay >= 0)
                into.Add(new HudSign { Icon = HudIcon.Parking, Own = true, Share = (Time.time - hudHoldSince) / Mathf.Max(0.1f, holdTime), Words = "hud.sign.park" });
        }

        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            var net = PartyModeNet.Instance;
            if (!local || !local.IsInWorld || !BaysReady(net) || net.Phase != Parking) return;
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < bays.Count; i++)
            {
                if (net.Cell(i) != Lit || net.ParkedCar(i) != 0) continue;
                float d = (bays[i].middle - local.transform.position).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = i;
                }
            }
            for (int i = 0; i < bays.Count; i++)
                if (net.Cell(i) == Lit && net.ParkedCar(i) == 0 && !(PlainHud && i == hudHoldBay))
                    into.Add(new HudArrow { Icon = HudIcon.Parking, Position = bays[i].middle, Team = -1, Primary = i == nearest, OnScreen = true });
        }

        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            var net = PartyModeNet.Instance;
            if (!local || !BaysReady(net)) return default;
            if (net.Phase == Break) return (new HudText("hud.park.countdown", Mathf.Ceil(net.PhaseRemaining)), new HudText("hud.park.countdown.sub"));
            if (net.Phase == Parking && local.IsInWorld && local.Car && local.Car.Velocity.magnitude < 2f)
                for (int i = 0; i < bays.Count; i++)
                    if (net.Cell(i) == Lit && Fit(local.transform, bays[i], out _, out _) == Fitting.Crooked)
                        return (default, new HudText("hud.park.align"));
            return default;
        }
    }
}
