using System.Collections.Generic;
using CarParty.Core;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What SAVAŞ YARIŞI's "Pamukkale Travertenleri" (Map_Combat_Travertine) does beyond the race itself.
    /// <list type="bullet">
    /// <item>The host: a car in a pool's water for a moment is put back at its last gate (the race's own reset), and so is
    /// a car thrown off the route, far from the road or well under it, long before the race's fall height would catch it.</item>
    /// <item>Every machine: a splash where a car goes in, steam rising off the pools, glints on the water, paragliders
    /// circling the valley, the sky dome kept round the camera. None of this touches a car, so none of it is synchronised.</item>
    /// </list>
    /// All its numbers come from the model's markers (see PrototypeBuilder.CombatTravertine).
    /// </summary>
    public class CombatTravertineShow : MonoBehaviour
    {
        const float WetDelay = 0.35f;       // s in the water before it counts (a wheel over the edge does not)
        const float WaterClearance = 0.4f;  // m over the surface a car's middle still counts as in it
        const float OffRoute = 38f;         // m from the road's middle: further than the widest pool reaches
        const float BelowRoad = 6f;         // m under the nearest road: falling
        const float CheckEvery = 0.1f;
        const float SplashTime = 0.8f;
        const float GliderRadius = 70f, GliderSpeed = 6f;

        [Tooltip("Every pool's outline in turn (world, flat on x/z); poolStarts says where each one begins.")]
        [SerializeField] Vector3[] poolPoints = System.Array.Empty<Vector3>();
        [SerializeField] int[] poolStarts = System.Array.Empty<int>();
        [SerializeField] float[] poolSurfaces = System.Array.Empty<float>();
        [Tooltip("The road's middle: the bots' line and the causeway.")]
        [SerializeField] Vector3[] route = System.Array.Empty<Vector3>();
        [SerializeField] Transform[] steam = System.Array.Empty<Transform>();
        [SerializeField] Transform[] glints = System.Array.Empty<Transform>();
        [SerializeField] Transform[] splashes = System.Array.Empty<Transform>();
        [SerializeField] Transform[] gliders = System.Array.Empty<Transform>();
        [SerializeField] Transform sky;

        readonly Dictionary<NetworkPlayer, float> wetSince = new();
        readonly HashSet<NetworkPlayer> inWater = new();
        readonly List<NetworkPlayer> gone = new();
        static readonly RaycastHit[] GroundHits = new RaycastHit[8];

        Rect[] poolBounds;
        Vector3[] steamPlace, steamScale, glintScale, splashScale, gliderCentre;
        Quaternion[] glintTurn, gliderTurn;
        float[] splashStart;
        Vector3[] splashFrom;
        int nextSplash;
        float nextCheck;

        public void Configure(Vector3[] poolPoints, int[] poolStarts, float[] poolSurfaces, Vector3[] route, Transform[] steam, Transform[] glints,
            Transform[] splashes, Transform[] gliders, Transform sky)
        {
            this.poolPoints = poolPoints;
            this.poolStarts = poolStarts;
            this.poolSurfaces = poolSurfaces;
            this.route = route;
            this.steam = steam;
            this.glints = glints;
            this.splashes = splashes;
            this.gliders = gliders;
            this.sky = sky;
        }

        void Awake()
        {
            poolBounds = new Rect[poolSurfaces.Length];
            for (int i = 0; i < poolBounds.Length; i++)
            {
                Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
                for (int k = poolStarts[i]; k < PoolEnd(i); k++)
                {
                    min = Vector2.Min(min, new Vector2(poolPoints[k].x, poolPoints[k].z));
                    max = Vector2.Max(max, new Vector2(poolPoints[k].x, poolPoints[k].z));
                }
                poolBounds[i] = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }

            steamPlace = new Vector3[steam.Length];
            steamScale = new Vector3[steam.Length];
            for (int i = 0; i < steam.Length; i++)
            {
                steamPlace[i] = steam[i].position;
                steamScale[i] = steam[i].localScale;
            }
            glintScale = new Vector3[glints.Length];
            glintTurn = new Quaternion[glints.Length];
            for (int i = 0; i < glints.Length; i++)
            {
                glintScale[i] = glints[i].localScale;
                glintTurn[i] = glints[i].rotation;
            }
            splashScale = new Vector3[splashes.Length];
            splashStart = new float[splashes.Length];
            splashFrom = new Vector3[splashes.Length];
            for (int i = 0; i < splashes.Length; i++)
            {
                splashScale[i] = splashes[i].localScale;
                splashStart[i] = -1f;
                splashes[i].gameObject.SetActive(false);
            }
            gliderCentre = new Vector3[gliders.Length];
            gliderTurn = new Quaternion[gliders.Length];
            for (int i = 0; i < gliders.Length; i++)
            {
                gliderCentre[i] = gliders[i].position;
                gliderTurn[i] = gliders[i].rotation;
            }
        }

        int PoolEnd(int pool) => pool + 1 < poolStarts.Length ? poolStarts[pool + 1] : poolPoints.Length;

        void Update()
        {
            AnimateWater();
            AnimateGliders();
            AnimateSplashes();
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckEvery;
            WatchCars();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (sky && cam) sky.position = new Vector3(cam.transform.position.x, sky.position.y, cam.transform.position.z);
        }

        // ================= The cars =================

        void WatchCars()
        {
            var gm = GameManager.Instance;
            var network = NetworkManager.Singleton;
            bool host = network && network.IsServer && gm && gm.IsSpawned && gm.State == GameState.Playing;
            var race = host ? gm.Mode as RaceMode : null;

            foreach (var player in NetworkPlayer.All)
            {
                if (!player || !player.IsInWorld) continue;
                bool wet = InWater(player, out float surface);
                if (wet && inWater.Add(player)) Splash(player.transform.position, surface);
                else if (!wet) inWater.Remove(player);

                if (!race || player.TeleportPending) continue;
                if (OffTheRoute(player.transform.position))
                {
                    PutBack(race, player);
                    continue;
                }
                if (!wet)
                {
                    wetSince.Remove(player);
                    continue;
                }
                if (!wetSince.TryGetValue(player, out float since)) wetSince[player] = Time.time;
                else if (Time.time - since >= WetDelay) PutBack(race, player);
            }

            // Cars that left the game.
            gone.Clear();
            foreach (var player in wetSince.Keys)
                if (!player) gone.Add(player);
            foreach (var player in gone) wetSince.Remove(player);
            inWater.RemoveWhere(p => !p);
        }

        void PutBack(RaceMode race, NetworkPlayer player)
        {
            wetSince.Remove(player);
            race.OnRespawnRequested(player);
        }

        bool InWater(NetworkPlayer player, out float surface)
        {
            surface = 0f;
            Vector3 p = player.transform.position;
            for (int i = 0; i < poolSurfaces.Length; i++)
            {
                if (!poolBounds[i].Contains(new Vector2(p.x, p.z))) continue;
                surface = poolSurfaces[i];
                if (p.y > surface + WaterClearance || !InOutline(i, p) || OnDryGround(player, p, surface)) continue;
                return true;
            }
            return false;
        }

        bool InOutline(int pool, Vector3 p)
        {
            bool inside = false;
            int start = poolStarts[pool], end = PoolEnd(pool);
            for (int a = start, b = end - 1; a < end; b = a++)
            {
                Vector3 pa = poolPoints[a], pb = poolPoints[b];
                if (pa.z > p.z != pb.z > p.z && p.x < (pb.x - pa.x) * (p.z - pa.z) / (pb.z - pa.z) + pa.x) inside = !inside;
            }
            return inside;
        }

        // The road beside the pool, a rim, the island: all stand at or over the water; only the pool's bed lies under it.
        static bool OnDryGround(NetworkPlayer player, Vector3 p, float surface)
        {
            var body = player.Car ? player.Car.Body : null;
            int count = Physics.RaycastNonAlloc(p + Vector3.up * 0.6f, Vector3.down, GroundHits, 2f, ~(1 << Networking.NetworkProp.PropLayer), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = GroundHits[i];
                if (body && hit.collider.attachedRigidbody == body) continue;
                if (hit.point.y >= surface - 0.05f) return true;
            }
            return false;
        }

        bool OffTheRoute(Vector3 p)
        {
            if (route.Length == 0) return false;
            float best = float.MaxValue, roadY = 0f;
            foreach (var point in route)
            {
                float dx = point.x - p.x, dz = point.z - p.z, d = dx * dx + dz * dz;
                if (d >= best) continue;
                best = d;
                roadY = point.y;
            }
            return best > OffRoute * OffRoute || p.y < roadY - BelowRoad;
        }

        // ================= The show =================

        void Splash(Vector3 at, float surface)
        {
            if (splashes.Length == 0) return;
            at.y = surface + 0.2f;
            for (int k = 0; k < 3; k++)
            {
                int i = nextSplash;
                nextSplash = (nextSplash + 1) % splashes.Length;
                float a = k * 2.1f + at.x;
                splashFrom[i] = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.9f;
                splashStart[i] = Time.time + k * 0.06f;
                splashes[i].position = splashFrom[i];
                splashes[i].localScale = splashScale[i] * 0.01f;
                splashes[i].gameObject.SetActive(true);
            }
        }

        void AnimateSplashes()
        {
            for (int i = 0; i < splashes.Length; i++)
            {
                if (splashStart[i] < 0f) continue;
                float t = (Time.time - splashStart[i]) / SplashTime;
                if (t >= 1f)
                {
                    splashStart[i] = -1f;
                    splashes[i].gameObject.SetActive(false);
                    continue;
                }
                t = Mathf.Max(0f, t);
                splashes[i].position = splashFrom[i] + Vector3.up * (t * (3.4f - 2.6f * t));
                splashes[i].localScale = splashScale[i] * (Mathf.Sin(Mathf.PI * t) * (1f + t) + 0.01f);
            }
        }

        void AnimateWater()
        {
            float now = Time.time;
            for (int i = 0; i < steam.Length; i++)
            {
                float t = Mathf.Repeat(now * 0.17f + i * 0.37f, 1f);
                steam[i].position = steamPlace[i] + new Vector3(Mathf.Sin(now * 0.3f + i) * 0.5f * t, t * 3.6f, 0f);
                steam[i].localScale = steamScale[i] * ((0.45f + 1.05f * t) * Mathf.Sin(Mathf.PI * t) + 0.01f);
            }
            for (int i = 0; i < glints.Length; i++)
            {
                float s = Mathf.Max(0f, Mathf.Sin(now * 1.5f + i * 2.399f));
                s *= s * s;
                glints[i].localScale = glintScale[i] * (s + 0.01f);
                glints[i].rotation = Quaternion.Euler(0f, i * 47f + now * 14f, 0f) * glintTurn[i];
            }
        }

        void AnimateGliders()
        {
            float now = Time.time;
            for (int i = 0; i < gliders.Length; i++)
            {
                float direction = i % 2 == 0 ? 1f : -1f;
                float a = direction * now * GliderSpeed / GliderRadius + i * 1.7f;
                var along = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * direction;
                gliders[i].position = gliderCentre[i] + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * GliderRadius
                                      + Vector3.up * (Mathf.Sin(now * 0.12f + i) * 6f);
                gliders[i].rotation = Quaternion.LookRotation(along, Vector3.up) * Quaternion.Euler(0f, 0f, -direction * 14f) * gliderTurn[i];
            }
        }
    }
}
