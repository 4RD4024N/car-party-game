using System;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The set of sumo arenas (SumoArenas.fbx, one ARENA_ root each): their centres, starts, floor height and the
    /// King of the Hill ring where they have one. Sumo and King of the Hill pick one per round, never the same twice
    /// in a row.
    /// </summary>
    public class SumoArenaSet : MonoBehaviour
    {
        [Serializable]
        public class Arena
        {
            public string name;
            public Transform center;
            public Transform[] spawns = Array.Empty<Transform>();
            [Tooltip("King of the Hill ring centre; none = no ring in this arena.")]
            public Transform hill;
            public float hillRadius = 4.5f;

            /// <summary>The lowest surface cars stand on (the arena's floor).</summary>
            public float FloorY => center ? center.position.y : 0f;

            public Pose SpawnPose(int slot, float lift)
            {
                if (spawns.Length == 0) return new Pose(center.position + Vector3.up * (lift + 0.3f), Quaternion.identity);
                var spawn = spawns[Mathf.Abs(slot) % spawns.Length];
                var forward = Vector3.ProjectOnPlane(spawn.forward, Vector3.up);
                return new Pose(spawn.position + Vector3.up * lift,
                    forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity);
            }
        }

        [SerializeField] Arena[] arenas = Array.Empty<Arena>();

        Arena lastPicked;

        public int Count => arenas.Length;
        public System.Collections.Generic.IReadOnlyList<Arena> Arenas => arenas;

        /// <summary>A random arena (with a ring if asked), not the one picked last time if there's another.</summary>
        public Arena Pick(bool needHill)
        {
            var candidates = Array.FindAll(arenas, a => a.center && (!needHill || a.hill));
            if (candidates.Length == 0) return null;
            var pool = candidates.Length > 1 ? Array.FindAll(candidates, a => a != lastPicked) : candidates;
            lastPicked = pool[UnityEngine.Random.Range(0, pool.Length)];
            return lastPicked;
        }
    }
}
