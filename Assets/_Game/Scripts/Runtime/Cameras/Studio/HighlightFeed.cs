using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Players;
using Steamworks;
using UnityEngine;

namespace CarParty.Cameras.Studio
{
    /// <summary>Moments worth filming, noticed on any machine from what every machine sees (the cars' replicated motion,
    /// landings, round and match ends): the auto director cuts to them, recordings note them, and Steam's game recording
    /// gets a marker on its timeline (so a player can clip it from the Steam overlay, no server needed)</summary>
    public class HighlightFeed : MonoBehaviour
    {
        public enum Kind { Crash, Air, Duel, RoundWin, MatchWin, Marked }

        public readonly struct Moment
        {
            public readonly Kind Kind;
            public readonly NetworkPlayer Player;
            public readonly Vector3 Position;
            public readonly float Weight, At;

            public Moment(Kind kind, NetworkPlayer player, Vector3 position, float weight)
            {
                Kind = kind;
                Player = player;
                Position = position;
                Weight = weight;
                At = FilmClock.Now;
            }
        }

        public static event Action<Moment> Raised;

        /// <summary>The last minute's moments, oldest first.</summary>
        public static IReadOnlyList<Moment> Recent => recent;
        static readonly List<Moment> recent = new();

        // a hit: this much speed lost or gained in a frame's step (m/s), the car going at least MinSpeed before it
        const float CrashDeltaV = 7f, MinSpeed = 8f;
        const float DuelGap = 7f, DuelSpeed = 15f;
        const float SteamGap = 4f;

