using CarParty.Audio;
using CarParty.Cars;
using CarParty.Fx;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>
    /// A police car's light bar and siren, shown while the player is a cop in <see cref="CopsAndRobbersMode"/>
    /// (their badge says so, which every machine sees). The bar sits on the body's roof and is rebuilt when the body
    /// is; its red and blue lamps flash in turn, and the siren wails while the car is moving.
    /// </summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public class PoliceLights : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly Color Red = new(1f, 0.1f, 0.08f), Blue = new(0.1f, 0.35f, 1f);
        /// <summary>One whole pattern a second and a bit: red double-flashes, then blue (a real bar's, not a square wave).</summary>
        const float PatternRate = 1.25f;

        NetworkPlayer player;
        CarController car;
        CarVisuals visuals;
        CarFx fx;
        Transform bar, body;
        Renderer redLamp, blueLamp, redLens, blueLens;
        Light lamp;
        AudioSource siren;
        MaterialPropertyBlock block;

        void Awake()
        {
            player = GetComponent<NetworkPlayer>();
            car = GetComponent<CarController>();
            visuals = GetComponent<CarVisuals>();
            fx = GetComponent<CarFx>();
            block = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            bool on = player.IsSpawned && player.IsInWorld && player.Badge == CopsAndRobbersMode.CopBadge;
            UpdateSiren(on);
            if (!on)
            {
                if (bar) bar.gameObject.SetActive(false);
                return;
            }

            var currentBody = transform.Find("Body");
            if (!bar || body != currentBody) Build(currentBody);
            if (!bar) return;
            bar.gameObject.SetActive(true);

            // Half the pattern each side; in its half, two quick flashes, each lit at once and dying off fast.
            float phase = Mathf.Repeat(Time.time * PatternRate, 1f);
            bool redTurn = phase < 0.5f;
            float local = Mathf.Repeat(phase, 0.5f) / 0.5f;
            float flash = Flash(local, 0f) + Flash(local, 0.36f);
            SetLamp(redLamp, redLens, Red, redTurn ? flash : 0f);
            SetLamp(blueLamp, blueLens, Blue, redTurn ? 0f : flash);
            if (lamp)
            {
                // The bar lights the roof and what is round it in its colour: the flash is in the world, not only on the bar.
                lamp.color = redTurn ? Red : Blue;
                lamp.intensity = 2.6f * flash;
            }
            var cam = Camera.main;
            if (cam)
            {
                // The glows are flat: turned to face the camera.
                redLamp.transform.rotation = blueLamp.transform.rotation = cam.transform.rotation;
            }
        }

        // One flash beginning at <paramref name="start"/> (0..1 of a side's half): full at once, gone in about a tenth.
        static float Flash(float t, float start)
        {
            float k = (t - start) / 0.3f;
            if (k < 0f || k > 1f) return 0f;
            float off = 1f - k;
            return Mathf.Clamp01(off * off * 1.4f);
        }

        void SetLamp(Renderer halo, Renderer lens, Color color, float lit)
        {
            // The halo only while lit (an additive sprite: black is nothing), small - the lens under it carries the colour.
            block.Clear();
            block.SetColor(BaseColorId, color * (1.6f * lit));
            halo.SetPropertyBlock(block);
            if (!lens) return;
            block.Clear();
            block.SetTexture(BaseMapId, Texture2D.whiteTexture);
            // A dark, deep-coloured lens when off (it is coloured plastic, not grey), bright past full when lit.
            block.SetColor(BaseColorId, Color.Lerp(color * 0.22f, color * 1.8f, lit));
            lens.SetPropertyBlock(block);
        }

        // On the roof: the top of the body's meshes, in the car's space.
        void Build(Transform currentBody)
        {
            if (bar) Destroy(bar.gameObject);
            body = currentBody;
            if (!body || !fx || !fx.GlowMaterial) return;

            float roof = 0f, front = 0f, back = 0f;
            bool any = false;
            void MeasureMesh(Mesh mesh, Transform part)
            {
                if (!mesh || part.name.StartsWith("wheel")) return;
                var b = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i < 4 ? b.min.z : b.max.z);
                    var local = transform.InverseTransformPoint(part.TransformPoint(corner));
                    if (!any || local.y > roof)
                    {
                        roof = local.y;
                    }
                    if (!any) { front = back = local.z; }
                    front = Mathf.Max(front, local.z);
                    back = Mathf.Min(back, local.z);
                    any = true;
                }
            }
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer && !renderer.enabled) continue;
                MeasureMesh(filter.sharedMesh, filter.transform);
            }
            foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled) continue;
                MeasureMesh(skin.sharedMesh, skin.transform);
            }
            if (!any) return;

            // On the body, so it leans with it; placed in car space at the roof's highest point.
            bar = new GameObject("PoliceLightBar").transform;
            bar.SetParent(body, false);
            bar.position = transform.TransformPoint(new Vector3(0f, roof + 0.08f, Mathf.Lerp(back, front, 0.42f)));
            bar.rotation = transform.rotation;

            // The bar from a few boxes, layered as a real one is: two feet on the roof, a wider base plate, the body on
            // it, the two coloured lenses standing a little proud of the body either side of a dark centre block.
            var plastic = new Color(0.1f, 0.1f, 0.11f);
            Part("FootL", new Vector3(-0.42f, -0.045f, 0f), new Vector3(0.09f, 0.07f, 0.26f), new Color(0.05f, 0.05f, 0.05f));
            Part("FootR", new Vector3(0.42f, -0.045f, 0f), new Vector3(0.09f, 0.07f, 0.26f), new Color(0.05f, 0.05f, 0.05f));
            Part("Base", new Vector3(0f, 0f, 0f), new Vector3(1.16f, 0.035f, 0.32f), new Color(0.16f, 0.16f, 0.17f));
            Part("Housing", new Vector3(0f, 0.07f, 0f), new Vector3(1.1f, 0.1f, 0.28f), plastic);
            Part("Centre", new Vector3(0f, 0.08f, 0f), new Vector3(0.16f, 0.13f, 0.3f), new Color(0.06f, 0.06f, 0.07f));
            Part("CapL", new Vector3(-0.545f, 0.075f, 0f), new Vector3(0.03f, 0.12f, 0.3f), new Color(0.2f, 0.2f, 0.21f));
            Part("CapR", new Vector3(0.545f, 0.075f, 0f), new Vector3(0.03f, 0.12f, 0.3f), new Color(0.2f, 0.2f, 0.21f));
            redLens = Part("LensRed", new Vector3(-0.31f, 0.085f, 0f), new Vector3(0.42f, 0.115f, 0.3f), Red * 0.22f);
            blueLens = Part("LensBlue", new Vector3(0.31f, 0.085f, 0f), new Vector3(0.42f, 0.115f, 0.3f), Blue * 0.22f);

            redLamp = Lamp("Red", -0.31f);
            blueLamp = Lamp("Blue", 0.31f);

            var lightObject = new GameObject("BarLight");
            lightObject.transform.SetParent(bar, false);
            lightObject.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            lamp = lightObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 6f;
            lamp.intensity = 0f;
            lamp.shadows = LightShadows.None;
            lamp.renderMode = LightRenderMode.ForcePixel;
        }

        // A box of the bar in the car's own lit material (plain colour: its colour map swapped for white).
        Renderer Part(string name, Vector3 position, Vector3 scale, Color color)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(part.GetComponent<Collider>());
            part.name = name;
            part.transform.SetParent(bar, false);
            part.transform.SetLocalPositionAndRotation(position, Quaternion.identity);
            part.transform.localScale = scale;
            var renderer = part.GetComponent<Renderer>();
            if (visuals && visuals.Library) renderer.sharedMaterial = visuals.Library.Material;
            var tint = new MaterialPropertyBlock();
            tint.SetTexture(BaseMapId, Texture2D.whiteTexture);
            tint.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(tint);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        Renderer Lamp(string name, float x)
        {
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(lamp.GetComponent<Collider>());
            lamp.name = name;
            lamp.transform.SetParent(bar, false);
            lamp.transform.localPosition = new Vector3(x, 0.1f, 0f);
            lamp.transform.localScale = Vector3.one * 0.6f;
            var renderer = lamp.GetComponent<Renderer>();
            renderer.sharedMaterial = fx.GlowMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        void UpdateSiren(bool on)
        {
            if (!on)
            {
                if (siren && siren.isPlaying) siren.Stop();
                return;
            }
            if (!siren)
            {
                siren = gameObject.AddComponent<AudioSource>();
                SoundBank.Configure3D(siren);
                siren.clip = SoundBank.Siren;
                siren.loop = true;
                siren.dopplerLevel = 0f;
            }
            // Wailing while it drives; quiet standing in the station.
            float speed = Mathf.Abs(car.ForwardSpeed);
            siren.volume = Mathf.Lerp(0f, 0.3f, Mathf.InverseLerp(1f, 6f, speed));
            if (!siren.isPlaying) siren.Play();
        }

        void OnDisable()
        {
            if (siren) siren.Stop();
        }
    }
}
