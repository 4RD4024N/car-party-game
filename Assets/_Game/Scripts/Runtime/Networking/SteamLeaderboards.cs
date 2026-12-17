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

        /// <summary>Boards can be read and written (Steam is up and the game has its own App ID).</summary>
        public static bool Available => Enabled;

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

        /// <summary>A row of the friends' table, the player's own among them.</summary>
        public readonly struct Row
        {
            public readonly string Name;
            public readonly int Value, Rank;
            public readonly bool Me;

            public Row(string name, int value, int rank, bool me)
            {
                Name = name;
                Value = value;
                Rank = rank;
                Me = me;
            }
        }

        /// <summary>A friend's best run, attached to their entry (a race lap's ghost).</summary>
        public sealed class Ghost
        {
            public string Name;
            public byte[] Data;
        }

        sealed class Board
        {
            public SteamLeaderboard_t Handle;
            public bool Found, Finding, Downloading;
            public bool Lower;
            public int PendingUpload;
            public float AskedAt = float.NegativeInfinity;
            public Best? Friends;
            public readonly List<Row> Rows = new();
            // the player's place among everyone, and how many are on the board (0: not on it, or not in yet)
            public int GlobalRank, Entries;
            // a ghost to attach once the score it goes with is on the board
            public byte[] PendingGhost;
            public Ghost FriendGhost;
            public ulong FriendGhostHandle = ulong.MaxValue;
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

        /// <summary>The friends' table, best first, with the player's own row; empty until it is in.</summary>
        public static IReadOnlyList<Row> FriendRows(string key, bool lowerIsBetter)
        {
            if (!Enabled || string.IsNullOrEmpty(key)) return System.Array.Empty<Row>();
            FriendsBest(key, lowerIsBetter);
            return Get(key, lowerIsBetter).Rows;
        }

        /// <summary>The player's place among everyone on the board, and how many are on it; (0, 0) until known.</summary>
        public static (int rank, int of) GlobalPlace(string key, bool lowerIsBetter)
        {
            if (!Enabled || string.IsNullOrEmpty(key)) return (0, 0);
            FriendsBest(key, lowerIsBetter);
            var board = Get(key, lowerIsBetter);
            return (board.GlobalRank, board.Entries);
        }

        /// <summary>The best friend's ghost on this board, once downloaded; null without one.</summary>
        public static Ghost FriendGhost(string key, bool lowerIsBetter)
        {
            if (!Enabled || string.IsNullOrEmpty(key)) return null;
            FriendsBest(key, lowerIsBetter);
            return Get(key, lowerIsBetter).FriendGhost;
        }

        /// <summary>A new best run's ghost: shared through Steam Cloud and attached to the player's entry once the score is up.</summary>
        public static void OfferGhost(string key, bool lowerIsBetter, byte[] data)
        {
            if (!Enabled || data == null || data.Length == 0) return;
            Get(key, lowerIsBetter).PendingGhost = data;
        }

        static void ShareGhost(string key, Board board)
        {
            var data = board.PendingGhost;
            board.PendingGhost = null;
            if (data == null) return;
            string file = "ghost_" + key + ".bin";
            if (!SteamRemoteStorage.FileWrite(file, data, data.Length)) return;
            var call = SteamRemoteStorage.FileShare(file);
            Keep(CallResult<RemoteStorageFileShareResult_t>.Create((result, failed) =>
            {
                if (failed || result.m_eResult != EResult.k_EResultOK) return;
                Keep(CallResult<LeaderboardUGCSet_t>.Create((_, _) => { }), SteamUserStats.AttachLeaderboardUGC(board.Handle, result.m_hFile));
            }), call);
        }

        static void FetchGhost(Board board, string name, UGCHandle_t handle)
        {
            if (handle == UGCHandle_t.Invalid || handle.m_UGCHandle == board.FriendGhostHandle) return;
            board.FriendGhostHandle = handle.m_UGCHandle;
            var call = SteamRemoteStorage.UGCDownload(handle, 0);
            Keep(CallResult<RemoteStorageDownloadUGCResult_t>.Create((result, failed) =>
            {
                if (failed || result.m_eResult != EResult.k_EResultOK || result.m_nSizeInBytes <= 0 || result.m_nSizeInBytes > MaxGhostBytes) return;
                var data = new byte[result.m_nSizeInBytes];
                int read = SteamRemoteStorage.UGCRead(handle, data, data.Length, 0, EUGCReadAction.k_EUGCRead_Close);
                if (read == data.Length) board.FriendGhost = new Ghost { Name = name, Data = data };
            }), call);
        }

        const int MaxGhostBytes = 512 * 1024;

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
                if (failed || result.m_bSuccess == 0) return;
                // the ghost goes with the score: attached only when this run is the one on the board
                if (result.m_bScoreChanged != 0) ShareGhost(key, board);
                else board.PendingGhost = null;
                if (result.m_bScoreChanged != 0) Download(board);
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
                board.Rows.Clear();
                for (int i = 0; i < result.m_cEntryCount; i++)
                {
                    if (!SteamUserStats.GetDownloadedLeaderboardEntry(result.m_hSteamLeaderboardEntries, i, out var entry, null, 0)) continue;
                    bool mine = entry.m_steamIDUser == me;
                    string name = mine ? SteamFriends.GetPersonaName() : SteamFriends.GetFriendPersonaName(entry.m_steamIDUser);
                    board.Rows.Add(new Row(name, entry.m_nScore, board.Rows.Count + 1, mine));
                    if (mine || best.HasValue) continue;
                    // sorted by Steam, best first
                    best = new Best(name, entry.m_nScore);
                    FetchGhost(board, name, entry.m_hUGC);
                }
                board.Friends = best;
            }), call);
            // the player's place among everyone
            var around = SteamUserStats.DownloadLeaderboardEntries(board.Handle, ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobalAroundUser, 0, 0);
            Keep(CallResult<LeaderboardScoresDownloaded_t>.Create((result, failed) =>
            {
                if (failed) return;
                board.Entries = SteamUserStats.GetLeaderboardEntryCount(board.Handle);
                board.GlobalRank = 0;
                if (result.m_cEntryCount > 0 && SteamUserStats.GetDownloadedLeaderboardEntry(result.m_hSteamLeaderboardEntries, 0, out var entry, null, 0)
                    && entry.m_steamIDUser == SteamUser.GetSteamID())
                    board.GlobalRank = entry.m_nGlobalRank;
            }), around);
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
