using System;
using System.Threading.Tasks;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// The heavy sums of the next map (its plan, its land), worked out on another core while its scene is still being read, so the frame
    /// the scene appears in only has to put things in place. One map at a time; a generator that finds nothing here does the sums itself.
    /// </summary>
    public static class MapAhead
    {
        static object key;
        static Task<object> task;

        /// <summary><paramref name="work"/> runs off the main thread: plain numbers only, no Unity objects made or asked.</summary>
        public static Task Start(object key, Func<object> work)
        {
            MapAhead.key = key;
            task = Task.Run(() =>
            {
                BuildClock.Quiet = true;
                try { return work(); }
                finally { BuildClock.Quiet = false; }
            });
            // one that only tells when: whoever keeps it does not keep the map
            return task.ContinueWith(_ => { });
        }

        /// <summary>What was worked out for this key, once; null when nothing was. Waits for sums still under way.</summary>
        public static T Take<T>(object key) where T : class
        {
            if (task == null || !ReferenceEquals(MapAhead.key, key)) return null;
            var mine = task;
            Drop();
            try { return mine.Result as T; }
            catch (AggregateException e)
            {
                Debug.LogWarning("[MapAhead] Worked out on the spot instead: " + e.GetBaseException());
                return null;
            }
        }

        public static void Drop() => (key, task) = (null, null);
    }
}
