using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Laps through checkpoint gates in order; the first to cross the start gate after the last lap wins.
    /// Progress (gates passed) is replicated through <see cref="NetworkPlayer.ModeValue"/>, so every machine
    /// highlights its own next gate. Reset (Backspace) puts you back at the last gate you passed.
    /// </summary>
    public class RaceMode : GameMode
    {
        [Tooltip("Gates in driving order; the first one is the start / finish line.")]
        [SerializeField] Transform[] checkpoints = Array.Empty<Transform>();
        [SerializeField] float checkpointRadius = 9f;
        [SerializeField, Min(1)] int laps = 2;
        [SerializeField] float fallHeight = -5f;
        [SerializeField] Renderer[] gateHighlights = Array.Empty<Renderer>();
        [SerializeField] Color nextGateColor = new(1f, 0.85f, 0.2f);
        [SerializeField] Color otherGateColor = new(0.35f, 0.35f, 0.4f);

        readonly Dictionary<NetworkPlayer, int> progress = new();
        NetworkPlayer winner;
        MaterialPropertyBlock block;
        int highlighted = -2;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public override string DisplayName => "YARIŞ";
        public override string Instructions => $"Kapılardan sırayla geç, {laps} tur at! Takılırsan Backspace.";
        public override bool IsRoundOver => winner || TimeRemaining <= 0f;

        /// <summary>Gates to pass in total: every gate each lap, then the start gate once more to finish.</summary>
        int TotalGates => laps * checkpoints.Length + 1;

        public override string Status
        {
            get
            {
                if (winner) return $"{winner.DisplayName} bitirdi!";
                var leader = progress.Where(p => p.Key).OrderByDescending(p => p.Value).FirstOrDefault();
                string lead = leader.Key ? $"Önde: {leader.Key.DisplayName} (tur {LapOf(leader.Value)}/{laps})" : "";
                return $"{lead}   ·   {Seconds(TimeRemaining)} sn";
            }
        }

        // Bots drive for their next gate.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (checkpoints.Length == 0 || winner) return BotGoal.None;
            int passed = progress.GetValueOrDefault(bot);
            return BotGoal.DriveTo(checkpoints[passed % checkpoints.Length].position, 24f, boost: true);
        }

        int LapOf(int passed) => Mathf.Clamp((passed - 1) / Mathf.Max(1, checkpoints.Length) + 1, 1, laps);

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            progress.Clear();
            foreach (var p in players) progress[p] = 0;
            winner = null;
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            foreach (var p in Players)
            {
                if (!p || winner) continue;
                if (p.transform.position.y < fallHeight && !p.TeleportPending)
                {
                    OnRespawnRequested(p);
                    continue;
                }

                int passed = progress.GetValueOrDefault(p);
                var gate = checkpoints[passed % checkpoints.Length];
                if (Vector3.Distance(p.transform.position, gate.position) > checkpointRadius) continue;

                passed++;
                progress[p] = passed;
                p.SetModeValue(passed);
                if (passed >= TotalGates)
                {
                    winner = p;
                    if (GameManager.Instance) GameManager.Instance.Celebrate(gate.position);
                }
            }
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            int passed = progress.GetValueOrDefault(player);
            if (passed == 0)
            {
                PlaceAtSpawn(player);
                return;
            }
            var last = checkpoints[(passed - 1) % checkpoints.Length];
            var next = checkpoints[passed % checkpoints.Length];
            Vector3 direction = Vector3.ProjectOnPlane(next.position - last.position, Vector3.up);
            if (direction.sqrMagnitude < 0.01f) direction = last.forward;
            player.Teleport(last.position + Vector3.up * 0.6f, Quaternion.LookRotation(direction.normalized, Vector3.up));
        }

        public override void OnPlayerLeft(NetworkPlayer player) => progress.Remove(player);

        public override List<NetworkPlayer> EndRound()
        {
            if (winner) return new List<NetworkPlayer> { winner };
            // Time is up: whoever got furthest scores (ties share it, nobody scores if nobody moved).
            int best = progress.Count > 0 ? progress.Values.Max() : 0;
            return best == 0 ? new List<NetworkPlayer>() : progress.Where(p => p.Key && p.Value == best).Select(p => p.Key).ToList();
        }

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            int passed = player.ModeValue;
            if (passed >= TotalGates) return "Bitirdin!";
            int lap = LapOf(Mathf.Max(1, passed));
            int gate = passed % checkpoints.Length + 1;
            string next = passed == 0 ? "Başlangıç kapısı" : passed == TotalGates - 1 ? "BİTİŞ" : $"Kapı {gate}/{checkpoints.Length}";
            return $"Tur {lap}/{laps}   ·   Sıradaki: {next}   ·   Takılırsan Backspace";
        }

        // ================= Presentation (every machine) =================

        void Update()
        {
            var gm = GameManager.Instance;
            var local = NetworkPlayer.Local;
            bool racing = gm && gm.IsSpawned && gm.Mode == this && gm.State != GameState.Lobby && local;
            int next = racing && local.ModeValue < TotalGates ? local.ModeValue % checkpoints.Length : -1;
            if (next == highlighted) return;
            highlighted = next;

            block ??= new MaterialPropertyBlock();
            for (int i = 0; i < gateHighlights.Length; i++)
            {
                if (!gateHighlights[i]) continue;
                block.SetColor(BaseColorId, i == next ? nextGateColor : otherGateColor);
                gateHighlights[i].SetPropertyBlock(block);
            }
        }
    }
}
