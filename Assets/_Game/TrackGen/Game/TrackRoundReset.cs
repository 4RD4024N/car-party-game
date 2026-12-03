using CarParty.Core;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>Puts loose props (cones, tyres) back at each round's countdown; the scene isn't reloaded between rounds.</summary>
    [DisallowMultipleComponent]
    public class TrackRoundReset : MonoBehaviour
    {
        GameManager subscribed;

        void OnEnable()
        {
            // added here so tracks built before LightProp existed still work
            foreach (var prop in GetComponentsInChildren<TrackLooseProp>(true))
                if (!prop.GetComponent<CarParty.Impact.LightProp>()) prop.gameObject.AddComponent<CarParty.Impact.LightProp>();
            Subscribe();
        }

        // manager lives in the Playground; retry if this scene woke first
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
