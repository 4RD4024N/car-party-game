using CarParty.Core;
using CarParty.Impact;
using UnityEngine;

namespace CarParty.CombatGen.Game
{
    /// <summary>Puts torn-off railings back at each round's countdown (the scene isn't reloaded between rounds).</summary>
    [DisallowMultipleComponent]
    public class CombatRoundReset : MonoBehaviour
    {
        GameManager subscribed;

        void OnEnable() => Subscribe();

        // the manager lives in the Playground; retry if this scene woke first
        void Update()
        {
            if (!subscribed) Subscribe();
        }

        void OnDisable()
        {
            if (subscribed) subscribed.StateChanged -= OnStateChanged;
            subscribed = null;
        }

        void Subscribe()
        {
            var manager = GameManager.Instance;
            if (!manager || manager == subscribed) return;
            manager.StateChanged += OnStateChanged;
            subscribed = manager;
        }

        void OnStateChanged(GameState state)
        {
            if (state != GameState.Countdown) return;
            foreach (var railing in GetComponentsInChildren<BreakableRailing>(true)) railing.Restore();
        }
    }
}
