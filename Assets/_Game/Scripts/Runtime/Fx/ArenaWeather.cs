using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// Arena-wide weather from the effects' particles: snow and lava embers. Looks only, nothing networked.
    /// </summary>
    public static class ArenaWeather
    {
        static Material snowMaterial, mistMaterial;

        public static GameObject Snow(Transform parent, Vector3 top, Vector3 size, float rate = 180f) =>
            Wear(Drift("Snowfall", FxKind.Blob, parent, top, size, rate), ref snowMaterial, "FxSnow",
                ("_Gloss", 0.15f), ("_Glint", 0.6f), ("_Reflect", 0f), ("_Wrap", 0.9f), ("_Emission", 0.18f));

        /// <summary>The same drift as soft see-through puffs for mist and foam (snow's solid flakes ignore alpha).</summary>
        public static GameObject Mist(Transform parent, Vector3 top, Vector3 size, float rate = 10f) =>
            Wear(Drift("Mist", FxKind.Smoke, parent, top, size, rate), ref mistMaterial, "FxMist",
                ("_Erosion", 0.3f), ("_ErosionSoft", 0.5f), ("_SoftDistance", 2.5f), ("_Warp", 0.08f), ("_NoiseScroll", 0.05f),
                ("_Bump", 0.35f), ("_Wrap", 0.9f));

        // the library's material with a look of its own: snow matt and soft-lit, not a wet drop; mist whole and melting into
        // the ground, not torn like smoke. One copy for every fall of it; nothing changes on a material without these settings.
        static GameObject Wear(GameObject weather, ref Material material, string name, params (string property, float value)[] look)
        {
            if (!weather) return weather;
            var renderer = weather.GetComponent<ParticleSystemRenderer>();
            if (!material && renderer.sharedMaterial && renderer.sharedMaterial.HasProperty(look[0].property))
            {
                material = new Material(renderer.sharedMaterial) { name = name };
                foreach (var (property, value) in look) material.SetFloat(property, value);
            }
            if (material) renderer.sharedMaterial = material;
            return weather;
        }

        static GameObject Drift(string name, FxKind kind, Transform parent, Vector3 top, Vector3 size, float rate)
        {
            var ps = Make(name, parent, top, kind, 3000);
            if (!ps) return null;
            var main = ps.main;
            main.startLifetime = 14f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new Color(0.97f, 0.98f, 1f);
            main.gravityModifier = 0.025f;
            Area(ps, size);
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.15f;
            noise.scrollSpeed = 0.1f;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            ps.Play();
            return ps.gameObject;
        }

        /// <summary>Blows the weather along wind (m/s) with gusts; the box moves upwind so flakes still fall over their ground.</summary>
        public static void Wind(GameObject weather, Vector3 wind)
        {
            if (!weather || !weather.TryGetComponent(out ParticleSystem ps)) return;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(wind.x * 0.7f, wind.x * 1.3f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.z = new ParticleSystem.MinMaxCurve(wind.z * 0.7f, wind.z * 1.3f);
            var noise = ps.noise;
            noise.strength = 0.9f;
            float life = ps.main.startLifetime.constantMax;
            weather.transform.position -= new Vector3(wind.x, 0f, wind.z) * (life * 0.5f);
            ps.Clear();
            ps.Simulate(ps.main.duration, true, true);
            ps.Play();
        }

        public static GameObject Embers(Transform parent, Vector3 surface, Vector3 size, float rate = 60f)
        {
            var ps = Make("Embers", parent, surface, FxKind.Spark, 900);
            if (!ps) return null;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.85f, 0.35f));
            main.gravityModifier = -0.04f;
            Area(ps, size);
            var shape = ps.shape;
            shape.rotation = Vector3.zero;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            velocity.y = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            ps.Play();
            return ps.gameObject;
        }

        static ParticleSystem Make(string name, Transform parent, Vector3 position, FxKind kind, int max)
        {
            if (!FxLibrary.Instance) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!FxLibrary.Dress(ps, kind))
            {
                Object.Destroy(go);
                return null;
            }
            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            // Flakes, ash and bubbles are far too small to cast a shadow anyone sees (the blob is a mesh: each one did).
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // A few pixels across: the library's blob (the built-in sphere, 768 triangles) cost thousands of flakes 2 million
            // triangles rebuilt every frame; 80 look the same.
            if (renderer.renderMode == ParticleSystemRenderMode.Mesh && kind == FxKind.Blob) renderer.mesh = Flake;
            main.prewarm = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            return ps;
        }

        static Mesh flake;

        // once-divided icosahedron, radius 0.5 like the built-in sphere it stands in for
        static Mesh Flake
        {
            get
            {
                if (flake) return flake;
                float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
                var verts = new System.Collections.Generic.List<Vector3>
                {
                    new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t),
                    new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
                };
                int[] faces =
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
                };
                var mids = new System.Collections.Generic.Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mids.TryGetValue(key, out int m)) return m;
                    verts.Add((verts[a] + verts[b]) * 0.5f);
                    return mids[key] = verts.Count - 1;
                }
                var tris = new System.Collections.Generic.List<int>(faces.Length * 4);
                for (int i = 0; i < faces.Length; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    tris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                var normals = new Vector3[verts.Count];
                for (int i = 0; i < verts.Count; i++)
                {
                    normals[i] = verts[i].normalized;
                    verts[i] = normals[i] * 0.5f;
                }
                // Unity's front faces: Cross(b - a, c - a) points out
                for (int i = 0; i < tris.Count; i += 3)
                {
                    Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                    if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
                }
                flake = new Mesh { name = "Flake" };
                flake.SetVertices(verts);
                flake.SetNormals(normals);
                flake.SetTriangles(tris, 0);
                flake.RecalculateBounds();
                return flake;
            }
        }

        static void Area(ParticleSystem ps, Vector3 size)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
        }
    }
}
