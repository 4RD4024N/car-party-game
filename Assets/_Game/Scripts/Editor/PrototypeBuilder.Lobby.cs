using System.Linq;
using CarParty.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The room's lobby (Assets/_Game/Art/Lobby/Lobby.fbx, made in Blender, see ArtSource/Lobby): the park where everyone in
    /// a room free-roams between matches (plaza, pool, kart track, stunt park, kick-about pitch, sumo ring). Set up by the
    /// same name prefixes as the city and arenas; its MK_LOBBY_SPAWN_ markers become the GameManager's room spawns.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string LobbyModelPath = Root + "/Art/Lobby/Lobby.fbx";
        /// <summary>Where the lobby's MK_LOBBY_CENTER goes: south of the playground, clear of the stadium and the coast track.</summary>
        static readonly Vector3 LobbyOrigin = new(0f, 0f, -600f);

        /// <summary>
        /// Puts the lobby into the existing Playground scene (keeping everything else): replaces a previous lobby and the
        /// old spawn line, and sends players there when they create or join a room.
        /// </summary>
        [MenuItem("Car Party/Add Lobby To Playground")]
        public static void AddLobbyToPlayground()
        {
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects().Where(r => r.name is "Lobby" or "LobbySpawnPoints").ToList())
                Object.DestroyImmediate(root);

            var gameManager = Object.FindFirstObjectByType<GameManager>();
            if (!gameManager)
            {
                Debug.LogError("[CarParty] The Playground scene has no GameManager.");
                return;
            }
            var lobby = BuildLobby();
            ConfigureLobby(gameManager, lobby.spawns, lobby.fallY);
            SaveWithNetworkIds(scene, PlaygroundScenePath);
        }

        /// <summary>The lobby model at <see cref="LobbyOrigin"/> with its room spawns and its ball.</summary>
        static (Transform[] spawns, float fallY) BuildLobby()
        {
            var root = InstantiatePrefixedModel(LobbyModelPath, "Lobby", LobbyOrigin).transform;

            var spawnRoot = new GameObject("LobbySpawnPoints").transform;
            spawnRoot.SetParent(root, false);
            var spawns = FindAllPrefixed(root, "MK_LOBBY_SPAWN_").Select((m, i) => SpawnAbove(m, spawnRoot, $"LobbySpawn_{i + 1}", 0.3f)).ToArray();

            var ballSpawn = FindPrefixed(root, "MK_BALL_SPAWN");
            if (ballSpawn)
            {
                var ball = CreateFootballBall(ballSpawn.position);
                ball.name = "LobbyBall"; // "Ball" is the stadium's
                ball.transform.SetParent(root, true);
            }

            var fall = FindPrefixed(root, "MK_FALL_Y");
            float fallY = fall ? fall.position.y : LobbyOrigin.y - 10f;
            Debug.Log($"[CarParty] Lobby at {LobbyOrigin}: {spawns.Length} spawns, ball {(ballSpawn ? "yes" : "no")}, falls below {fallY:0.0}");
            if (spawns.Length == 0) Debug.LogWarning("[CarParty] The lobby has no MK_LOBBY_SPAWN_ markers.");
            return (spawns, fallY);
        }

        /// <summary>Room spawns and the height below which a car in the room is put back.</summary>
        static void ConfigureLobby(GameManager gameManager, Transform[] spawns, float fallY)
        {
            var so = new SerializedObject(gameManager);
            AssignArray(so.FindProperty("lobbySpawnPoints"), spawns);
            so.FindProperty("lobbyRespawnHeight").floatValue = fallY;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
