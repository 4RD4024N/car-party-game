using System.Collections.Generic;
using CarParty.Core;
using CarParty.Modes;
using Steamworks;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>Records (Dyno HP, drift points, best laps, parking points) on Steam leaderboards, which Valve hosts, and the best among the player's friends.
    /// Off on Spacewar (480) like <see cref="SteamStats"/>: every developer shares that app's boards</summary>
    public static class SteamLeaderboards
    {
        const uint SharedTestApp = 480;
        const int FriendsShown = 20;
        const float AskAgainAfter = 60f;

        static bool Enabled => SteamBootstrap.IsReady && SteamUtils.GetAppID().m_AppId != SharedTestApp;

        /// <summary>A friend's best on a board (the player's own entry left out).</summary>
        public readonly struct Best
        {
            public readonly string Name;
            public readonly int Value;

            public Best(string name, int value)
            {
                Name = name;
                Value = value;
            }
        }

        sealed class Board
        {
            public SteamLeaderboard_t Handle;
            public bool Found, Finding, Downloading;
            public bool Lower;
            public int PendingUpload;
            public float AskedAt = float.NegativeInfinity;
            public Best? Friends;
        }

        static readonly Dictionary<string, Board> boards = new();
        // the callbacks must outlive the call
        static readonly List<object> calls = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            GameManager.RecordPlayed -= OnRecordPlayed;
            GameManager.RecordPlayed += OnRecordPlayed;
        }

        static void OnRecordPlayed(GameMode mode, int value)
        {
            if (!mode || value <= 0 || string.IsNullOrEmpty(mode.RecordKey)) return;
            Upload(mode.RecordKey, value, mode.RecordLowerIsBetter);
        }

        /// <summary>Sends a score; Steam keeps the better of it and the one it has.</summary>
        public static void Upload(string key, int value, bool lowerIsBetter)
        {
            if (!Enabled || value <= 0) return;
            var board = Get(key, lowerIsBetter);
            board.PendingUpload = board.PendingUpload > 0 && (lowerIsBetter ? board.PendingUpload < value : board.PendingUpload > value)
                ? board.PendingUpload : value;
            if (board.Found) SendPending(key, board);
        }

        /// <summary>The best among friends on this board, asked of Steam now and then; null until it is in (or with no friend on it).</summary>
        public static Best? FriendsBest(string key, bool lowerIsBetter)
        {
            if (!Enabled || string.IsNullOrEmpty(key)) return null;
            var board = Get(key, lowerIsBetter);
            if (board.Found && !board.Downloading && Time.unscaledTime - board.AskedAt > AskAgainAfter) Download(board);
            return board.Friends;
        }

        static Board Get(string key, bool lowerIsBetter)
        {
            if (boards.TryGetValue(key, out var board)) return board;
            board = new Board { Lower = lowerIsBetter };
            boards[key] = board;
            Find(key, board);
            return board;
        }

        static void Find(string key, Board board)
        {
            if (board.Finding) return;
            board.Finding = true;
            var call = SteamUserStats.FindOrCreateLeaderboard(key,
                board.Lower ? ELeaderboardSortMethod.k_ELeaderboardSortMethodAscending : ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending,
                board.Lower ? ELeaderboardDisplayType.k_ELeaderboardDisplayTypeTimeMilliSeconds : ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric);
            Keep(CallResult<LeaderboardFindResult_t>.Create((result, failed) =>
            {
                board.Finding = false;
                if (failed || result.m_bLeaderboardFound == 0) return;
                board.Handle = result.m_hSteamLeaderboard;
                board.Found = true;
                SendPending(key, board);
                Download(board);
            }), call);
        }

        static void SendPending(string key, Board board)
        {
            if (board.PendingUpload <= 0) return;
            int value = board.PendingUpload;
            board.PendingUpload = 0;
            var call = SteamUserStats.UploadLeaderboardScore(board.Handle, ELeaderboardUploadScoreMethod.k_ELeaderboardUploadScoreMethodKeepBest, value, null, 0);
            Keep(CallResult<LeaderboardScoreUploaded_t>.Create((result, failed) =>
            {
                if (!failed && result.m_bScoreChanged != 0) Download(board);
            }), call);
        }

        static void Download(Board board)
        {
            board.Downloading = true;
            board.AskedAt = Time.unscaledTime;
            var call = SteamUserStats.DownloadLeaderboardEntries(board.Handle, ELeaderboardDataRequest.k_ELeaderboardDataRequestFriends, 1, FriendsShown);
            Keep(CallResult<LeaderboardScoresDownloaded_t>.Create((result, failed) =>
            {
                board.Downloading = false;
                if (failed) return;
                var me = SteamUser.GetSteamID();
                Best? best = null;
                for (int i = 0; i < result.m_cEntryCount; i++)
                {
                    if (!SteamUserStats.GetDownloadedLeaderboardEntry(result.m_hSteamLeaderboardEntries, i, out var entry, null, 0)) continue;
                    if (entry.m_steamIDUser == me) continue;
                    // sorted by Steam, best first
                    best = new Best(SteamFriends.GetFriendPersonaName(entry.m_steamIDUser), entry.m_nScore);
                    break;
                }
                board.Friends = best;
            }), call);
        }

        static void Keep<T>(CallResult<T> result, SteamAPICall_t call)
        {
            result.Set(call);
            calls.Add(result);
            // finished ones go when the list grows; a handful are ever in flight
            if (calls.Count > 64) calls.RemoveRange(0, 32);
        }
    }
}
