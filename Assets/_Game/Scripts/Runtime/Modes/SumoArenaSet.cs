using System;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The sumo arenas (SumoArenas.fbx, one ARENA_ root each): centres, starts, floor height and optional hill ring.</summary>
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

            public float FloorY => center ? center.position.y : 0f;

            public Pose SpawnPose(int slot, float lift)
            {
                if (spawns.Length == 0) return new Pose(center.position + Vector3.up * (lift + 0.3f), Quaternion.identity);
                // more cars than starts: the rest share the ring between them
                return SpawnSpots.Among(spawns, slot, lift, center ? center.position : (Vector3?)null);
            }
        }

        [SerializeField] Arena[] arenas = Array.Empty<Arena>();

        Arena lastPicked;

        public int Count => arenas.Length;
        public System.Collections.Generic.IReadOnlyList<Arena> Arenas => arenas;

        /// <summary>A random arena, not the last one picked if there's another.</summary>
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
