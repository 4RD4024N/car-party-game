using CarParty.Core;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// Puts the track's loose things (cones, tyres) back where they were placed at every round's countdown, on every
    /// machine. The same track can be raced round after round without its scene being loaded again, so a cone knocked
    /// into the gravel would otherwise stay there.
    /// </summary>
    [DisallowMultipleComponent]
    public class TrackRoundReset : MonoBehaviour
    {
        GameManager subscribed;

        void OnEnable() => Subscribe();

        // The game's manager lives in the always-loaded Playground; should this scene ever wake first, try again.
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
            enabled = true;
        }

        void OnStateChanged(GameState state)
        {
            if (state != GameState.Countdown) return;
            foreach (var prop in GetComponentsInChildren<TrackLooseProp>(true)) prop.ResetToHome();
        }
    }
}
