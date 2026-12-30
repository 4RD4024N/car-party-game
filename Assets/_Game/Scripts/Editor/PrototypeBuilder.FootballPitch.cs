using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    // what a pitch built elsewhere (PitchGen) needs of the game: its place, ball, starts, links to the mode
    public static partial class PrototypeBuilder
    {
        /// <summary>Football's maps built from the shared pitch kit, in the mode's list order.</summary>
        static readonly string[] FootballKitScenes = { "Map_Pitch_Stadium", "Map_Pitch_Beach", "Map_Pitch_Street", "Map_Pitch_Fjord" };

        public static Vector3 PitchCentre => FootballFieldCenter;

        /// <summary>FootballMode's frame of the field: +X from the red goal to the blue one.</summary>
        public static readonly Quaternion PitchTurn = Quaternion.Euler(0f, 180f, 0f);

        /// <summary>The frame, ball, starts and kill volume under a pitch's root, linked to the mode. <paramref name="starts"/>: x and z in the root's frame.</summary>
        public static void PitchGame(Transform root, Vector2[] starts)
        {
            var frame = new GameObject("FootballField").transform;
            frame.SetParent(root, false);
            var ball = CreateFootballBall(root.TransformPoint(Vector3.up * 2.5f));
            ball.transform.SetParent(root, true);
            var spawnRoot = new GameObject("FootballSpawnPoints").transform;
            var spawns = starts.Select((p, i) =>
            {
                var t = new GameObject($"Spawn_{i + 1}").transform;
                t.SetParent(spawnRoot, false);
                t.SetPositionAndRotation(root.TransformPoint(new Vector3(p.x, 0.6f, p.y)), root.rotation * Quaternion.LookRotation(new Vector3(-p.x, 0f, -p.y)));
                return t;
            }).ToArray();
            FootballKillVolume(root, root.position);
            string component = $"{typeof(FootballMode).FullName}, {typeof(FootballMode).Assembly.GetName().Name}";
            new GameObject("MapLinks").AddComponent<MapLinks>().SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "spawnPoints", array = true, values = spawns.Cast<Object>().ToArray() },
                new() { target = "GameSystems", component = component, field = "field", values = new Object[] { frame } },
                new() { target = "GameSystems", component = component, field = "ball", values = new Object[] { ball } },
            });
        }

        public static void SavePitch(UnityEngine.SceneManagement.Scene scene, string name) => SaveWithNetworkIds(scene, FootballMapPath(name));

        /// <summary>The pitch's numbers (AuditFootballMaps) for one map.</summary>
        public static void AuditPitch(string scene)
        {
            var mode = Physics.simulationMode;
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.simulationMode = SimulationMode.Script;
            Physics.queriesHitBackfaces = true;
            try
            {
                AuditFootballMap(scene);
            }
            finally
            {
                Physics.simulationMode = mode;
                Physics.queriesHitBackfaces = backfaces;
            }
        }
    }
}
