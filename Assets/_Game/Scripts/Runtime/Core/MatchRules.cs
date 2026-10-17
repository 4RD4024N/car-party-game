using System;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Core
{
    /// <summary>
    /// The host's game settings, set in the room (see <see cref="GameManager.Rules"/>): how the players split into
    /// teams in the team modes, and every car's boost. A team size of 0 means automatic (about half each); any other
    /// value is the first team's size, held between 1 and the players less one when the round starts, so a room of
    /// seven can play 3 against 4, or 2 robbers against 5 cops. The boost fields read 0 as the game's own setting, so
    /// a room nobody touched plays as before.
    /// </summary>
    [Serializable]
    public struct MatchRules : INetworkSerializable, IEquatable<MatchRules>
    {
        /// <summary>Cops in cops and robbers (0: half the players, rounded down).</summary>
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

        /// <summary>The traffic hunt's street traffic the host picks from.</summary>
        public enum TrafficLevel : byte { Medium = 0, Light = 1, Heavy = 2 }

        public TrafficLevel TrafficDensity => Traffic <= (byte)TrafficLevel.Heavy ? (TrafficLevel)Traffic : TrafficLevel.Medium;
        /// <summary>Computer-driven cars on the traffic hunt's streets.</summary>
        public int TrafficCars => TrafficDensity switch { TrafficLevel.Light => 24, TrafficLevel.Heavy => 60, _ => 40 };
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

        /// <summary>
        /// The first team's size for <paramref name="players"/> players from a <paramref name="setting"/> (0 =
        /// <paramref name="automatic"/>): never empty on either side once there are two players.
        /// </summary>
        public static int TeamSize(int setting, int players, int automatic)
        {
            if (players < 2) return players;
            return Mathf.Clamp(setting == 0 ? automatic : setting, 1, players - 1);
        }

        public int CopCount(int players) => TeamSize(Cops, players, players / 2);
        public int FootballRedCount(int players) => TeamSize(FootballRed, players, (players + 1) / 2);
        public int FlagRedCount(int players) => TeamSize(FlagRed, players, (players + 1) / 2);
        public int SumoRedCount(int players) => TeamSize(SumoRed, players, (players + 1) / 2);
        public int KingRedCount(int players) => TeamSize(KingRed, players, (players + 1) / 2);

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
        }

        public bool Equals(MatchRules other) =>
            Cops == other.Cops && FootballRed == other.FootballRed && FlagRed == other.FlagRed
            && SumoTeams == other.SumoTeams && SumoRed == other.SumoRed
            && BoostPower == other.BoostPower && BoostDelay == other.BoostDelay && BoostRefill == other.BoostRefill
            && Creatures == other.Creatures && MuffleSeconds == other.MuffleSeconds && MuffleRefill == other.MuffleRefill
            && Chasers == other.Chasers && Traffic == other.Traffic && KingRed == other.KingRed;

        public override bool Equals(object obj) => obj is MatchRules other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(HashCode.Combine(Cops, FootballRed, FlagRed, SumoTeams, SumoRed, BoostPower, BoostDelay, BoostRefill),
                Creatures, MuffleSeconds, MuffleRefill, Chasers, Traffic, KingRed);
    }
}
