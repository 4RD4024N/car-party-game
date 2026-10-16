using System.Collections.Generic;
using System.Linq;
using CarParty.Players;

namespace CarParty.Modes
{
    /// <summary>The team modes' split of the room into two teams of the host's chosen sizes (see <see cref="Core.MatchRules"/>).</summary>
    public static class Teams
    {
        /// <summary>
        /// The players (by slot) who make up the first team of <paramref name="firstTeam"/>, spread evenly through the
        /// slots - not the first few, so the host and the friends who joined with them are not always together -
        /// and the same every round while the room and the setting stay the same. The lowest slot is always in it.
        /// </summary>
        public static HashSet<NetworkPlayer> FirstTeam(IEnumerable<NetworkPlayer> players, int firstTeam)
        {
            var ordered = players.Where(p => p).OrderBy(p => p.Slot).ToList();
            var team = new HashSet<NetworkPlayer>();
            int n = ordered.Count;
            for (int i = 0; i < n; i++)
                if ((long)i * firstTeam % n < firstTeam) team.Add(ordered[i]);
            return team;
        }

        /// <summary>A player's place in their own team (by slot), for the team's start spots.</summary>
        public static int IndexInTeam(IEnumerable<NetworkPlayer> team, NetworkPlayer player)
        {
            int index = 0;
            foreach (var p in team.Where(p => p).OrderBy(p => p.Slot))
            {
                if (p == player) return index;
                index++;
            }
            return index;
        }
    }
}
