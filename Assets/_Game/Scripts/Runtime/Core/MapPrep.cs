using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace CarParty.Core
{
    /// <summary>
    /// Has the next map worked out on another core while its scene is read. The generators offer to do it for their own definitions
    /// (<see cref="Add"/>); the scene is kept from appearing (<see cref="Hold"/>) until they are done, so nothing waits in one long frame.
    /// </summary>
    public static class MapPrep
    {
        /// <summary>However slow the machine, the scene appears after this (s); its generator then finishes the sums itself.</summary>
        const float Longest = 12f;

        static readonly List<Func<ScriptableObject, Task>> Makers = new();
        static string scene;
        static ResourceRequest recipe;
        static Task work;
        static AsyncOperation held;
        static float heldUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() => (scene, recipe, work, held) = (null, null, null, null);

        /// <summary>A maker answers null for a definition that is not its own.</summary>
        public static void Add(Func<ScriptableObject, Task> maker)
        {
            // offered again at every Play while the editor keeps the domain
            Makers.RemoveAll(m => m.Method == maker.Method);
            Makers.Add(maker);
        }

        /// <summary>This scene is up next.</summary>
        public static void Begin(string next)
        {
            Release();
            if (next == scene) return;
            (scene, recipe, work) = (next, null, null);
            if (string.IsNullOrEmpty(next) || MapLinks.IsReady(next)) return;
            var asked = recipe = Resources.LoadAsync<MapRecipe>(MapRecipe.Folder + next);
            asked.completed += _ =>
            {
                if (recipe != asked || !(asked.asset is MapRecipe found) || !found.definition) return;
                foreach (var maker in Makers)
                    if ((work = maker(found.definition)) != null) return;
            };
        }

        /// <summary>Keeps a scene being read from appearing until its map is worked out; <see cref="Tick"/> lets it go.</summary>
        public static void Hold(AsyncOperation loading, string name)
        {
            if (name != scene || Done) return;
            Release();
            held = loading;
            held.allowSceneActivation = false;
            heldUntil = Time.realtimeSinceStartup + Longest;
        }

        static bool Done => recipe == null || recipe.isDone && (work == null || work.IsCompleted);

        public static void Tick()
        {
            if (held != null && (Done || Time.realtimeSinceStartup > heldUntil)) Release();
        }

        /// <summary>A scene held back holds back every other load too: let go of it whenever the session ends.</summary>
        public static void Release()
        {
            if (held != null) held.allowSceneActivation = true;
            held = null;
        }
    }
}
