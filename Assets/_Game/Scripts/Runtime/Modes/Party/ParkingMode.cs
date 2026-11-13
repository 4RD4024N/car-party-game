using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The parking master: a big car park, rows of bays, parked cars and pillars. Every turn a few free bays light up -
    /// about one for every two players - and everyone races to park in one: in the bay, straight, stopped for a moment.
    /// The first car to do it takes the bay and its points; a neat job (straight and centred) earns one more, parking in
    /// backwards one more again. A bay taken is lost to the rest, so the others shove, steal or race for the next one.
    /// After a short break new bays light up; the most points at the end of the round wins.
    /// <para>
    /// The host replicates parked-car appearances and the targets (cells: 0 inactive, 1 available,
    /// 2 + the slot of the player that took it). Each machine builds the same stationary obstacles locally.
    /// </para>
    /// </summary>
    public class ParkingMode : GameMode
    {
        [Header("Car park")]
        [SerializeField] Vector3 center = new(-1200f, 300f, 2400f);

        [SerializeField] ParkingHallView hall;

        [Tooltip("Always this map (its scene's name, e.g. Map_Park_Cinema), to try one out; empty: another each time.")]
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
            public bool blocked; // a parked car stands in it for good
        }

        readonly List<Bay> bays = new();
        readonly List<Pose> starts = new();
        Transform root;
        ParkExpoRig expo; // the motor show's turning bays (null on other maps)
        readonly List<Material> paint = new();

        // Host
        readonly PartyMotion motion = new();
        readonly Dictionary<NetworkPlayer, (int bay, float since)> holding = new();
        readonly HashSet<NetworkPlayer> parkedThisTurn = new();
        // Bots that ended up crooked in their bay, backing out onto the aisle to try again (and which bay).
        readonly Dictionary<NetworkPlayer, int> backingOut = new();
        int turn;
        float phaseEnds;
        bool playing;

        // Every machine: the bays' marks as shown.
        readonly Dictionary<int, (GameObject marks, Material material, byte shown)> shownBays = new();
        readonly Dictionary<int, (GameObject car, Material material, byte appearance)> parkedCars = new();

        // ================= The maps =================

        // Each map scene's name on screen (an unknown scene: no name). The editor's upkeep lists them (PrototypeBuilder.ParkMaps).
        static readonly Dictionary<string, string> MapNames = new()
        {
            { "Map_Parking", "AVM Otoparkı" },
            { "Map_Park_Cinema", "Açık Hava Sineması" },
            { "Map_Park_03", "Oto Galeri Fuarı" },
            { "Map_Park_Stop", "Otoyol Dinlenme Tesisi" },
        };

        /// <summary>This round's map's name (empty for an unknown one).</summary>
        public string MapName => MapNames.TryGetValue(MapScene ?? string.Empty, out var name) ? name : string.Empty;

        string MapPrefix => string.IsNullOrEmpty(MapName) ? string.Empty : MapName + ": ";
        string MapTag => string.IsNullOrEmpty(MapName) ? string.Empty : MapName + "   ·   ";

        /// <summary>Host, before a round: the map set in <see cref="onlyMap"/>, or another than last time.</summary>
        public override int PickMapChoice()
        {
            if (!string.IsNullOrEmpty(onlyMap))
                for (int i = 0; i < MapSceneCount; i++)
                    if (MapSceneAt(i) == onlyMap) return i;
            return base.PickMapChoice();
        }

        /// <summary>Host, for bots: round the starts as any mode's, and always over every bay (the big open lots reach far from their starts).</summary>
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

        public override string DisplayName => "PARK USTASI";
        public override string Instructions => MapPrefix +
            "Yanan park yerine ilk sen park et! Düz ve ortada duran +1, geri geri park eden +1 puan alır. Kapılan yer kaybedilir."
            + (expo ? " Dönen tablaya park eden +1 daha alır." : string.Empty);
        public override bool IsRoundOver => TimeRemaining <= 0f;

        // A player's ModeValue is its parking points this round (see Tick).
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p && p.ModeValue > 0))
                yield return ("Usta Vale", "puan", p, p.ModeValue);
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

        // ================= The car park (every machine) =================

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
            expo = hall.GetComponent<ParkExpoRig>();
            MoveBays();
        }

        // Bays on a turntable move: their middle and direction, this moment.
        void MoveBays()
        {
            if (!expo) return;
            for (int i = 0; i < bays.Count; i++)
                if (expo.TryPose(i, out var middle, out var into))
                {
                    var bay = bays[i];
                    bay.middle = middle; bay.into = into; bay.right = new Vector3(into.z, 0f, -into.x);
                    bays[i] = bay;
                }
        }

        public override void PrepareRound() => BindMall();

        void BuildCarPark()
        {
            root = ArenaKit.Root("ParkingLot");
            var random = new System.Random(4321);
            var flat = new FlatMarks();
            ArenaKit.Box(root, "Floor", center + Vector3.down * 0.5f, new Vector3(Half * 2f + 4f, 1f, Half * 2f + 4f), Concrete, art: "ParkFloor");

            // Back-to-back double rows across the park, a row along each side wall.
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

            // Parked cars in about a third of the bays: they never light up, they are in the way.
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

            // A barrier all round, booths in the corners, lamps down the aisles.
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

            // Starts: down the middle of the two wide aisles, facing along them.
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
            // The two side lines and a wheel stop at the back.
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

        void ClearParkedCars()
        {
            foreach (var item in parkedCars.Values)
            {
                if (item.car) { item.car.SetActive(false); Destroy(item.car); }
                if (item.material) Destroy(item.material);
            }
            parkedCars.Clear();
        }

        // Reconstruct the host's static obstacles from the replicated bay/appearance list.
        void SyncParkedCars(PartyModeNet net, bool mine)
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
                if (appearance == 0 || !library || library.Count == 0) continue;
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

        // Every machine: the lit bays glow green, a taken one in its car's colour, with a beam over a lit one.
        void Update()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            BindMall();
            if (!root)
            {
                foreach (var shown in shownBays.Values) if (shown.material) Destroy(shown.material);
                shownBays.Clear();
                ClearParkedCars(); // the map went with its cars: the next one has other bays
                return;
            }
            MoveBays();
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd
                        && net.CellCount == bays.Count;
            SyncParkedCars(net, mine);
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 6f);
            for (int i = 0; i < bays.Count; i++)
            {
                byte cell = mine ? net.Cell(i) : (byte)0;
                // A client can receive target and obstacle updates separately; never show a car's bay as available.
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
                    if (expo) expo.Attach(i, shown.marks.transform);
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
            // The side bars run past the corners, the end bar between them: no two bars share a top.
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

        // ================= Round (host) =================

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
            if (net)
            {
                net.ResetCells(bays.Count);
                net.ResetParkedCars(hall ? bays.Count : 0);
                for (int i = 0; i < bays.Count; i++) net.SetCell(i, 0);
                PopulateParkedCars(net);
            }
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
            // About one bay for every two cars, spread over the park.
            int count = Mathf.Max(1, (Players.Count(p => p) + 1) / 2);
            // Not one a car already stands in (one left there last turn would take it for nothing).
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

        void PopulateParkedCars(PartyModeNet net)
        {
            if (!hall || net.ParkedCarCount != bays.Count || !Library) return;
            // The layout is chosen once before the countdown; leave player spawn areas clear.
            for (int i = 0; i < bays.Count; i++)
            {
                // Nor on a turntable: it stays free to park on.
                if (NearPlayer(bays[i], 7f) || (expo && expo.IsTurntable(i))) continue;
                net.SetParkedCar(i, Random.value < .28f ? (byte)Random.Range(1, 256) : (byte)0);
            }
            SyncParkedCars(net, true);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            // Out of the car park (through a seam, over a parapet) and falling: back to its start.
            if (Players != null)
                foreach (var p in Players)
                    if (p && p.IsInWorld && Fell(p, center.y - 10f)) PlaceAtSpawn(p);
            var net = PartyModeNet.Instance;
            if (!playing || !net || net.CellCount != bays.Count) return;
            float now = Time.time;
            motion.Sample(Players);
            MoveBays();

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
                if (bay < 0 || motion.Speed(p) > 0.8f + (expo ? expo.CarrySpeed(bay, p.transform.position) : 0f))
                {
                    holding.Remove(p);
                    continue;
                }
                if (!holding.TryGetValue(p, out var hold) || hold.bay != bay) holding[p] = hold = (bay, now);
                if (now - hold.since < holdTime) continue;
                // Taken.
                net.SetCell(bay, (byte)Mathf.Min(255, TakenBase + p.Slot));
                parkedThisTurn.Add(p);
                holding.Remove(p);
                p.SetModeValue(p.ModeValue + Points + (neat ? 1 : 0) + (backwards ? 1 : 0) + (expo && expo.IsTurntable(bay) ? 1 : 0));
                p.PlayHitEverywhere(p.transform.position + Vector3.up, 2f);
            }
        }

        /// <summary>The lit bay this car stands in, inside its lines and straight (-1 none).</summary>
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

        /// <summary>
        /// How a car stands in a bay: outside it; in it but not inside its lines or not straight; or parked (inside its
        /// lines, straight either way round) - <paramref name="neat"/> when centred and dead straight too.
        /// </summary>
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

        // Host: a car stands in the bay now.
        bool Occupied(Bay bay)
        {
            foreach (var p in Players)
                if (p && p.IsInWorld && Fit(p.transform, bay, out _, out _) != Fitting.Outside) return true;
            return false;
        }

        bool NearPlayer(Bay bay, float distance)
        {
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                Vector3 delta = p.transform.position - bay.middle;
                delta.y = 0f;
                if (delta.sqrMagnitude < distance * distance) return true;
            }
            return false;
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

        // The places behind the winner: the parking points.
        public override float Placing(NetworkPlayer player) => player ? player.ModeValue : 0f;

        // The bay each bot is going for, so two don't race for the same one.
        readonly Dictionary<NetworkPlayer, int> botClaims = new();

        // Bots: to the nearest lit bay, in from the aisle in front of it, and stop in it. Parked, the bold ones block the
        // mouth of the bay a rival is going for; one sitting crooked in theirs gets shoved out.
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
            // The lit bay it can get to first: near, and not one another car is a lot closer to.
            int best = -1;
            float bestCost = float.MaxValue;
            for (int i = 0; i < bays.Count; i++)
            {
                if (net.Cell(i) != Lit) continue;
                float d = Vector3.Distance(position, bays[i].middle);
                float rival = Players.Where(p => p && p != bot && p.IsInWorld && !parkedThisTurn.Contains(p))
                    .Select(p => Vector3.Distance(p.transform.position, bays[i].middle)).DefaultIfEmpty(float.MaxValue).Min();
                float cost = d + (rival < d - 6f ? 40f : 0f);
                // Another bot already on its way there and nearer: someone else's.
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
            // A rival sitting crooked in it, close by: the bold ones shove it out (slowly, nose first).
            if (Aggression(bot) > 0.6f)
            {
                var squatter = Players.FirstOrDefault(p => p && p != bot && p.IsInWorld && !parkedThisTurn.Contains(p)
                    && Fit(p.transform, bay, out _, out _) == Fitting.Crooked && Vector3.Distance(p.transform.position, position) < 12f);
                if (squatter) return BotGoal.DriveTo(squatter.transform.position, 9f);
            }
            Vector3 rel = position - bay.middle;
            rel.y = 0f;
            float outward = Vector3.Dot(rel, -bay.into); // out of the bay's middle, toward the aisle in front of it
            float lateral = Vector3.Dot(rel, bay.right);
            Vector3 forward = bot.transform.forward;
            forward.y = 0f;
            float heading = Vector3.Angle(forward, bay.into); // 0: nose in
            float speed = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            Vector3 aisle = bay.middle - bay.into * 8f;
            // Its middle, stopped on exactly (a precise goal: BotDriver eases in all the way, not a car's length short).
            Vector3 stop = bay.middle;

            // Crooked in the bay: back out onto the aisle, then line up again.
            if (backingOut.TryGetValue(bot, out int backing) && backing != best) backingOut.Remove(bot);
            if (backingOut.ContainsKey(bot))
            {
                if (outward < 6f) return BotGoal.DriveTo(aisle, 4f);
                backingOut.Remove(bot);
            }
            var fit = Fit(bot.transform, bay, out _, out _);
            if (fit == Fitting.Crooked && speed < 1f)
            {
                // Stopped short of the middle but straight: a creep further in does it. Askew: out and in again.
                if ((heading < 15f || heading > 165f) && Mathf.Abs(lateral) <= 0.75f) return BotGoal.DriveTo(stop, 0f).Precisely();
                backingOut[bot] = best;
                return BotGoal.DriveTo(aisle, 4f);
            }
            // In the bay's mouth, about straight: on in, to stop at its middle.
            if (fit != Fitting.Outside && heading < 30f) return BotGoal.DriveTo(stop, 0f).Precisely();
            // In front of it, near its line: onto the line a few metres on and along it into the bay, slowing - it
            // comes in straight rather than swinging in from the side.
            if (outward > 2.5f && Mathf.Abs(lateral) < 2.4f && heading < 110f)
            {
                float aimOut = Mathf.Max(-1.5f, outward - 5f);
                return BotGoal.DriveTo(bay.middle - bay.into * aimOut, Mathf.Clamp(outward * 0.7f, 3f, 7f)).AvoidingCars();
            }
            // On the way to the bay's aisle: quick while far, slowing as it nears (no crawling across the car park).
            float toAisle = Vector3.Distance(position, aisle);
            return BotGoal.DriveTo(aisle, Mathf.Clamp(toAisle * 0.45f, 7f, 22f), boost: toAisle > 40f).AvoidingCars();
        }

        // Parked already: to the mouth of the lit bay the nearest rival (still looking) is closest to, and wait there.
        BotGoal BlockARival(NetworkPlayer bot, PartyModeNet net, Vector3 position)
        {
            int target = -1;
            float best = 40f; // further off, it would not get there in time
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

        // ================= The HUD as data (every machine, replicated state only; task M-08) =================
        // Each car's points are its ModeValue; the bays (lit, or taken by a slot) are the party net's cells and the turn
        // its phase. A bay the local car takes is scored here again from how it stands in it (the same Fit the host
        // judged by), for the popups: +3 PARK, +1 DÜZ, +1 GERİ GERİ, +1 TABLA.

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
                    // Taken by this car: what it earned, part by part.
                    Fit(local.transform, bays[i], out bool neat, out bool backwards);
                    HudEvents.Raise(HudEvent.Center(new HudText("hud.park.parked")));
                    HudEvents.Raise(HudEvent.Popup(new HudText("hud.park.gain.park", Points), HudTone.Gain));
                    if (neat) HudEvents.Raise(HudEvent.Popup(new HudText("hud.park.gain.neat"), HudTone.Gain));
                    if (backwards) HudEvents.Raise(HudEvent.Popup(new HudText("hud.park.gain.back"), HudTone.Gain));
                    if (expo && expo.IsTurntable(i)) HudEvents.Raise(HudEvent.Popup(new HudText("hud.park.gain.table"), HudTone.Gain));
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

        // Standing still in a lit bay, inside its lines: the hold running up to the bay being taken (holdTime).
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
            bool still = local.Car && local.Car.Velocity.magnitude < 0.8f + (expo && bay >= 0 ? expo.CarrySpeed(bay, local.transform.position) : 0f);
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
            var slot = HudSlot.Make(HudIcon.Parking, null, "hud.park.hold");
            slot.Cooldown = Mathf.Clamp01(1f - (Time.time - hudHoldSince) / Mathf.Max(0.1f, holdTime));
            into.Add(slot);
        }

        // The lit bays still free, the nearest the one that matters.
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
                if (net.Cell(i) == Lit && net.ParkedCar(i) == 0)
                    into.Add(new HudArrow { Icon = HudIcon.Parking, Position = bays[i].middle, Team = -1, Primary = i == nearest, OnScreen = true });
        }

        // The break's countdown to the next bays; in a lit bay but askew, one word for why it is not taken yet.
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
