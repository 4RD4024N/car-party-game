using System;
using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>King of the hill's ring as every machine sees it: where it is, where it goes next and when (server clock, 0: not yet)</summary>
    public struct HillRing : IEquatable<HillRing>, INetworkSerializeByMemcpy
    {
        public Vector3 At, Next;
        public float Radius, NextRadius;
        public double MovesAt;
        // the map has more than one spot: the ring is drawn in code and moves
        public bool Roams;

        public bool Valid => Radius > 0f;

        public bool Equals(HillRing o) => At == o.At && Next == o.Next && Radius.Equals(o.Radius) && NextRadius.Equals(o.NextRadius)
                                          && MovesAt.Equals(o.MovesAt) && Roams == o.Roams;
        public override bool Equals(object obj) => obj is HillRing other && Equals(other);
        public override int GetHashCode() => At.GetHashCode() ^ MovesAt.GetHashCode();
    }

    // the ring's spots per map, the move every MoveEvery seconds and its look
    public partial class KingOfTheHillMode
    {
        public const float MoveEvery = 20f, MoveWarn = 3f;

        // spots besides MK_HILL in the model's metres (Hill*.py): x, y from the middle, floor height, ring radius.
        // starts 1 and 3 (their x, y in the script) place the model in the world, whatever the export turned or flipped
        static readonly Dictionary<string, (Vector2 start1, Vector2 start3, Vector4[] spots)> RingSpots = new()
        {
            // big top: the sawdust floor beyond three of the drum's ramps; the cannon stands on the fourth (+x)
            ["Map_Hill_01"] = (Polar(18.5f, 22.5f), Polar(18.5f, 112.5f), new[]
            {
                Spot(Polar(17f, 90f), 0f, 4.5f), Spot(Polar(17f, 180f), 0f, 4.5f), Spot(Polar(17f, 270f), 0f, 4.5f),
            }),
            // cake: tier 1 clear of the first spiral (it runs -75..60 degrees), tier 2 where that spiral lands, between its candles and the second spiral
            ["Map_Hill_02"] = (Polar(21.8f, 22.5f), Polar(21.8f, 112.5f), new[]
            {
                Spot(Polar(20f, 135f), 0f, 3.8f), Spot(Polar(20f, 225f), 0f, 3.8f), Spot(Polar(12f, 288f), 2.5f, 3.5f),
            }),
            // chessboard: 2x2 squares no piece walks and no dais ramp reaches, starts left outside
            ["Map_Hill_03"] = (new Vector2(15f, 0f), new Vector2(0f, 15f), new[]
            {
                Spot(new Vector2(0f, 20f), 0f, 4.5f), Spot(new Vector2(-19f, -19f), 0f, 4.5f),
            }),
            // lighthouse rock: the low shelves past the causeways' feet, clear of the tower, hut, boulders and pools
            ["Map_Hill_04"] = (new Vector2(-16f, 8.5f), new Vector2(-16f, -8.5f), new[]
            {
                Spot(new Vector2(22f, 9f), 0f, 4.5f), Spot(new Vector2(-21f, -9f), 0f, 4.5f),
            }),
        };

        static Vector2 Polar(float r, float degrees) => new(r * Mathf.Cos(degrees * Mathf.Deg2Rad), r * Mathf.Sin(degrees * Mathf.Deg2Rad));
        static Vector4 Spot(Vector2 p, float height, float radius) => new(p.x, p.y, height, radius);

        // host: this round's spots (the first is MK_HILL), the one in use, the next, and when it moves
        readonly List<(Vector3 at, float radius)> spots = new();
        int spot, nextSpot = -1;
        double movesAt;
        Vector3 ringAt;
        float ringRadius;
        bool hasRing;

        static double ServerNow
        {
            get
            {
                var network = NetworkManager.Singleton;
                return network && network.IsListening ? network.ServerTime.Time : Time.timeAsDouble;
            }
        }

        void FindSpots()
        {
            spots.Clear();
            spot = 0;
            nextSpot = -1;
            movesAt = 0;
            hasRing = hill;
            if (!hill) return;
            spots.Add((hill.position, hillRadius));
            UseSpot(0);
            if (arena == null || !arena.center || !RingSpots.TryGetValue(MapScene ?? string.Empty, out var table)) return;
            if (!ModelFrame(arena, table.start1, table.start3, out Vector3 ex, out Vector3 ey))
            {
                Debug.LogWarning($"[CarParty] Taç Kapma: {MapScene} has no MK_SPAWN_1 / MK_SPAWN_3 to place the ring's spots by; the ring stays put.");
                return;
            }
            Physics.SyncTransforms();
            float scale = ex.magnitude;
            Vector3 middle = arena.center.position;
            foreach (var s in table.spots)
            {
                Vector3 at = middle + ex * s.x + ey * s.y + Vector3.up * (s.z * scale);
                if (Fits(at, s.w * scale, out Vector3 floor)) spots.Add((floor, s.w * scale));
                else Debug.LogWarning($"[CarParty] Taç Kapma: ring spot ({s.x:0.#}, {s.y:0.#}) on {MapScene} has no level floor under it; left out.");
            }
        }

        void UseSpot(int index)
        {
            spot = index;
            ringAt = spots[index].at;
            ringRadius = spots[index].radius;
        }

        int PickNextSpot()
        {
            if (spots.Count < 2) return -1;
            int pick = UnityEngine.Random.Range(0, spots.Count - 1);
            return pick >= spot ? pick + 1 : pick;
        }

        void StartRingClock()
        {
            if (spots.Count < 2) return;
            nextSpot = PickNextSpot();
            movesAt = ServerNow + MoveEvery;
            PublishRing();
        }

        void StopRingClock()
        {
            nextSpot = -1;
            movesAt = 0;
            PublishRing();
        }

        // host: time's up, the ring jumps to the lit spot and the next one is chosen
        void TickRing()
        {
            if (nextSpot < 0 || movesAt <= 0 || ServerNow < movesAt) return;
            UseSpot(nextSpot);
            nextSpot = PickNextSpot();
            movesAt = Math.Max(movesAt + MoveEvery, ServerNow + 1.0);
            PublishRing();
        }

        HillRing LocalRing() => !hasRing ? default : new HillRing
        {
            At = ringAt,
            Radius = ringRadius,
            Next = nextSpot >= 0 ? spots[nextSpot].at : ringAt,
            NextRadius = nextSpot >= 0 ? spots[nextSpot].radius : ringRadius,
            MovesAt = movesAt,
            Roams = spots.Count > 1,
        };

        void PublishRing()
        {
            var net = PartyModeNet.Instance;
            if (net && net.IsSpawned) net.SetHillRing(LocalRing());
        }

        /// <summary>The ring now: the host's own, the replicated one on a client</summary>
        HillRing SharedRing
        {
            get
            {
                var gm = GameManager.Instance;
                if (!gm || gm.IsServer) return LocalRing();
                var net = PartyModeNet.Instance;
                return net && net.IsSpawned ? net.HillRing : default;
            }
        }

        /// <summary>Seconds until the ring moves, while its next spot is lit</summary>
        static bool RingMoving(in HillRing ring, out float left)
        {
            left = ring.Valid && ring.MovesAt > 0 ? (float)(ring.MovesAt - ServerNow) : float.MaxValue;
            return left <= MoveWarn && left > 0f && (ring.Next - ring.At).sqrMagnitude > 1f;
        }

        // not "Start": that name is Unity's own
        static Transform SpawnMark(SumoArenaSet.Arena a, int n)
        {
            string name = "MK_SPAWN_" + n;
            foreach (var s in a.spawns)
                if (s && s.name.StartsWith(name) && (s.name.Length == name.Length || !char.IsDigit(s.name[name.Length])))
                    return s;
            return null;
        }

        // the model's x and y axes in the world, from two starts whose model x, y are known
        static bool ModelFrame(SumoArenaSet.Arena a, Vector2 b1, Vector2 b3, out Vector3 ex, out Vector3 ey)
        {
            ex = ey = Vector3.zero;
            var s1 = SpawnMark(a, 1);
            var s3 = SpawnMark(a, 3);
            float det = b1.x * b3.y - b3.x * b1.y;
            if (!s1 || !s3 || Mathf.Abs(det) < 1e-3f) return false;
            Vector3 u1 = s1.position - a.center.position, u3 = s3.position - a.center.position;
            u1.y = u3.y = 0f;
            ex = (u1 * b3.y - u3 * b1.y) / det;
            ey = (u3 * b1.x - u1 * b3.x) / det;
            return ex.sqrMagnitude > 0.01f && ey.sqrMagnitude > 0.01f;
        }

        static readonly RaycastHit[] floorHits = new RaycastHit[16];

        // the highest fixed surface under a point; cars, pieces, balls and other bodies left out
        static bool FloorUnder(Vector3 from, float depth, out float y)
        {
            y = float.MinValue;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, floorHits, depth, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = floorHits[i].collider;
                if (c && !c.attachedRigidbody) y = Mathf.Max(y, floorHits[i].point.y);
            }
            return y > float.MinValue;
        }

        // floor where the script says, and level across the ring: no prop, ramp, edge or drop inside it
        static bool Fits(Vector3 at, float radius, out Vector3 floor)
        {
            floor = at;
            const float Above = 10f, Depth = 16f;
            if (!FloorUnder(at + Vector3.up * Above, Depth, out float y) || Mathf.Abs(y - at.y) > 0.6f) return false;
            foreach (float k in new[] { 0.45f, 0.85f })
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = at + Quaternion.Euler(0f, i * 45f + k * 40f, 0f) * Vector3.forward * (radius * k);
                    if (!FloorUnder(new Vector3(p.x, y + Above, p.z), Depth, out float py) || Mathf.Abs(py - y) > 0.35f) return false;
                }
            floor = new Vector3(at.x, y, at.z);
            return true;
        }

        // the drawn rings: where it is (green), where it goes (green, blinking, the last MoveWarn seconds)
        static readonly Color RingGreen = new(0.2f, 1f, 0.35f, 0.9f);
        Transform ringView;
        MeshFilter ringNow, ringNext;
        Material ringNowMaterial, ringNextMaterial;
        float ringNowBuilt, ringNextBuilt;
        double dingedFor;

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            var ring = SharedRing;
            bool show = gm && gm.IsSpawned && gm.Mode == this && (gm.State == GameState.Countdown || gm.State == GameState.Playing)
                        && ring.Valid && ring.Roams;
            if (!show)
            {
                if (ringView) ringView.gameObject.SetActive(false);
                return;
            }
            if (!ringView) BuildRingView();
            ringView.gameObject.SetActive(true);
            PlaceRing(ringNow, ref ringNowBuilt, ring.At, ring.Radius);
            bool moving = RingMoving(ring, out float left);
            ringNext.gameObject.SetActive(moving);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (moving ? Mathf.Lerp(9f, 22f, 1f - left / MoveWarn) : 0f));
            ArenaKit.SetGlow(ringNowMaterial, RingGreen, moving ? 1f + pulse : 2f);
            if (!moving) return;
            PlaceRing(ringNext, ref ringNextBuilt, ring.Next, ring.NextRadius);
            ArenaKit.SetGlow(ringNextMaterial, new Color(RingGreen.r, RingGreen.g, RingGreen.b, 0.35f + 0.6f * pulse), 1.5f + 2.5f * pulse);
            if (dingedFor != ring.MovesAt)
            {
                dingedFor = ring.MovesAt;
                var local = NetworkPlayer.Local;
                SoundBank.PlayAt(SoundBank.Ding, local ? local.transform.position : ring.Next, 0.7f);
            }
        }

        void BuildRingView()
        {
            // made in the map's scene, so gone with it; the materials are kept
            ringView = new GameObject("HillRingView").transform;
            if (!ringNowMaterial) ringNowMaterial = ArenaKit.Glow(RingGreen, 2f);
            if (!ringNextMaterial) ringNextMaterial = ArenaKit.Glow(RingGreen, 2f);
            ringNow = RingPart("Ring", ringNowMaterial);
            ringNext = RingPart("NextRing", ringNextMaterial);
            ringNowBuilt = ringNextBuilt = 0f;
        }

        MeshFilter RingPart(string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(ringView, false);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.AddComponent<MeshFilter>();
        }

        static void PlaceRing(MeshFilter part, ref float built, Vector3 at, float radius)
        {
            if (Mathf.Abs(built - radius) > 0.01f)
            {
                if (part.sharedMesh) Destroy(part.sharedMesh);
                part.sharedMesh = RingMesh(radius);
                built = radius;
            }
            part.transform.SetPositionAndRotation(at, Quaternion.identity);
        }

        // a thick band on the floor and a low wall round its edge, both faces of each
        static Mesh RingMesh(float radius)
        {
            const int Segments = 72;
            const float Band = 0.6f, Lift = 0.07f, Wall = 0.5f, Sink = 0.2f;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3, i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            float inner = Mathf.Max(0.2f, radius - Band);
            for (int k = 0; k < Segments; k++)
            {
                float a0 = 2f * Mathf.PI * k / Segments, a1 = 2f * Mathf.PI * (k + 1) / Segments;
                Vector3 d0 = new(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Quad(d0 * inner + Vector3.up * Lift, d0 * radius + Vector3.up * Lift, d1 * radius + Vector3.up * Lift, d1 * inner + Vector3.up * Lift);
                Quad(d0 * radius - Vector3.up * Sink, d0 * radius + Vector3.up * Wall, d1 * radius + Vector3.up * Wall, d1 * radius - Vector3.up * Sink);
            }
            var mesh = new Mesh { name = "HillRing" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            // unlit: normals only keep the mesh well formed
            var normals = new Vector3[vertices.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        void OnDestroy()
        {
            if (ringView) Destroy(ringView.gameObject);
            if (ringNowMaterial) Destroy(ringNowMaterial);
            if (ringNextMaterial) Destroy(ringNextMaterial);
        }
    }
}
