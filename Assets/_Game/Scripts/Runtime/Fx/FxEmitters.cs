using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Long-running effects on moving things (rocket exhaust, nitro jet, crackle, sparkle); Release lets one go.</summary>
    public static class FxEmitters
    {
        /// <summary>Rocket exhaust at local on parent, pointing back along -Z.</summary>
        public static GameObject RocketExhaust(Transform parent, Vector3 local, Color color, float scale = 1f)
        {
            if (!FxLibrary.Instance) return null;
            var root = Root("FxExhaust", parent, local, Quaternion.LookRotation(Vector3.back));

            var fire = System(root, "Fire", FxKind.Fire, true, 200, 0.25f);
            var main = fire.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f * scale, 0.9f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            // burning propellant stays white-yellow to orange; the power-up colour only leans it
            main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(new Color(1f, 0.92f, 0.72f), color, 0.12f),
                Color.Lerp(new Color(1f, 0.52f, 0.16f), color, 0.15f));
            Cone(fire, 6f, 0.08f);
            Rate(fire, 90f);
            Shrink(fire, 1f, 0.3f);
            FadeOut(fire, 1f);

            var smoke = System(root, "Smoke", FxKind.Smoke, true, 300, 0.2f);
            main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f * scale, 0.8f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.85f, 0.83f, 0.34f), new Color(0.7f, 0.69f, 0.68f, 0.28f));
            main.gravityModifier = -0.03f;
            var emission = smoke.emission;
            emission.enabled = true;
            emission.rateOverTime = 10f;
            emission.rateOverDistance = 2.2f;
            Grow(smoke, 0.6f, 2.8f);
            FadeInOut(smoke);

            var core = System(root, "Core", FxKind.Flare, false, 20, 0f);
            main = core.main;
            main.startLifetime = 0.06f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f * scale, 1.2f * scale);
            main.startColor = new Color(1f, 0.88f, 0.7f);
            Rate(core, 40f);
            Haze(root, true, 1.1f * scale, 0.5f, 0.35f);
            return root.gameObject;
        }

        /// <summary>Nitro fire jet out of a car's tail, strength 0..1 via SetStrength.</summary>
        public static GameObject Jet(Transform parent, Vector3 local, Color color)
        {
            if (!FxLibrary.Instance) return null;
            var root = Root("FxJet", parent, local, Quaternion.LookRotation(Vector3.back));
            var fire = System(root, "Fire", FxKind.Fire, false, 300, 0.3f);
            var main = fire.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(14f, 18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(color, Color.white, 0.7f), Color.Lerp(color, new Color(0.35f, 0.4f, 0.9f), 0.3f));
            Cone(fire, 4f, 0.06f);
            Rate(fire, 160f);
            var size = fire.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.4f)));
            FadeOut(fire, 1f);

            var core = System(root, "Core", FxKind.Flare, false, 20, 0f);
            main = core.main;
            main.startLifetime = 0.05f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
            main.startColor = Color.Lerp(color, Color.white, 0.65f);
            Rate(core, 50f);
            Haze(root, false, 1f, 0.9f, 0.25f);
            Plume(root, color);
            return root.gameObject;
        }

        static readonly int StrengthId = Shader.PropertyToID("_Strength"), PlumeColorId = Shader.PropertyToID("_Color");
        static Mesh plumeMesh;
        static Material plumeMaterial;
        static MaterialPropertyBlock plumeBlock;

        static readonly int TailColorId = Shader.PropertyToID("_TailColor"), LengthId = Shader.PropertyToID("_Length"),
            WidthId = Shader.PropertyToID("_Width"), SeedId = Shader.PropertyToID("_Seed");

        // the jet's hard middle: the cars' own nitro flame (CarParty/Fx Nitro), longer and in the gas colour, full from
        // behind too; without it the older cone (CarParty/Fx Jet on a cone along +Z); nothing without either
        static void Plume(Transform root, Color color)
        {
            if (CarFx.NitroFlame(out var flameMesh, out var flameMaterial))
            {
                var flame = new GameObject("Plume");
                flame.transform.SetParent(root, false);
                flame.AddComponent<MeshFilter>().sharedMesh = flameMesh;
                var flameRenderer = flame.AddComponent<MeshRenderer>();
                flameRenderer.sharedMaterial = flameMaterial;
                flameRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                flameRenderer.receiveShadows = false;
                plumeBlock ??= new MaterialPropertyBlock();
                plumeBlock.Clear();
                var hot = Color.Lerp(color, new Color(0.4f, 0.65f, 1f), 0.35f) * 2.4f;
                hot.a = 1f;
                var tail = color * 1.6f;
                tail.a = 1f;
                plumeBlock.SetColor(PlumeColorId, hot);
                plumeBlock.SetColor(TailColorId, tail);
                plumeBlock.SetFloat(LengthId, 1.9f);
                plumeBlock.SetFloat(WidthId, 0.15f);
                plumeBlock.SetFloat(SeedId, Random.value * 20f);
                plumeBlock.SetFloat(StrengthId, 1f);
                flameRenderer.SetPropertyBlock(plumeBlock);
                return;
            }
            var shader = Shader.Find("CarParty/Fx Jet");
            if (!shader || !shader.isSupported) return;
            if (!plumeMaterial) plumeMaterial = new Material(shader) { name = "FxJetPlume" };
            if (!plumeMesh) plumeMesh = PlumeMesh();
            var go = new GameObject("Plume");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = plumeMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = plumeMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            plumeBlock ??= new MaterialPropertyBlock();
            plumeBlock.Clear();
            var gas = Color.Lerp(color, new Color(0.4f, 0.65f, 1f), 0.35f) * 2.2f;
            gas.a = 1f;
            plumeBlock.SetColor(PlumeColorId, gas);
            plumeBlock.SetFloat(StrengthId, 1f);
            renderer.SetPropertyBlock(plumeBlock);
        }

        // a cone 1.5 m long from the nozzle (z 0) to its tip: flaring a little at first, then tapering; V runs along it
        static Mesh PlumeMesh()
        {
            const int Around = 20, Along = 12;
            const float Length = 1.5f, Width = 0.14f;
            var vertices = new Vector3[(Around + 1) * (Along + 1)];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[Around * Along * 6];
            for (int j = 0; j <= Along; j++)
            {
                float v = j / (float)Along;
                float radius = Width * (v < 0.15f ? Mathf.Lerp(0.7f, 1f, v / 0.15f) : Mathf.Pow(1f - (v - 0.15f) / 0.85f, 0.8f));
                for (int k = 0; k <= Around; k++)
                {
                    float a = k / (float)Around * Mathf.PI * 2f;
                    var outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    int index = j * (Around + 1) + k;
                    vertices[index] = outward * radius + Vector3.forward * (v * Length);
                    normals[index] = outward;
                    uvs[index] = new Vector2(k / (float)Around, v);
                }
            }
            int t = 0;
            for (int j = 0; j < Along; j++)
            for (int k = 0; k < Around; k++)
            {
                int a = j * (Around + 1) + k, b = a + Around + 1;
                triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                triangles[t++] = a + 1; triangles[t++] = b; triangles[t++] = b + 1;
            }
            var mesh = new Mesh { name = "FxJetPlume", vertices = vertices, normals = normals, uv = uvs, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Jet strength: 1 full, 0 out.</summary>
        public static void SetStrength(GameObject jet, float strength)
        {
            if (!jet) return;
            foreach (var system in jet.GetComponentsInChildren<ParticleSystem>())
            {
                var main = system.main;
                main.startSpeedMultiplier = system.name == "Fire" ? Mathf.Lerp(3f, 16f, strength) : 0f;
                main.startSizeMultiplier = system.name == "Fire" ? Mathf.Lerp(0.3f, 0.65f, strength) : Mathf.Lerp(0.6f, 1.4f, strength);
            }
            var plume = jet.transform.Find("Plume");
            if (plume && plume.TryGetComponent(out MeshRenderer plumeRenderer))
            {
                plumeRenderer.enabled = strength > 0.02f;
                // the nitro flame sets its own length from the strength; the older cone is squashed
                if (plumeRenderer.sharedMaterial == plumeMaterial) plume.localScale = new Vector3(1f, 1f, Mathf.Lerp(0.3f, 1f, strength));
                plumeBlock ??= new MaterialPropertyBlock();
                plumeRenderer.GetPropertyBlock(plumeBlock);
                plumeBlock.SetFloat(StrengthId, Mathf.Clamp01(strength));
                plumeRenderer.SetPropertyBlock(plumeBlock);
            }
        }

        /// <summary>Electricity crackling over a car's bounds for a while.</summary>
        public static GameObject Crackle(Transform parent, Bounds bounds, Color color, float seconds)
        {
            var library = FxLibrary.Instance;
            var beam = library ? library.Get(FxKind.Beam) : null;
            if (!beam) return null;
            var root = Root("FxCrackle", parent, Vector3.zero, Quaternion.identity);
            var sparks = System(root, "Sparks", FxKind.Spark, true, 200, 0f);
            var main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
            main.gravityModifier = 0.6f;
            var shape = sparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = bounds.center;
            shape.scale = bounds.size;
            Rate(sparks, 40f);
            FadeOut(sparks, 1f);
            var crackle = root.gameObject.AddComponent<FxCrackle>();
            crackle.Begin(bounds, color, beam, seconds);
            return root.gameObject;
        }

        /// <summary>Burning fuse tip (scale 1 is a carried bomb).</summary>
        public static GameObject Fuse(Transform parent, float scale)
        {
            if (!FxLibrary.Instance) return null;
            var root = Root("FxFuse", parent, Vector3.zero, Quaternion.identity);
            var sparks = System(root, "Sparks", FxKind.Spark, true, 300, 0f);
            var main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f * scale, 5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f * scale, 0.07f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.6f), new Color(1f, 0.55f, 0.15f));
            main.gravityModifier = 0.8f;
            var shape = sparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.02f * scale;
            Rate(sparks, 70f);
            Shrink(sparks, 1f, 0.2f);
            FadeOut(sparks, 1f);

            var smoke = System(root, "Smoke", FxKind.Smoke, true, 60, 0.2f);
            main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f * scale, 0.4f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.55f, 0.55f, 0.55f, 0.35f);
            main.gravityModifier = -0.12f;
            Rate(smoke, 9f);
            Grow(smoke, 0.5f, 2.2f);
            FadeInOut(smoke);

            var core = System(root, "Core", FxKind.Flare, false, 20, 0f);
            main = core.main;
            main.startLifetime = 0.05f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f * scale, 0.75f * scale);
            main.startColor = new Color(1f, 0.75f, 0.35f);
            Rate(core, 50f);
            return root.gameObject;
        }

        /// <summary>Wreck burning: low flames and a column of dark smoke.</summary>
        public static GameObject SmokeColumn(Transform parent, Vector3 position, float scale = 1f)
        {
            if (!FxLibrary.Instance) return null;
            var root = Root("FxSmokeColumn", parent, Vector3.zero, Quaternion.identity);
            root.position = position;
            var smoke = System(root, "Smoke", FxKind.Smoke, true, 120, 0.15f);
            var main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f * scale, 2.5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(1.6f * scale, 2.4f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.2f, 0.19f, 0.18f, 0.7f), new Color(0.35f, 0.34f, 0.33f, 0.6f));
            main.gravityModifier = -0.02f;
            var shape = smoke.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.6f * scale;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            Rate(smoke, 6f);
            Grow(smoke, 0.5f, 3.2f);
            FadeInOut(smoke);
            var spin = smoke.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            var noise = smoke.noise;
            noise.enabled = true;
            noise.strength = 0.8f;
            noise.frequency = 0.15f;
            noise.scrollSpeed = 0.15f;

            var fire = System(root, "Fire", FxKind.Fire, true, 80, 0.3f);
            main = fire.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f * scale, 1.3f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.35f), new Color(1f, 0.45f, 0.15f));
            main.gravityModifier = -0.2f;
            var fireShape = fire.shape;
            fireShape.enabled = true;
            fireShape.shapeType = ParticleSystemShapeType.Sphere;
            fireShape.radius = 0.5f * scale;
            Rate(fire, 14f);
            Shrink(fire, 1f, 0.4f);
            FadeOut(fire, 1f);
            return root.gameObject;
        }

        /// <summary>Something burning as it falls: flames and dark smoke left behind it, sparks blown off. The caller moves it; <see cref="Burn"/> turns it up and down.</summary>
        public static GameObject FallTrail(Transform parent)
        {
            if (!FxLibrary.Instance) return null;
            var root = Root("FxFallTrail", parent, Vector3.zero, Quaternion.identity);
            var smoke = System(root, "Smoke", FxKind.Smoke, true, 60, 0.2f);
            var main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.1f, 0.085f, 0.08f, 0.75f), new Color(0.23f, 0.19f, 0.175f, 0.6f));
            main.gravityModifier = -0.06f;
            Ball(smoke);
            Grow(smoke, 0.6f, 1.9f);
            FadeInOut(smoke);

            var fire = System(root, "Fire", FxKind.Fire, true, 90, 0.3f);
            main = fire.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.72f, 0.34f), new Color(1f, 0.38f, 0.1f));
            main.gravityModifier = -0.3f;
            Ball(fire);
            Shrink(fire, 1f, 0.25f);
            FadeOut(fire, 1f);

            var sparks = System(root, "Sparks", FxKind.Spark, true, 60, 0f);
            main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.45f), new Color(1f, 0.45f, 0.12f));
            main.gravityModifier = 0.25f;
            Ball(sparks);
            FadeOut(sparks, 1f);
            return root.gameObject;
        }

        /// <summary>How hard a <see cref="FallTrail"/> burns (1 in flight, 0 out), on a thing this wide.</summary>
        public static void Burn(GameObject trail, float strength, float width)
        {
            if (!trail) return;
            foreach (var system in trail.GetComponentsInChildren<ParticleSystem>())
            {
                bool smoke = system.name == "Smoke", fire = system.name == "Fire";
                var main = system.main;
                if (smoke) main.startSize = new ParticleSystem.MinMaxCurve(width * 0.6f, width);
                if (fire) main.startSize = new ParticleSystem.MinMaxCurve(width * Mathf.Lerp(0.2f, 0.5f, strength), width * Mathf.Lerp(0.35f, 0.85f, strength));
                var shape = system.shape;
                shape.radius = width * 0.35f;
                var emission = system.emission;
                emission.rateOverTime = strength * (smoke ? 22f : fire ? 70f : 36f);
            }
        }

        static void Ball(ParticleSystem system)
        {
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.5f;
            Rate(system, 0f);
        }

        /// <summary>A volcano's mouth throwing lava up, seen from far off.</summary>
        public static GameObject LavaFountain(Transform parent, float scale)
        {
            if (!FxLibrary.Instance) return null;
            var root = Root("FxLavaFountain", parent, Vector3.zero, Quaternion.identity);
            var blobs = System(root, "Blobs", FxKind.Fire, true, 90, 0.3f);
            var main = blobs.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f * scale, 1.7f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f * scale, 0.32f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.3f), new Color(1f, 0.36f, 0.08f));
            main.gravityModifier = 0.1f * scale;
            Cone(blobs, 16f, 0.25f * scale);
            var shape = blobs.shape;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            Rate(blobs, 26f);
            Shrink(blobs, 1f, 0.35f);
            FadeOut(blobs, 1f);
            return root.gameObject;
        }

        /// <summary>Pickup sparkle: motes of its colour rising around it.</summary>
        public static GameObject Sparkle(Transform parent, float radius, Color color)
        {
            if (!FxLibrary.Instance) return null;
            var root = Root("FxSparkle", parent, Vector3.zero, Quaternion.identity);
            var motes = System(root, "Motes", FxKind.Spark, true, 60, 0f);
            var main = motes.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
            main.gravityModifier = -0.15f;
            var shape = motes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            shape.radiusThickness = 0.2f;
            Rate(motes, 9f);
            var colour = motes.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            return root.gameObject;
        }

        /// <summary>Unparents an effect, stops emitting, gone after its last particles.</summary>
        public static void Release(GameObject fx, float linger = 2f)
        {
            if (!fx) return;
            fx.transform.SetParent(null, true);
            foreach (var system in fx.GetComponentsInChildren<ParticleSystem>())
                system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            foreach (var crackle in fx.GetComponentsInChildren<FxCrackle>()) crackle.enabled = false;
            Object.Destroy(fx, linger);
        }


        static Transform Root(string name, Transform parent, Vector3 local, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(local, rotation);
            return go.transform;
        }

        static ParticleSystem System(Transform root, string name, FxKind kind, bool world, int max, float randomStart)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = max;
            main.playOnAwake = false;
            var shape = system.shape;
            shape.enabled = false;
            FxLibrary.Dress(system, kind, randomStart);
            system.Play();
            return system;
        }

        // hot air shimmering behind a flame (FxHeat): a few soft cards of bent picture, back metres down the flame. Nothing with the effect off
        static void Haze(Transform root, bool world, float size, float back, float life)
        {
            var go = new GameObject("Heat");
            go.transform.SetParent(root, false);
            go.transform.localPosition = Vector3.forward * back;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!FxHeat.Dress(system, flatRing: false))
            {
                Object.Destroy(go);
                return;
            }
            var main = system.main;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = 16;
            main.playOnAwake = false;
            main.startLifetime = life;
            main.startSpeed = 0f;
            main.startSize = size;
            main.startColor = Color.white;
            var shape = system.shape;
            shape.enabled = false;
            Rate(system, 14f);
            FadeInOut(system);
            system.Play();
        }

        static void Rate(ParticleSystem system, float rate)
        {
            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
        }

        static void Cone(ParticleSystem system, float angle, float radius)
        {
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = radius;
        }

        static void Shrink(ParticleSystem system, float from, float to)
        {
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, to));
        }

        static void Grow(ParticleSystem system, float from, float to)
        {
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from, 0f, 2f), new Keyframe(1f, to)));
        }

        static void FadeOut(ParticleSystem system, float start)
        {
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(start, 0f), new GradientAlphaKey(start * 0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
        }

        static void FadeInOut(ParticleSystem system)
        {
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
        }
    }

}
