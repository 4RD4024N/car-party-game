using System.Collections.Generic;
using System.Linq;
using System.Text;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Modes
{
    /// <summary>
    /// A dyno run as a quick-time event. Every car sits on its own rollers; keys to press come up one after another
    /// on the screen, each a little quicker than the last. The right key in time raises the car's dyno power (with a
    /// growing streak bonus); the wrong one, or none in time, costs one of three tries. Three misses and your run is
    /// over. Most power when every run is over (or time is up) takes the round.
    /// The keys are read on each player's own machine, which reports its power and misses to the host (the host
    /// trusts it, like the touches of the ball); bots are played by the host.
    /// </summary>
    public class DynoMode : GameMode
    {
        [Header("Dyno hall")]
        [SerializeField] Vector3 center = new(0f, 300f, 400f);
        [SerializeField] float bayWidth = 7f;

        [Header("Rules")]
        [SerializeField] int lives = 3;
        [Tooltip("Seconds for the first key; each right key leaves a little less.")]
        [SerializeField] float firstWindow = 1.6f;
        [SerializeField] float fastestWindow = 0.42f;
        [Tooltip("Each right key multiplies the time for the next by this.")]
        [SerializeField] float speedUp = 0.955f;
        [SerializeField] int powerPerKey = 12;

        /// <summary>The keys, as shown, and the key that answers each (arrows answer the W A S D ones too).</summary>
        static readonly string[] KeyNames = { "W", "A", "S", "D", "J", "K", "L" };
        static readonly Key[][] KeyAnswers =
        {
            new[] { Key.W, Key.UpArrow }, new[] { Key.A, Key.LeftArrow }, new[] { Key.S, Key.DownArrow },
            new[] { Key.D, Key.RightArrow }, new[] { Key.J }, new[] { Key.K }, new[] { Key.L },
        };
        static readonly Key[] AllKeys = KeyAnswers.SelectMany(k => k).ToArray();

        // ---- Host ----
        class Run
        {
            public int power;
            public int misses;
            public bool done;
            // Bots only:
            public float window, nextAt;
            public int streak;
        }
        readonly Dictionary<NetworkPlayer, Run> runs = new();
        bool playing;

        // ---- Local run (this machine's player) ----
        readonly List<int> queue = new();
        System.Random localRandom;
        float localWindow, localDeadline;
        int localPower, localMisses, localStreak;
        bool localActive, localStarted, localDone;
        float flashGood, flashBad;
        GameState lastState = GameState.Lobby;

        // ---- Hall ----
        Transform root;
        readonly List<Transform> rollers = new();
        readonly Dictionary<ulong, int> shownPower = new();
        readonly Dictionary<ulong, float> rollerSpin = new();

        public override string DisplayName => "DYNO";
        public override string Instructions => "Ekrandaki tuşlara sırayla bas! Doğru tuş gücü artırır, 3 hatada biter.";
        public override bool IsRoundOver => TimeRemaining <= 0f || (playing && runs.Count > 0 && runs.Values.All(r => r.done));

        public override string Status
        {
            get
            {
                var leader = runs.Where(r => r.Key).OrderByDescending(r => r.Value.power).FirstOrDefault();
                string lead = leader.Key ? $"Lider: {leader.Key.DisplayName} {leader.Value.power} HP" : "Lider yok";
                return $"{lead}   ·   Devam eden: {runs.Values.Count(r => !r.done)}   ·   {Seconds(TimeRemaining)} sn";
            }
        }

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildHall();

        protected override void ClearMap()
        {
            if (root) Destroy(root.gameObject);
            root = null;
            rollers.Clear();
        }

        // ================= Hall (every machine) =================

        void BuildHall()
        {
            root = ArenaKit.Root("DynoHall");
            float width = bayWidth * 8f + 6f;
            ArenaKit.Box(root, "Floor", center - Vector3.up * 0.5f, new Vector3(width, 1f, 30f), new Color(0.28f, 0.29f, 0.32f), art: "DynoFloor");
            ArenaKit.Box(root, "BackWall", center + new Vector3(0f, 5f, 12f), new Vector3(width, 10f, 1f), new Color(0.16f, 0.17f, 0.2f), art: "DynoWall");
            // On top of the wall, clear of the DYNO sign on it.
            ArenaKit.Box(root, "Screen", center + new Vector3(0f, 12.1f, 11.6f), new Vector3(width * 0.8f, 4f, 0.2f), new Color(0.1f, 0.6f, 0.95f),
                collider: false, art: "DynoScreen");
            for (int bay = 0; bay < 8; bay++)
            {
                Vector3 c = BayCenter(bay);
                ArenaKit.Box(root, "Bay", c + Vector3.up * 0.01f, new Vector3(bayWidth - 1.2f, 0.02f, 7f), new Color(0.95f, 0.75f, 0.1f),
                    collider: false, art: "DynoBay");
                // Rollers under both axles (visual; the car stands on the floor).
                for (int axle = -1; axle <= 1; axle += 2)
                {
                    var roller = ArenaKit.Cylinder(root, "Roller", c + new Vector3(0f, 0.12f, axle * 1.25f), 0.5f, 2.4f, new Color(0.7f, 0.72f, 0.75f),
                        art: "DynoRoller");
                    roller.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                    rollers.Add(roller.transform);
                }
                // Side posts between the bays.
                ArenaKit.Box(root, "Post", c + new Vector3(bayWidth * 0.5f, 1f, 0f), new Vector3(0.3f, 2f, 6f), new Color(0.35f, 0.36f, 0.4f), art: "DynoPost");
            }
        }

        Vector3 BayCenter(int bay) => center + Vector3.right * ((bay - 3.5f) * bayWidth);

        void Update()
        {
            var gm = GameManager.Instance;
            bool mine = gm && gm.IsSpawned && gm.Mode == this;
            UpdateRollers(mine);
            var state = mine ? gm.State : GameState.Lobby;
            if (state != lastState)
            {
                // A new run with every round of this mode (its countdown, or straight into play for a late look).
                if (state == GameState.Countdown || (state == GameState.Playing && lastState != GameState.Countdown)) ResetLocal();
                if (state is not (GameState.Countdown or GameState.Playing)) localActive = false;
                lastState = state;
            }
            if (state == GameState.Playing && localActive) PlayLocal();
        }

        void UpdateRollers(bool mine)
        {
            // The hall is up only while the dyno is played on (BuildMap): no rollers to turn otherwise.
            if (rollers.Count < 16) return;
            for (int bay = 0; bay < 8; bay++)
            {
                var player = mine ? NetworkPlayer.All.FirstOrDefault(p => p && BayOf(p) == bay) : null;
                float spin = 0f;
                if (player)
                {
                    ulong id = player.NetworkObjectId;
                    int power = player.ModeValue;
                    int last = shownPower.GetValueOrDefault(id, power);
                    if (power > last) rollerSpin[id] = 1f;
                    shownPower[id] = power;
                    spin = rollerSpin.GetValueOrDefault(id);
                    rollerSpin[id] = Mathf.MoveTowards(spin, 0.15f, Time.deltaTime * 0.8f);
                }
                for (int axle = 0; axle < 2; axle++)
                {
                    var roller = rollers[bay * 2 + axle];
                    roller.Rotate(Vector3.up, spin * 1400f * Time.deltaTime, Space.Self);
                }
            }
        }

        int BayOf(NetworkPlayer player)
        {
            var ordered = NetworkPlayer.All;
            for (int i = 0; i < ordered.Count; i++) if (ordered[i] == player) return i % 8;
            return 0;
        }

        // ================= The local run =================

        void ResetLocal()
        {
            var local = NetworkPlayer.Local;
            localActive = local;
            if (!local) return;
            localRandom = new System.Random(System.Environment.TickCount ^ (int)local.NetworkObjectId);
            queue.Clear();
            for (int i = 0; i < 4; i++) queue.Add(localRandom.Next(KeyNames.Length));
            localWindow = firstWindow;
            localPower = localMisses = localStreak = 0;
            localStarted = localDone = false;
        }

        void PlayLocal()
        {
            var local = NetworkPlayer.Local;
            if (!local || localDone || CarInput.Blocked) return;
            if (!localStarted)
            {
                // The first key's clock starts with the round, not the countdown.
                localStarted = true;
                localDeadline = Time.time + localWindow;
            }

            int pressed = PressedKey();
            if (pressed >= 0)
            {
                if (pressed == queue[0]) Hit();
                else Miss();
            }
            else if (Time.time > localDeadline)
            {
                Miss();
            }
        }

        static int PressedKey()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return -1;
            for (int i = 0; i < KeyAnswers.Length; i++)
                foreach (var key in KeyAnswers[i])
                    if (keyboard[key].wasPressedThisFrame) return i;
            return -1;
        }

        void Hit()
        {
            localStreak++;
            localPower += powerPerKey + Mathf.Min(localStreak, 20) * 2;
            flashGood = Time.time;
            CameraShake.Add(0.08f);
            SoundBank.Play2D(SoundBank.Beep, 0.35f);
            Next();
            localWindow = Mathf.Max(fastestWindow, localWindow * speedUp);
            localDeadline = Time.time + localWindow;
            NetworkPlayer.Local.ReportToMode(localPower, localMisses);
        }

        void Miss()
        {
            localStreak = 0;
            localMisses++;
            flashBad = Time.time;
            CameraShake.Add(0.25f);
            Next();
            if (localMisses >= lives) localDone = true;
            localDeadline = Time.time + localWindow;
            NetworkPlayer.Local.ReportToMode(localPower, localMisses);
        }

        void Next()
        {
            queue.RemoveAt(0);
            queue.Add(localRandom.Next(KeyNames.Length));
        }

        public override (string main, string sub) CenterText(NetworkPlayer local)
        {
            if (!localActive) return base.CenterText(local);
            string hearts = new string('♥', Mathf.Max(0, lives - localMisses)) + new string('♡', Mathf.Min(lives, localMisses));
            if (localDone) return ($"{localPower} HP", $"Koşun bitti!   {hearts}");

            bool good = Time.time - flashGood < 0.15f, bad = Time.time - flashBad < 0.3f;
            string colour = bad ? "#FF4A3D" : good ? "#5CFF7A" : "#FFFFFF";
            var text = new StringBuilder();
            text.Append($"<size=150%><color={colour}>[ {KeyNames[queue[0]]} ]</color></size>");
            for (int i = 1; i < queue.Count; i++) text.Append($"  <color=#8A8F99>{KeyNames[queue[i]]}</color>");

            float left = Mathf.Clamp01((localDeadline - Time.time) / Mathf.Max(0.05f, localWindow));
            int bars = Mathf.RoundToInt(left * 12f);
            string timer = new string('█', bars) + new string('░', 12 - bars);
            return (text.ToString(), $"{localPower} HP   ·   {hearts}   ·   Seri x{localStreak}\n{timer}");
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            int index = 0;
            var all = NetworkPlayer.All;
            for (int i = 0; i < all.Count; i++) if (all[i].Slot == slot) index = i;
            Vector3 position = BayCenter(index % 8) + Vector3.up * 0.6f;
            return new Pose(position, Quaternion.LookRotation(Vector3.forward));
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            runs.Clear();
            playing = false;
            foreach (var p in players)
            {
                runs[p] = new Run { window = firstWindow };
                p.SetModeValue(0);
            }
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            // On the rollers: nobody drives off (the keys are read apart from the car's controls).
            foreach (var p in Players) if (p) p.SetInputEnabled(false);
            float now = Time.time;
            foreach (var run in runs.Values) run.nextAt = now + firstWindow * 0.8f;
        }

        public override void OnPlayerReport(NetworkPlayer player, int power, int misses)
        {
            if (!playing || !runs.TryGetValue(player, out var run) || run.done || player.IsBot) return;
            // Believed, within reason: power only goes up, and not faster than the keys allow.
            run.power = Mathf.Clamp(power, run.power, run.power + 200);
            run.misses = Mathf.Clamp(misses, run.misses, lives);
            run.done = run.misses >= lives;
            player.SetModeValue(run.power);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            if (!playing) return;
            float now = Time.time;
            // Bots: each key right or wrong by a chance that drops as the keys come quicker.
            foreach (var pair in runs)
            {
                var bot = pair.Key;
                var run = pair.Value;
                if (!bot || !bot.IsBot || run.done || now < run.nextAt) continue;
                float chance = Mathf.Lerp(0.6f, 0.97f, Mathf.InverseLerp(fastestWindow, firstWindow, run.window));
                if (Random.value < chance)
                {
                    run.streak++;
                    run.power += powerPerKey + Mathf.Min(run.streak, 20) * 2;
                    run.window = Mathf.Max(fastestWindow, run.window * speedUp);
                }
                else
                {
                    run.streak = 0;
                    run.misses++;
                    run.done = run.misses >= lives;
                }
                run.nextAt = now + run.window * Random.Range(0.45f, 0.9f);
                bot.SetModeValue(run.power);
            }
        }

        public override void OnPlayerLeft(NetworkPlayer player) => runs.Remove(player);

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            int best = runs.Count > 0 ? runs.Values.Max(r => r.power) : 0;
            if (best <= 0) return new List<NetworkPlayer>();
            return runs.Where(r => r.Key && r.Value.power == best).Select(r => r.Key).ToList();
        }

        public override string DescribeForPlayer(NetworkPlayer player) => $"Dyno gücün: {player.ModeValue} HP";
    }
}
