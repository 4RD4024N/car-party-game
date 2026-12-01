using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.Impact
{
    /// <summary>
    /// What a hit collider is made of (docs/IMPACT_PLAN.md section 4), in this order: an <see cref="ImpactSurfaceTag"/>
    /// on it or above it; a car (a player's, a traffic car); a guess from its name and its material's name; else
    /// concrete, the most neutral sound. Worked out once per collider and remembered (the same way as
    /// <see cref="Surfaces.DriveSurfaces"/>); forgotten when a scene loads.
    /// </summary>
    public static class ImpactSurfaces
    {
        static readonly Dictionary<Collider, ImpactSurface> known = new();

        /// <summary>
        /// Name fragments and what they mean, the first match wins: the more telling words first (a "concrete
        /// barrier" is concrete, a "steel barrier" steel, a "glass" anything is glass). From the names in the repo's
        /// maps and props (Art/Drift/Materials, the playground and city props).
        /// </summary>
        static readonly (string word, ImpactSurface surface)[] Words =
        {
            ("glass", ImpactSurface.Glass), ("window", ImpactSurface.Glass), ("greenhouse", ImpactSurface.Glass),
            ("hay", ImpactSurface.Soft), ("straw", ImpactSurface.Soft), ("bush", ImpactSurface.Soft), ("hedge", ImpactSurface.Soft),
            ("tarp", ImpactSurface.Soft), ("fabric", ImpactSurface.Soft), ("tent", ImpactSurface.Soft), ("banner", ImpactSurface.Soft),
            ("cactus", ImpactSurface.Soft), ("foliage", ImpactSurface.Soft), ("leaves", ImpactSurface.Soft), ("cushion", ImpactSurface.Soft),
            ("tire", ImpactSurface.Rubber), ("tyre", ImpactSurface.Rubber), ("rubber", ImpactSurface.Rubber), ("ball", ImpactSurface.Rubber),
            ("cone", ImpactSurface.Plastic), ("plastic", ImpactSurface.Plastic), ("duba", ImpactSurface.Plastic),
            ("bollard", ImpactSurface.Plastic), ("barrel", ImpactSurface.Plastic), ("trash", ImpactSurface.Plastic),
            ("crate", ImpactSurface.Wood), ("pallet", ImpactSurface.Wood), ("wood", ImpactSurface.Wood), ("timber", ImpactSurface.Wood),
            ("plank", ImpactSurface.Wood), ("pine", ImpactSurface.Wood), ("oak", ImpactSurface.Wood), ("fence", ImpactSurface.Wood),
            ("bench", ImpactSurface.Wood), ("tree", ImpactSurface.Wood), ("trunk", ImpactSurface.Wood),
            ("concrete", ImpactSurface.Concrete), ("stone", ImpactSurface.Concrete), ("rock", ImpactSurface.Concrete),
            ("brick", ImpactSurface.Concrete), ("cement", ImpactSurface.Concrete), ("kerb", ImpactSurface.Concrete),
            ("curb", ImpactSurface.Concrete), ("asphalt", ImpactSurface.Concrete), ("coping", ImpactSurface.Concrete),
            ("guardrail", ImpactSurface.MetalBarrier), ("steel", ImpactSurface.MetalBarrier), ("metal", ImpactSurface.MetalBarrier),
            ("iron", ImpactSurface.MetalBarrier), ("aluminium", ImpactSurface.MetalBarrier), ("aluminum", ImpactSurface.MetalBarrier),
            ("container", ImpactSurface.MetalBarrier), ("cargo", ImpactSurface.MetalBarrier), ("drum", ImpactSurface.MetalBarrier),
            ("truss", ImpactSurface.MetalBarrier), ("pole", ImpactSurface.MetalBarrier), ("lamp", ImpactSurface.MetalBarrier),
            ("hydrant", ImpactSurface.MetalBarrier), ("mailbox", ImpactSurface.MetalBarrier), ("sign", ImpactSurface.MetalBarrier),
            ("rail", ImpactSurface.MetalBarrier), ("barrier", ImpactSurface.MetalBarrier), ("gate", ImpactSurface.MetalBarrier),
            ("crane", ImpactSurface.MetalBarrier), ("trafficlight", ImpactSurface.MetalBarrier),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            known.Clear();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => known.Clear();

        /// <summary>What the other side of <paramref name="collision"/> is made of.</summary>
        public static ImpactSurface Of(Collision collision) => collision != null ? Of(collision.collider) : ImpactSurface.Concrete;

        /// <summary>What <paramref name="collider"/> is made of (see the class summary for the order).</summary>
        public static ImpactSurface Of(Collider collider)
        {
            if (!collider) return ImpactSurface.Concrete;
            if (known.TryGetValue(collider, out var surface)) return surface;
            if (known.Count > 4096) known.Clear();
            surface = Resolve(collider);
            known[collider] = surface;
            return surface;
        }

        static ImpactSurface Resolve(Collider collider)
        {
            var tag = collider.GetComponentInParent<ImpactSurfaceTag>();
            if (tag) return tag.Surface;

            var body = collider.attachedRigidbody;
            if (body && (body.GetComponent<CarController>() || body.GetComponent<Modes.TrafficCar>())) return ImpactSurface.MetalCar;

            // Names: the collider's object, its body's, then what is drawn there.
            if (TryGuess(collider.name, out var surface)) return surface;
            if (body && body.gameObject != collider.gameObject && TryGuess(body.name, out surface)) return surface;
            var renderer = collider.GetComponent<Renderer>();
            if (!renderer) renderer = collider.GetComponentInParent<Renderer>();
            if (!renderer) renderer = collider.GetComponentInChildren<Renderer>();
            if (renderer)
                foreach (var material in renderer.sharedMaterials)
                    if (material && TryGuess(material.name, out surface)) return surface;
            if (collider.sharedMaterial && TryGuess(collider.sharedMaterial.name, out surface)) return surface;
            return ImpactSurface.Concrete;
        }

        /// <summary>The material a name suggests ("Guardrail_Steel" is metal, "Crate_pine" wood), if any word in it is known.</summary>
        /// <remarks>
        /// A word counts at the start of a part of the name only ("Street_lamp" is a lamp, not a tree; "TrafficCone" and
        /// "Tyres" still match): parts are split at anything not a letter or digit and where a capital follows a small letter.
        /// </remarks>
        public static bool TryGuess(string name, out ImpactSurface surface)
        {
            surface = ImpactSurface.Concrete;
            if (string.IsNullOrEmpty(name)) return false;
            var parts = Split(name);
            foreach (var (word, s) in Words)
                foreach (var part in parts)
                {
                    if (!part.StartsWith(word, System.StringComparison.Ordinal)) continue;
                    surface = s;
                    return true;
                }
            return false;
        }

        static readonly List<string> SplitScratch = new();

        static List<string> Split(string name)
        {
            SplitScratch.Clear();
            int start = -1;
            for (int i = 0; i <= name.Length; i++)
            {
                char c = i < name.Length ? name[i] : ' ';
                bool letter = char.IsLetterOrDigit(c);
                bool camel = letter && start >= 0 && char.IsUpper(c) && char.IsLower(name[i - 1]);
                if (start >= 0 && (!letter || camel))
                {
                    SplitScratch.Add(name.Substring(start, i - start).ToLowerInvariant());
                    start = -1;
                }
                if (letter && start < 0) start = i;
            }
            return SplitScratch;
        }

        /// <summary>As <see cref="TryGuess"/>, concrete when nothing in the name is known.</summary>
        public static ImpactSurface Guess(string name) => TryGuess(name, out var surface) ? surface : ImpactSurface.Concrete;
    }
}
