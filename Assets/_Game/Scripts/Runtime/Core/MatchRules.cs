using System;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Core
{
    /// <summary>
    /// The host's game settings for the next match, set in the room (see <see cref="GameManager.Rules"/>): how the
    /// players split into teams in the team modes. A team size of 0 means automatic (about half each); any other
    /// value is the first team's size, held between 1 and the players less one when the round starts, so a room of
    /// seven can play 3 against 4, or 2 robbers against 5 cops.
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

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Cops);
            serializer.SerializeValue(ref FootballRed);
            serializer.SerializeValue(ref FlagRed);
            serializer.SerializeValue(ref SumoTeams);
            serializer.SerializeValue(ref SumoRed);
        }

        public bool Equals(MatchRules other) =>
            Cops == other.Cops && FootballRed == other.FootballRed && FlagRed == other.FlagRed
            && SumoTeams == other.SumoTeams && SumoRed == other.SumoRed;

        public override bool Equals(object obj) => obj is MatchRules other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Cops, FootballRed, FlagRed, SumoTeams, SumoRed);
    }
}
