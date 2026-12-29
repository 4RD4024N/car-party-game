using System.Collections.Generic;
using CarParty.Modes.Hud;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// The plain HUD's editor (docs/HUD_SIMPLIFY.md): modes still tell the HUD all they know, this says which of it is written.
    /// A line that a sign, an arrow, a gauge or the table already tells is never written; an instruction is written while it is new.
    /// Lines not named here: numbers and names always, the sentence under a big word while it is new.
    /// </summary>
    public static class HudSay
    {
        public enum When { Always, WhileNew, Never }

        const When New = When.WhileNew, Never = When.Never, Always = When.Always;

        // the plate's big value
        static readonly Dictionary<string, When> mains = new()
        {
            ["hud.elim.left"] = Never, // the row of cars
            ["hud.maze.find"] = Never,
            ["hud.curling.speed"] = Never, // the bar
        };

        // the line under it
        static readonly Dictionary<string, When> subs = new()
        {
            // the place: the big value or the table's own number
            ["hud.race.rank"] = Never, ["hud.race.gate"] = Never, ["hud.race.start"] = Never, ["hud.race.finishline"] = Never,
            ["hud.race.metresleft"] = Never, ["hud.stunt.next"] = Never,
            ["hud.sumo.knocks"] = Never, ["hud.derby.points"] = Never, ["hud.tron.trail"] = Never,
            // the badge, the vignette, the arcs
            ["hud.bomb.you"] = Never, ["hud.bomb.run"] = Never, ["hud.king.nearest"] = Never, ["hud.king.enemyking"] = Never, ["hud.lava.under"] = Never,
            // the floor and the number in the middle
            ["hud.number.safe"] = Never, ["hud.number.round"] = Never,
            ["hud.hill.you.in"] = Never, ["hud.hill.you.out"] = Never, ["hud.paint.rival"] = Never,
            ["hud.football.attack.blue"] = New, ["hud.football.attack.red"] = New,
            ["hud.ctf.role.attack"] = New, ["hud.ctf.role.recover"] = New, ["hud.ctf.yours.sub"] = New, ["hud.ctf.yours.wait"] = New,
            ["hud.cops.hunt"] = New, ["hud.cops.block"] = New, ["hud.cops.collect"] = New, ["hud.cops.stop"] = New, ["hud.cops.run"] = New,
            // the noise ring, the work gauge, the middle
            ["hud.night.quiet"] = Never, ["hud.night.loud"] = Never, ["hud.night.working"] = Never, ["hud.night.still"] = Never, ["hud.night.wait"] = Never,
            ["hud.traffic.rule"] = New, ["hud.traffic.wait"] = Never,
            ["hud.maze.exit.here"] = New, ["hud.maze.hint.exit.sub"] = Never, ["hud.maze.hint.way.sub"] = Never,
            ["hud.curling.release"] = New, ["hud.curling.curl"] = New, ["hud.bowling.lane"] = Never, ["hud.dyno.now"] = Never,
        };

        // bottom middle: a key that helps now stays, what to do is learnt
        static readonly Dictionary<string, When> hints = new()
        {
            ["hud.bomb.hint"] = New, ["hud.mine.retro"] = New, ["hud.mine.radar.hint"] = New, ["hud.valet.hint.guide"] = New,
            ["hud.curling.hint"] = New, ["hud.bowling.hint"] = New,
        };

        static readonly Dictionary<string, When> counters = new()
        {
            ["hud.derby.left"] = Never, ["hud.team.left.red"] = Never, ["hud.team.left.blue"] = Never, ["hud.bomb.count"] = Never, ["hud.maze.outcount"] = Never,
            ["hud.stunt.falls"] = Never, ["hud.mine.booms"] = Never, ["hud.park.free"] = Never, ["hud.curling.inhouse"] = Never,
            ["hud.team.share.red"] = Never, ["hud.team.share.blue"] = Never, // the floor's bar
            ["hud.king.red.free"] = Never, ["hud.king.blue.free"] = Never, ["hud.king.red.danger"] = New, ["hud.king.blue.danger"] = New, // the crown
        };

        static readonly Dictionary<string, When> chips = new()
        {
            ["hud.race.finallap"] = Never, ["hud.combat.catchup"] = Never, ["hud.stunt.saved"] = Never, ["hud.maze.hint.exit"] = Never, ["hud.maze.hint.way"] = Never,
            ["hud.derby.nose"] = Never, ["hud.derby.kit.chip"] = Never, ["hud.spleef.final"] = Never, ["hud.number.shuffle"] = Never, ["hud.lava.near"] = Never,
            ["hud.hill.ring.empty"] = Never, ["hud.hill.ring.yours"] = Never, ["hud.hill.ring.taken"] = Never, ["hud.hill.ring.contested"] = New, ["hud.paint.rain.chip"] = Never,
            ["hud.ctf.red.home"] = Never, ["hud.ctf.blue.home"] = Never, ["hud.cops.radar.on"] = New, ["hud.park.next"] = Never,
        };

        // a countdown that matters only at its end: shown from this many seconds
        static readonly Dictionary<string, float> chipsFrom = new() { ["hud.spleef.shrink"] = 5f, ["hud.lava.next"] = 5f, ["hud.cops.radar"] = 5f };

        // the big word in the middle; those named Always stay as long as they are true, the rest leave after a moment
        static readonly Dictionary<string, When> centers = new()
        {
            ["hud.race.finallap.big"] = Never, ["hud.race.wrongway"] = Never, ["hud.race.missed"] = New,
            ["hud.drift.banked"] = Never, ["hud.drift.lost"] = Never, // the combo plate
            ["hud.king.run"] = Never,
            ["hud.redlight.freeze"] = New, // the lamp and the frame
            ["hud.number.pick.1"] = Always, ["hud.number.pick.2"] = Always, ["hud.number.pick.3"] = Always, ["hud.number.pick.4"] = Always,
            ["hud.park.countdown"] = Always, ["hud.traffic.count"] = New, ["hud.combat.offcourse"] = Always,
            // do something now, or it costs: up until it is done
            ["hud.bomb.lastcall"] = Always, ["hud.tron.slow.big"] = New, ["hud.spleef.collapse.big"] = Always, ["hud.hill.moving"] = Always, ["hud.hill.closing"] = Always,
            ["hud.night.shroom"] = Always,
            // the eye by the car
            ["hud.night.still.big"] = New, ["hud.night.seen"] = New, ["hud.traffic.seen"] = New,
            // held still by the round: the screen says why
            ["hud.night.wait.big"] = Always, ["hud.traffic.wait.big"] = Always,
        };

        // the line under the big word: names and numbers stay, everything else is a sentence and shows while it is new
        static readonly Dictionary<string, When> centerSubs = new()
        {
            ["hud.race.wrongway.sub"] = Never, ["hud.race.missed.sub"] = Never, ["hud.king.run.sub"] = Never,
            ["hud.combat.emp.sub"] = Always, ["hud.combat.offcourse.sub"] = Always, ["hud.race.closing.sub"] = Always,
            ["hud.football.goal.by"] = Always, ["hud.ctf.capture.by"] = Always, ["hud.team.red"] = Always, ["hud.team.blue"] = Always,
            ["hud.derby.points"] = Always, ["hud.bowling.bonus"] = Always, ["hud.park.align"] = Always, ["hud.valet.align"] = Always,
            ["hud.curling.out.sub"] = Always, ["hud.curling.shot"] = Always, ["hud.curling.house.rank"] = Always, ["hud.curling.guard.sub"] = Always,
            ["hud.curling.endwin"] = Always, ["hud.curling.endnone"] = Always,
            ["hud.number.go"] = Always, ["hud.tron.slow.sub"] = New, ["hud.traffic.tooslow"] = New, ["hud.traffic.samespot"] = New,
        };

        /// <summary>Every key named above; a test keeps them in step with the language tables.</summary>
        public static IEnumerable<string> Keys
        {
            get
            {
                foreach (var table in new[] { mains, subs, hints, counters, chips, centers, centerSubs })
                    foreach (string key in table.Keys) yield return key;
                foreach (string key in chipsFrom.Keys) yield return key;
            }
        }

        public static HudText Main(HudText text) => Pass(mains, text);

        public static HudText Sub(HudText text) => Pass(subs, text);

        public static HudText Hint(HudText text) => Pass(hints, text);

        public static bool Shows(in HudCounter counter) => Allowed(counters, counter.Key, Always);

        public static bool Shows(in HudChip chip) =>
            !(chipsFrom.TryGetValue(chip.Key, out float from) && chip.Seconds > from) && Allowed(chips, chip.Key, Always);

        public static HudText Center(HudText text) => Pass(centers, text);

        public static HudText CenterSub(HudText text) => !text.IsEmpty && Allowed(centerSubs, text.Key, New) ? text : default;

        /// <summary>It stays in the middle for as long as the mode says it.</summary>
        public static bool Stays(in HudText main, in HudText sub) =>
            centers.TryGetValue(main.Key ?? string.Empty, out var a) && a == Always || main.IsEmpty && centerSubs.TryGetValue(sub.Key ?? string.Empty, out var b) && b == Always;

        static HudText Pass(Dictionary<string, When> table, HudText text) => !text.IsEmpty && Allowed(table, text.Key, Always) ? text : default;

        static bool Allowed(Dictionary<string, When> table, string key, When otherwise)
        {
            var when = table.TryGetValue(key ?? string.Empty, out var named) ? named : otherwise;
            return when == Always || when == New && HudTeach.Words(key);
        }
    }
}
