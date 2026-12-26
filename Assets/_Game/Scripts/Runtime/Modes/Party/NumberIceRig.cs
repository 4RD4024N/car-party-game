using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>The frozen lake's looks-only life on each machine's own clock: falling snow, slabs breaking up as they go, rings and spray where something falls in.</summary>
    public class NumberIceRig : MonoBehaviour
    {
        const int Rings = 14;
        const int ChunksPerSlab = 7, SprayPerSlab = 4;
        const float SoundEvery = 0.07f;
        static readonly Color Ice = new(0.62f, 0.86f, 0.94f), Foam = new(0.8f, 0.93f, 1f, 0.5f);

        sealed class Ring
        {
            public Transform Shape;
            public Material Look;
            public float Started, Life, Reach;
        }

        readonly List<Ring> rings = new();
        readonly Dictionary<NetworkPlayer, float> carHeights = new();
        GameObject[] cells;
        bool[] standing;
        Vector3 middle;
        float water, nextSound;
        int nextRing;
        ParticleSystem chunks, spray;
        Material flake;

        public void Begin(Vector3 centre, float waterTop, GameObject[] floor)
        {
            middle = centre;
            water = waterTop;
            cells = floor;
            standing = new bool[floor.Length];
            for (int i = 0; i < Rings; i++)
            {
                // each on its own rung: overlaps never share a plane
                var shape = ArenaKit.Place(transform, "NumberIceRipple", new Vector3(centre.x, waterTop + 0.03f + i * 0.004f, centre.z), Quaternion.identity);
                if (!shape) break;
                var look = ArenaKit.Glow(Foam, 1f);
                foreach (var r in shape.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = look;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                shape.SetActive(false);
                rings.Add(new Ring { Shape = shape.transform, Look = look });
            }
            chunks = System("IceChunks", 700);
            var main = chunks.main;
            main.gravityModifier = 1.5f;
            main.startRotation3D = true;
            var turn = chunks.rotationOverLifetime;
            turn.enabled = true;
            turn.separateAxes = true;
            turn.x = turn.y = turn.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
            var drawn = chunks.GetComponent<ParticleSystemRenderer>();
            drawn.renderMode = ParticleSystemRenderMode.Mesh;
            drawn.mesh = Chunk();
            drawn.sharedMaterial = ArenaKit.Lit(Ice);
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            chunks.Play();
            spray = System("IceSpray", 240);
            if (FxLibrary.Dress(spray, FxKind.Smoke)) spray.Play();
            else spray = null;
            Snowfall();
        }

        static Mesh chunk;

        // a flat splinter with six corners
        static Mesh Chunk()
        {
            if (chunk) return chunk;
            Vector2[] rim = { new(0.5f, 0.05f), new(0.15f, 0.42f), new(-0.36f, 0.3f), new(-0.5f, -0.12f), new(-0.08f, -0.4f), new(0.36f, -0.3f) };
            var points = new List<Vector3>();
            var faces = new List<int>();
            int n = rim.Length;
            for (int side = 0; side < 2; side++)
            {
                int from = points.Count;
                float y = side == 0 ? 0.13f : -0.13f;
                foreach (var p in rim) points.Add(new Vector3(p.x, y, p.y));
                for (int i = 1; i < n - 1; i++) faces.AddRange(side == 0 ? new[] { from, from + i + 1, from + i } : new[] { from, from + i, from + i + 1 });
            }
            for (int i = 0; i < n; i++)
            {
                Vector2 a = rim[i], b = rim[(i + 1) % n];
                int from = points.Count;
                points.AddRange(new Vector3[] { new(a.x, 0.13f, a.y), new(b.x, 0.13f, b.y), new(b.x, -0.13f, b.y), new(a.x, -0.13f, a.y) });
                faces.AddRange(new[] { from, from + 1, from + 2, from, from + 2, from + 3 });
            }
            chunk = new Mesh { name = "IceChunk", hideFlags = HideFlags.DontSave };
            chunk.SetVertices(points);
            chunk.SetTriangles(faces, 0);
            chunk.RecalculateNormals();
            chunk.RecalculateBounds();
            return chunk;
        }

        ParticleSystem System(string name, int most)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.maxParticles = most;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            return system;
        }

        // big slow flakes over the lake
        void Snowfall()
        {
            var snow = System("Snowfall", 700);
            snow.transform.position = middle + Vector3.up * 20f;
            var main = snow.main;
            main.startLifetime = 16f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.prewarm = true;
            main.loop = true;
            var shape = snow.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(110f, 1f, 110f);
            var emission = snow.emission;
            emission.enabled = true;
            emission.rateOverTime = 42f;
            var drift = snow.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = new ParticleSystem.MinMaxCurve(-0.5f, 0.9f);
            drift.y = new ParticleSystem.MinMaxCurve(-1.6f, -1.1f);
            drift.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            flake = ArenaKit.Fade(new Color(0.85f, 0.93f, 1f, 0.8f));
            var drawn = snow.GetComponent<ParticleSystemRenderer>();
            if (!FxLibrary.Dress(snow, FxKind.Blob)) drawn.sharedMaterial = flake;
            // the library's sphere with its shadows cost over 4 million triangles a frame
            else if (drawn.renderMode == ParticleSystemRenderMode.Mesh) drawn.mesh = ArenaWeather.Flake;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            snow.Play();
        }

        void Update()
        {
            if (cells == null) return;
            for (int i = 0; i < cells.Length; i++)
            {
                bool now = cells[i] && cells[i].activeSelf;
                if (standing[i] && !now) Break(cells[i].transform.position);
                standing[i] = now;
            }
            foreach (var ring in rings) Spread(ring);
            WatchCars();
        }

        void Break(Vector3 at)
        {
            for (int k = 0; k < ChunksPerSlab; k++)
            {
                float a = (k + Random.value) / ChunksPerSlab * Mathf.PI * 2f, r = Random.Range(0.4f, 2.1f);
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                chunks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + way * r + Vector3.up * 0.3f,
                    velocity = way * Random.Range(0.3f, 1.6f) + Vector3.up * Random.Range(0.5f, 2.6f),
                    startSize = Random.Range(0.9f, 2f),
                    startLifetime = Random.Range(0.7f, 0.95f),
                    startColor = Color.white,
                    rotation3D = new Vector3(Random.Range(-25f, 25f), Random.Range(0f, 360f), Random.Range(-25f, 25f)),
                }, 1);
            }
            Spray(at, SprayPerSlab, 1f);
            StartRing(at, 1.5f, 8f);
            if (Time.time < nextSound) return;
            nextSound = Time.time + SoundEvery;
            SoundBank.PlayAt(Random.value < 0.5f ? SoundBank.Glass : SoundBank.Crunch, at, 0.4f);
        }

        void Spray(Vector3 at, int many, float size)
        {
            if (!spray) return;
            for (int k = 0; k < many; k++)
                spray.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(at.x + Random.Range(-1.6f, 1.6f), water + 0.2f, at.z + Random.Range(-1.6f, 1.6f)),
                    velocity = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(1.4f, 3.4f) * size, Random.Range(-0.8f, 0.8f)),
                    startSize = Random.Range(1.2f, 2.4f) * size,
                    startLifetime = Random.Range(0.6f, 1.1f),
                    startColor = Foam,
                }, 1);
        }

        void StartRing(Vector3 at, float life, float reach)
        {
            if (rings.Count == 0) return;
            var ring = rings[nextRing];
            nextRing = (nextRing + 1) % rings.Count;
            ring.Shape.position = new Vector3(at.x, ring.Shape.position.y, at.z);
            ring.Started = Time.time;
            ring.Life = life;
            ring.Reach = reach;
            ring.Shape.gameObject.SetActive(true);
        }

        void Spread(Ring ring)
        {
            if (!ring.Shape || !ring.Shape.gameObject.activeSelf) return;
            float t = (Time.time - ring.Started) / Mathf.Max(0.01f, ring.Life);
            if (t >= 1f)
            {
                ring.Shape.gameObject.SetActive(false);
                return;
            }
            // the model is 2 m wide
            float width = Mathf.Lerp(1f, ring.Reach, 1f - (1f - t) * (1f - t)) * 0.5f;
            ring.Shape.localScale = new Vector3(width, 1f, width);
            ArenaKit.SetColor(ring.Look, new Color(Foam.r, Foam.g, Foam.b, Foam.a * (1f - t) * (1f - t)));
        }

        void WatchCars()
        {
            foreach (var player in NetworkPlayer.All)
            {
                if (!player) continue;
                float y = player.transform.position.y;
                bool known = carHeights.TryGetValue(player, out float last);
                carHeights[player] = y;
                if (!known || !player.IsInWorld || player.TeleportPending) continue;
                if (last <= water + 0.8f || y > water + 0.8f || last - y > 8f) continue;
                Vector3 at = player.transform.position;
                CarParty.Fx.FxBursts.Water(new Vector3(at.x, water + 0.1f, at.z), 4.6f, player.Car ? player.Car.Velocity : default);
                StartRing(at, 1.1f, 7f);
                StartRing(at, 1.8f, 12f);
                StartRing(at, 2.6f, 17f);
                SoundBank.PlayBig(SoundBank.Splat, at, 0.8f, 30f, 200f);
            }
        }

        void OnDestroy()
        {
            foreach (var ring in rings) if (ring.Look) Destroy(ring.Look);
            if (flake) Destroy(flake);
        }
    }
}
