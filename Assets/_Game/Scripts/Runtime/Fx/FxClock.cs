using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>The effects' own timer (on <see cref="FxBursts"/>' root): runs a few things a moment later - a
    /// tracer's sparks when it arrives, a firework shell bursting at the top of its climb.</summary>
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
