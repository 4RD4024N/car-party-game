using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Push everyone off the platform; the last car standing scores.</summary>
    public class SumoMode : GameMode
    {
        [SerializeField] float eliminationHeight = -3f;

        readonly List<PlayerSlot> alive = new();

        public override string DisplayName => "SUMO";
        public override string Instructions => "Rakiplerini platformdan it! Ayakta kalan son araba kazanır.";
        public IReadOnlyList<PlayerSlot> Alive => alive;

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (Players.Count > 1 ? alive.Count <= 1 : alive.Count == 0);

        public override void BeginRound(IReadOnlyList<PlayerSlot> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                var car = alive[i].Car;
                if (car.transform.position.y >= eliminationHeight) continue;
                car.SetInWorld(false);
                alive.RemoveAt(i);
            }
        }

        public override List<PlayerSlot> EndRound() => new(alive);
    }
}
