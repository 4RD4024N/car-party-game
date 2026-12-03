using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Timer on the FxBursts root for delayed effects (tracer arrival, firework burst).</summary>
    public sealed class FxClock : MonoBehaviour
    {
        readonly List<(float at, Action action)> due = new();

        public void After(float seconds, Action action) => due.Add((Time.time + seconds, action));

        void Update()
        {
            float now = Time.time;
            for (int i = due.Count - 1; i >= 0; i--)
            {
                if (due[i].at > now) continue;
                var action = due[i].action;
                due.RemoveAt(i);
                try { action(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }
}