        readonly Dictionary<NetworkPlayer, (Vector3 velocity, Vector3 position)> last = new();
        readonly Dictionary<NetworkPlayer, float> quietUntil = new();
        readonly HashSet<CarController> hooked = new();
        float nextDuelCheck;
        GameState shownState = GameState.Lobby;
        ETimelineGameMode steamMode = ETimelineGameMode.k_ETimelineGameMode_Invalid;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindAnyObjectByType<HighlightFeed>()) return;
            var go = new GameObject("HighlightFeed");
            DontDestroyOnLoad(go);
            go.AddComponent<HighlightFeed>();
        }

        /// <summary>A moment by hand (the studio's mark key) or from elsewhere in the game.</summary>
        public static void Report(Kind kind, NetworkPlayer player, Vector3 position, float weight)
        {
            var moment = new Moment(kind, player, position, weight);
            recent.Add(moment);
            Raised?.Invoke(moment);
            Mark(moment);
        }

        public static string KindName(Kind kind) => Loc.T("studio.moment." + kind.ToString().ToLowerInvariant());

        void Update()
        {
            float now = FilmClock.Now;
            // oldest first
            int old = 0;
            while (old < recent.Count && now - recent[old].At > 60f) old++;
            if (old > 0) recent.RemoveRange(0, old);
            var gm = GameManager.Instance;
            bool playing = gm && gm.IsSpawned && gm.State is GameState.Playing or GameState.Countdown or GameState.Lobby;
            SteamMode(gm);
            WatchState(gm);

            foreach (var player in NetworkPlayer.All)
            {
                if (!player || !player.Car) continue;
                var car = player.Car;
                if (hooked.Add(car)) car.CleanLanded += OnCleanLanded;
                var velocity = car.Velocity;
                var position = player.transform.position;
                if (!player.IsInWorld || !playing)
                {
                    last.Remove(player);
                    continue;
                }
                if (last.TryGetValue(player, out var before))
                {
                    float travelled = (position - before.position).magnitude;
                    float dv = (velocity - before.velocity).magnitude;
                    // a respawn or teleport moves the car further than it could go
                    bool jumped = travelled > Mathf.Max(8f, before.velocity.magnitude * Time.deltaTime * 4f);
                    if (!jumped && dv > CrashDeltaV && before.velocity.magnitude > MinSpeed && now >= quietUntil.GetValueOrDefault(player))
                    {
                        quietUntil[player] = now + 1.5f;
                        Report(Kind.Crash, player, position, Mathf.Clamp(dv / 6f, 1f, 4f));
                    }
                }
                last[player] = (velocity, position);
            }
            hooked.RemoveWhere(c => !c);

            if (now >= nextDuelCheck)
            {
                nextDuelCheck = now + 1f;
                Duels(now);
            }
        }

        void OnCleanLanded(CarController car, float size)
        {
            if (size < 0.35f) return;
            var player = car ? car.GetComponent<NetworkPlayer>() : null;
            if (player) Report(Kind.Air, player, car.transform.position, 1f + size * 2.5f);
        }

        // two cars side by side at speed: a running fight worth a look
        void Duels(float now)
        {
            var all = NetworkPlayer.All;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (!a || !a.IsInWorld || !a.Car || a.Car.Velocity.magnitude < DuelSpeed) continue;
                for (int j = i + 1; j < all.Count; j++)
                {
                    var b = all[j];
                    if (!b || !b.IsInWorld || !b.Car || b.Car.Velocity.magnitude < DuelSpeed) continue;
                    if (Vector3.Distance(a.transform.position, b.transform.position) > DuelGap) continue;
                    if (now < quietUntil.GetValueOrDefault(a) || now < quietUntil.GetValueOrDefault(b)) continue;
                    quietUntil[a] = quietUntil[b] = now + 4f;
                    Report(Kind.Duel, UnityEngine.Random.value < 0.5f ? a : b, (a.transform.position + b.transform.position) * 0.5f, 1.2f);
                }
            }
        }

        void WatchState(GameManager gm)
        {
            var state = gm && gm.IsSpawned ? gm.State : GameState.Lobby;
            if (state == shownState) return;
            shownState = state;
            if (state == GameState.RoundEnd)
                foreach (var winner in gm.RoundWinners.Where(w => w))
                    Report(Kind.RoundWin, winner, winner.transform.position, 3f);
            if (state == GameState.MatchEnd)
                foreach (var champion in gm.MatchChampions.Where(w => w))
                    Report(Kind.MatchWin, champion, champion.transform.position, 5f);
        }

        // Steam's recording: what the game is doing (it keeps the playing parts) and a marker for each moment
        void SteamMode(GameManager gm)
        {
            if (!SteamBootstrap.IsReady) return;
            var mode = !gm || !gm.IsSpawned ? ETimelineGameMode.k_ETimelineGameMode_Menus
                : gm.State is GameState.Countdown or GameState.Playing ? ETimelineGameMode.k_ETimelineGameMode_Playing
                : gm.State == GameState.Loading ? ETimelineGameMode.k_ETimelineGameMode_LoadingScreen
                : ETimelineGameMode.k_ETimelineGameMode_Staging;
            if (mode == steamMode) return;
            steamMode = mode;
            SteamTimeline.SetTimelineGameMode(mode);
        }

        static float lastSteamMark = float.NegativeInfinity;

        static void Mark(Moment moment)
        {
            if (!SteamBootstrap.IsReady) return;
            var local = NetworkPlayer.Local;
            // for a player, their own moments and the big ones; a spectator films everyone's
            bool mine = moment.Player && moment.Player == local;
            bool watching = local && local.IsSpectator;
            if (!mine && !watching && moment.Weight < 3f && moment.Kind != Kind.Marked) return;
            float now = FilmClock.Now;
            if (now - lastSteamMark < SteamGap && moment.Weight < 3f) return;
            lastSteamMark = now;
            string who = moment.Player ? moment.Player.DisplayName : string.Empty;
            string icon = moment.Kind switch
            {
                Kind.Crash => "steam_explosion",
                Kind.Air => "steam_starburst",
                Kind.Duel => "steam_combat",
                Kind.RoundWin => "steam_flag",
                Kind.MatchWin => "steam_trophy",
                _ => "steam_marker",
            };
            var clip = moment.Weight >= 3f || moment.Kind == Kind.Marked
                ? ETimelineEventClipPriority.k_ETimelineEventClipPriority_Featured
                : ETimelineEventClipPriority.k_ETimelineEventClipPriority_Standard;
            // the marker a little before the moment: the clip shows what led to it
            SteamTimeline.AddInstantaneousTimelineEvent(KindName(moment.Kind), who, icon, (uint)Mathf.Clamp(Mathf.RoundToInt(moment.Weight * 20f), 0, 1000),
                -2f, clip);
        }
    }
}
