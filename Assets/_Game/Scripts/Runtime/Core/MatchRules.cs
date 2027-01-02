using System;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Core
{
    /// <summary>The host's game settings (see GameManager.Rules). 0 in a field means the game's own or automatic.</summary>
    [Serializable]
    public struct MatchRules : INetworkSerializable, IEquatable<MatchRules>
    {
        /// <summary>Cops in cops and robbers (0: by the table in <see cref="Modes.CopsRules.Cops(int)"/>; always more of them than robbers).</summary>
        public byte Cops;
        /// <summary>Kırmızı's players in football (0: half, rounded up).</summary>
        public byte FootballRed;
        /// <summary>Kırmızı's players in capture the flag (0: half, rounded up).</summary>
        public byte FlagRed;
        /// <summary>Sumo in two teams (the last team standing scores) instead of everyone for themselves.</summary>
        public bool SumoTeams;
        /// <summary>Kırmızı's players in team sumo (0: half, rounded up).</summary>
        public byte SumoRed;
        /// <summary>The boost's push in percent of the car's own (0: 100).</summary>
        public byte BoostPower;
        /// <summary>Seconds an emptied boost tank waits before it fills again, plus one (0: the default wait).</summary>
        public byte BoostDelay;
        /// <summary>How fast the boost tank fills (see <see cref="BoostRefillSpeed"/>; 0: medium).</summary>
        public byte BoostRefill;
        /// <summary>Hunters in the night hunt (0: one for every four players, at least one).</summary>
        public byte Creatures;
        /// <summary>Seconds an exhaust stays shut at most (0: <see cref="DefaultMuffleSeconds"/>).</summary>
        public byte MuffleSeconds;
        /// <summary>Seconds an empty exhaust tank takes to fill again (0: <see cref="DefaultMuffleRefill"/>).</summary>
        public byte MuffleRefill;
        /// <summary>Police in the traffic hunt (0: one for every three players, at least one).</summary>
        public byte Chasers;
        /// <summary>How busy the traffic hunt's streets are (see <see cref="TrafficLevel"/>; 0: medium).</summary>
        public byte Traffic;

        /// <summary>Kırmızı's players in the king's car (0: half, rounded up).</summary>
        public byte KingRed;

        /// <summary>How well the bots drive and how quick they react (see <see cref="BotDifficulty"/>; 0: normal).</summary>
        public byte BotLevel;
        /// <summary>Match points a player needs to win the match (0: the game's own, see <see cref="PointsValue"/>).</summary>
        public byte Points;
        /// <summary>Every round's clock, in percent of the mode's own (0: 100).</summary>
        public byte RoundTime;
        /// <summary>Goals that win a football round (0: the mode's own).</summary>
        public byte Goals;
        /// <summary>Paint the floor in two teams instead of everyone for themselves; Kırmızı's size (0: half, rounded up).</summary>
        public bool PaintTeams;
        public byte PaintRed;
        /// <summary>Demolition derby in two teams (a team-mate is not hurt); Kırmızı's size (0: half, rounded up).</summary>
        public bool DerbyTeams;
        public byte DerbyRed;
        /// <summary>The crown hill in two teams (the ring is held by a team alone in it); Kırmızı's size (0: half).</summary>
        public bool HillTeams;
        public byte HillRed;
        /// <summary>A twist on the rounds (see <see cref="MutatorChance"/>; 0: none).</summary>
        public byte Mutators;
        /// <summary>No <see cref="CatchUp"/>: kept as what is switched off, so the default and rooms saved before have it on.</summary>
        public bool NoCatchUp;
        /// <summary>The ones two round wins' points or more behind the leader get a stronger boost that fills faster; in a race a leader far ahead
        /// loses top speed and a car left behind gains some (RaceCatchUp).</summary>
        public bool CatchUp
        {
            readonly get => !NoCatchUp;
            set => NoCatchUp = !value;
        }
        /// <summary>No final round when several reach the target alone at once: they all win, as before.</summary>
        public bool NoFinal;
        /// <summary>The eliminated do not fly drones over the round (see <see cref="Modes.ChaosKind"/>).</summary>
        public bool NoChaos;
        /// <summary>What is voted on between rounds (see <see cref="RoundVoteRule"/>; 0: modes and the last place's twist).</summary>
        public byte VoteRule;
        /// <summary>Laps of a race round (0: the mode's own; see <see cref="MinLaps"/>..<see cref="MaxLaps"/>).</summary>
        public byte RaceLaps;
        /// <summary>Laps of a combat race round (0: the mode's own).</summary>
        public byte CombatLaps;
        /// <summary>How cars come apart in a hit (see <see cref="WreckLevel"/>; 0: dents, falling panels and wheels).</summary>
        public byte Wreck;
        /// <summary>How far beside a race gate a car may come by and still have it counted (see <see cref="GateReach"/>; 0: the mode's own), race and combat race.</summary>
        public byte RaceGate, CombatGate;

        public const int MinLaps = 1, MaxLaps = 5;

        /// <summary>The distances the host picks from (m beside the gate's opening); 0: only through the gate itself.</summary>
        public static readonly int[] GateReaches = { 0, 3, 6, 10, 14, 18, 25, 35, 50 };
        /// <summary>Metres beside a gate that still count, for a <see cref="RaceGate"/> or <see cref="CombatGate"/>.</summary>
        public static int GateReach(byte setting, int standard) => setting == 0 ? standard : Mathf.Clamp(setting - 1, 0, GateReaches[^1]);
        public static byte GateSetting(int metres) => (byte)(Mathf.Clamp(metres, 0, GateReaches[^1]) + 1);
        /// <summary>The next distance up or down from <paramref name="metres"/>.</summary>
        public static int NextGateReach(int metres, int step)
        {
            int at = 0;
            for (int i = 0; i < GateReaches.Length; i++)
                if (Mathf.Abs(GateReaches[i] - metres) < Mathf.Abs(GateReaches[at] - metres)) at = i;
            return GateReaches[Mathf.Clamp(at + step, 0, GateReaches.Length - 1)];
        }

        /// <summary>The vote between rounds: the next mode and the last place's twist, the mode alone, or none.</summary>
        public enum RoundVoteRule : byte { ModesAndRevenge = 0, ModesOnly = 1, Off = 2 }

        public RoundVoteRule Votes => VoteRule <= (byte)RoundVoteRule.Off ? (RoundVoteRule)VoteRule : RoundVoteRule.ModesAndRevenge;

        /// <summary>The bots' level the host picks from.</summary>
        public enum WreckLevel : byte { Full = 0, NoWheels = 1, Off = 2, Glass = 3 }

        public WreckLevel Wrecking => Wreck <= (byte)WreckLevel.Glass ? (WreckLevel)Wreck : WreckLevel.Full;

        public enum BotDifficulty : byte { Normal = 0, Easy = 1, Hard = 2 }

        public BotDifficulty Bots => BotLevel <= (byte)BotDifficulty.Hard ? (BotDifficulty)BotLevel : BotDifficulty.Normal;

        /// <summary>How often a round is played with a twist (one of <see cref="RoundMutator"/>).</summary>
        public enum MutatorChance : byte { Off = 0, Sometimes = 1, Always = 2 }

        public MutatorChance MutatorRate => Mutators <= (byte)MutatorChance.Always ? (MutatorChance)Mutators : MutatorChance.Off;

        public const int MinPoints = 3, MaxPoints = 30, PointsStep = 3;
        /// <summary>The match points the match takes: the host's, or <paramref name="standard"/>.</summary>
        public int PointsValue(int standard) => Points == 0 ? standard : Mathf.Clamp(Points, MinPoints, MaxPoints);

        public const int MinRoundTime = 50, MaxRoundTime = 200, RoundTimeStep = 25, DefaultRoundTime = 100;
        public int RoundTimePercent => RoundTime == 0 ? DefaultRoundTime : Mathf.Clamp(RoundTime, MinRoundTime, MaxRoundTime);
        public float RoundTimeScale => RoundTimePercent / 100f;

        public const int MinGoals = 1, MaxGoals = 9;
        /// <summary>The goals that win a football round: the host's, or <paramref name="standard"/>.</summary>
        public int GoalsValue(int standard) => Goals == 0 ? standard : Mathf.Clamp(Goals, MinGoals, MaxGoals);

        /// <summary>The traffic hunt's street traffic the host picks from.</summary>
        public enum TrafficLevel : byte { Medium = 0, Light = 1, Heavy = 2 }

        public TrafficLevel TrafficDensity => Traffic <= (byte)TrafficLevel.Heavy ? (TrafficLevel)Traffic : TrafficLevel.Medium;
        /// <summary>Computer-driven cars on the traffic hunt's streets.</summary>
        public int TrafficCars => TrafficDensity switch { TrafficLevel.Light => 36, TrafficLevel.Heavy => 90, _ => 60 };
        public int ChaserCount(int players) => TeamSize(Chasers, players, Mathf.Max(1, players / 3));

        public const int MinMuffleSeconds = 3, MaxMuffleSeconds = 30, DefaultMuffleSeconds = 10;
        public const int MinMuffleRefill = 5, MaxMuffleRefill = 60, MuffleRefillStep = 5, DefaultMuffleRefill = 20;

        public int MuffleSecondsValue => MuffleSeconds == 0 ? DefaultMuffleSeconds : Mathf.Clamp(MuffleSeconds, MinMuffleSeconds, MaxMuffleSeconds);
        public int MuffleRefillValue => MuffleRefill == 0 ? DefaultMuffleRefill : Mathf.Clamp(MuffleRefill, MinMuffleRefill, MaxMuffleRefill);
        public int CreatureCount(int players) => TeamSize(Creatures, players, Mathf.Max(1, players / 4));

        public const int MinBoostPower = 50, MaxBoostPower = 200, BoostPowerStep = 25, DefaultBoostPower = 100;
        public const int MaxBoostDelay = 20, DefaultBoostDelay = 10;

        /// <summary>The boost tank's filling speeds the host picks from.</summary>
        public enum BoostRefillSpeed : byte { Medium = 0, Slow = 1, Fast = 2 }

        public int BoostPowerPercent => BoostPower == 0 ? DefaultBoostPower : Mathf.Clamp(BoostPower, MinBoostPower, MaxBoostPower);
        public int BoostDelaySeconds => BoostDelay == 0 ? DefaultBoostDelay : Mathf.Clamp(BoostDelay - 1, 0, MaxBoostDelay);
        public BoostRefillSpeed Refill => BoostRefill <= (byte)BoostRefillSpeed.Fast ? (BoostRefillSpeed)BoostRefill : BoostRefillSpeed.Medium;

        /// <summary>The boost's push, times the car's own.</summary>
        public float BoostPowerScale => BoostPowerPercent / 100f;
        /// <summary>The tank's filling speed, times the car's own (slow takes twice as long, fast half).</summary>
        public float BoostRefillScale => Refill switch { BoostRefillSpeed.Slow => 0.5f, BoostRefillSpeed.Fast => 2f, _ => 1f };

        public void SetBoostDelay(int seconds) => BoostDelay = (byte)(Mathf.Clamp(seconds, 0, MaxBoostDelay) + 1);
        public void SetBoostPower(int percent) => BoostPower = (byte)Mathf.Clamp(percent, MinBoostPower, MaxBoostPower);

        public enum Preset : byte { Quick, Classic, Chaos, Marathon }

        public static readonly Preset[] Presets = { Preset.Quick, Preset.Classic, Preset.Chaos, Preset.Marathon };

        public static string PresetKey(Preset preset) => preset switch
        {
            Preset.Quick => "rules.preset.quick",
            Preset.Chaos => "rules.preset.chaos",
            Preset.Marathon => "rules.preset.marathon",
            _ => "rules.preset.classic",
        };

        /// <summary>Sets the match-wide settings to the preset's; teams, night hunt and traffic hunt sizes are kept.</summary>
        public void ApplyPreset(Preset preset)
        {
            Points = 0;
            RoundTime = 0;
            Goals = 0;
            RaceLaps = 0;
            CombatLaps = 0;
            Mutators = (byte)MutatorChance.Off;
            CatchUp = true;
            NoFinal = false;
            NoChaos = false;
            VoteRule = (byte)RoundVoteRule.ModesAndRevenge;
            BoostPower = 0;
            BoostDelay = 0;
            BoostRefill = (byte)BoostRefillSpeed.Medium;
            switch (preset)
            {
                case Preset.Quick:
                    Points = 6;
                    RoundTime = 75;
                    RaceLaps = 1;
                    CombatLaps = 1;
                    Goals = 1;
                    NoFinal = true;
                    VoteRule = (byte)RoundVoteRule.ModesOnly;
                    break;
                case Preset.Chaos:
                    Mutators = (byte)MutatorChance.Always;
                    SetBoostPower(150);
                    SetBoostDelay(3);
                    BoostRefill = (byte)BoostRefillSpeed.Fast;
                    break;
                case Preset.Marathon:
                    Points = 21;
                    RoundTime = 125;
                    RaceLaps = 3;
                    CombatLaps = 3;
                    Goals = 3;
                    Mutators = (byte)MutatorChance.Sometimes;
                    break;
            }
        }

        public bool Matches(Preset preset)
        {
            var copy = this;
            copy.ApplyPreset(preset);
            return copy.Equals(this);
        }

        /// <summary>The first team's size for a setting (0: automatic), never leaving a side empty with two or more players.</summary>
        public static int TeamSize(int setting, int players, int automatic)
        {
            if (players < 2) return players;
            return Mathf.Clamp(setting == 0 ? automatic : setting, 1, players - 1);
        }

        public int CopCount(int players) => Modes.CopsRules.Cops(Cops, players);
        public int FootballRedCount(int players) => TeamSize(FootballRed, players, (players + 1) / 2);
        public int FlagRedCount(int players) => TeamSize(FlagRed, players, (players + 1) / 2);
        public int SumoRedCount(int players) => TeamSize(SumoRed, players, (players + 1) / 2);
        public int KingRedCount(int players) => TeamSize(KingRed, players, (players + 1) / 2);
        public int PaintRedCount(int players) => TeamSize(PaintRed, players, (players + 1) / 2);
        public int DerbyRedCount(int players) => TeamSize(DerbyRed, players, (players + 1) / 2);
        public int HillRedCount(int players) => TeamSize(HillRed, players, (players + 1) / 2);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Cops);
            serializer.SerializeValue(ref FootballRed);
            serializer.SerializeValue(ref FlagRed);
            serializer.SerializeValue(ref SumoTeams);
            serializer.SerializeValue(ref SumoRed);
            serializer.SerializeValue(ref BoostPower);
            serializer.SerializeValue(ref BoostDelay);
            serializer.SerializeValue(ref BoostRefill);
            serializer.SerializeValue(ref Creatures);
            serializer.SerializeValue(ref MuffleSeconds);
            serializer.SerializeValue(ref MuffleRefill);
            serializer.SerializeValue(ref Chasers);
            serializer.SerializeValue(ref Traffic);
            serializer.SerializeValue(ref KingRed);
            serializer.SerializeValue(ref BotLevel);
            serializer.SerializeValue(ref Points);
            serializer.SerializeValue(ref RoundTime);
            serializer.SerializeValue(ref Goals);
            serializer.SerializeValue(ref PaintTeams);
            serializer.SerializeValue(ref PaintRed);
            serializer.SerializeValue(ref DerbyTeams);
            serializer.SerializeValue(ref DerbyRed);
            serializer.SerializeValue(ref HillTeams);
            serializer.SerializeValue(ref HillRed);
            serializer.SerializeValue(ref Mutators);
            serializer.SerializeValue(ref NoCatchUp);
            serializer.SerializeValue(ref NoFinal);
            serializer.SerializeValue(ref NoChaos);
            serializer.SerializeValue(ref VoteRule);
            serializer.SerializeValue(ref RaceLaps);
            serializer.SerializeValue(ref CombatLaps);
            serializer.SerializeValue(ref Wreck);
            serializer.SerializeValue(ref RaceGate);
            serializer.SerializeValue(ref CombatGate);
        }

        public bool Equals(MatchRules other) =>
            Cops == other.Cops && FootballRed == other.FootballRed && FlagRed == other.FlagRed
            && SumoTeams == other.SumoTeams && SumoRed == other.SumoRed
            && BoostPower == other.BoostPower && BoostDelay == other.BoostDelay && BoostRefill == other.BoostRefill
            && Creatures == other.Creatures && MuffleSeconds == other.MuffleSeconds && MuffleRefill == other.MuffleRefill
            && Chasers == other.Chasers && Traffic == other.Traffic && KingRed == other.KingRed
            && BotLevel == other.BotLevel && Points == other.Points && RoundTime == other.RoundTime && Goals == other.Goals
            && PaintTeams == other.PaintTeams && PaintRed == other.PaintRed && DerbyTeams == other.DerbyTeams
            && DerbyRed == other.DerbyRed && HillTeams == other.HillTeams && HillRed == other.HillRed
            && Mutators == other.Mutators && NoCatchUp == other.NoCatchUp && NoFinal == other.NoFinal
            && NoChaos == other.NoChaos && VoteRule == other.VoteRule
            && RaceLaps == other.RaceLaps && CombatLaps == other.CombatLaps && Wreck == other.Wreck
            && RaceGate == other.RaceGate && CombatGate == other.CombatGate;

        public override bool Equals(object obj) => obj is MatchRules other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(HashCode.Combine(Cops, FootballRed, FlagRed, SumoTeams, SumoRed, BoostPower, BoostDelay, BoostRefill),
                HashCode.Combine(Creatures, MuffleSeconds, MuffleRefill, Chasers, Traffic, KingRed, BotLevel, Points),
                HashCode.Combine(RoundTime, Goals, PaintTeams, PaintRed, DerbyTeams, DerbyRed, HillTeams, HillRed),
                HashCode.Combine(Mutators, NoCatchUp, NoFinal, NoChaos, VoteRule, RaceLaps, CombatLaps, HashCode.Combine(Wreck, RaceGate, CombatGate)));
    }
}
