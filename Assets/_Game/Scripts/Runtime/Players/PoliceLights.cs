using CarParty.Audio;
using CarParty.Cars;

using CarParty.Modes;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>Roof light bar and siren for cops in <see cref="CopsAndRobbersMode"/>, rebuilt when the body changes.
    /// A police car's own light bar (nodes body_lightbar_red and body_lightbar_blue) lights up instead of getting a second one.</summary>
    [RequireComponent(typeof(NetworkPlayer))]
    public class PoliceLights : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly Color Red = new(1f, 0.1f, 0.08f), Blue = new(0.1f, 0.35f, 1f);
        const float PatternRate = 1.25f;
        // a modelled lens shows its own picture: how bright it is dark and lit
        const float OwnDark = 0.55f, OwnLit = 2.6f;
        public const string RedNode = "body_lightbar_red", BlueNode = "body_lightbar_blue";

        NetworkPlayer player;
        CarController car;
        CarVisuals visuals;
        Transform bar, body;
        Renderer redLens, blueLens;
        Light lamp;
        AudioSource siren;
        MaterialPropertyBlock block;
        // the car's own lenses, what they wear when off duty
        bool ownBar, ownOn;
        Material redOff, blueOff;
        Texture ownMap;

        void Awake()
        {
            player = GetComponent<NetworkPlayer>();
            car = GetComponent<CarController>();
            visuals = GetComponent<CarVisuals>();
            block = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            bool on = player.IsSpawned && player.IsInWorld && player.Badge == CopsAndRobbersMode.CopBadge;
            UpdateSiren(on);
            if (!on)
            {
                if (bar) bar.gameObject.SetActive(false);
                OwnBarOff();
                return;
            }

            var currentBody = transform.Find("Body");
            if (!bar || body != currentBody) Build(currentBody);
            if (!bar) return;
            bar.gameObject.SetActive(true);

            // each side gets half the pattern: two quick flashes
            float phase = Mathf.Repeat(Time.time * PatternRate, 1f);
            bool redTurn = phase < 0.5f;
            float local = Mathf.Repeat(phase, 0.5f) / 0.5f;
            float flash = Flash(local, 0f) + Flash(local, 0.36f);
            if (ownBar)
            {
                ownOn = true;
                SetOwnLens(redLens, redTurn ? flash : 0f);
                SetOwnLens(blueLens, redTurn ? 0f : flash);
            }
            else
            {
                SetLens(redLens, Red, redTurn ? flash : 0f);
                SetLens(blueLens, Blue, redTurn ? 0f : flash);
            }
            if (lamp)
            {
                lamp.color = redTurn ? Red : Blue;
                lamp.intensity = 2.6f * flash;
            }
        }

        static float Flash(float t, float start)
        {
            float k = (t - start) / 0.3f;
            if (k < 0f || k > 1f) return 0f;
            float off = 1f - k;
            return Mathf.Clamp01(off * off * 1.4f);
        }

        // the lens itself is the lamp: a flat bright face, no halo or glare (docs/ART_DIRECTION.md)
        void SetLens(Renderer lens, Color color, float lit)
        {
            if (!lens) return;
            block.Clear();
            block.SetTexture(BaseMapId, Texture2D.whiteTexture);
            block.SetColor(BaseColorId, Color.Lerp(color * 0.3f, color, lit));
            lens.SetPropertyBlock(block);
        }

        void SetOwnLens(Renderer lens, float lit)
        {
            if (!lens) return;
            var material = LensMaterial();
            if (material && lens.sharedMaterial != material) lens.sharedMaterial = material;
            float level = Mathf.Lerp(OwnDark, OwnLit, lit);
            block.Clear();
            if (ownMap) block.SetTexture(BaseMapId, ownMap);
            block.SetColor(BaseColorId, new Color(level, level, level));
            lens.SetPropertyBlock(block);
        }

        void OwnBarOff()
        {
            if (!ownOn) return;
            ownOn = false;
            Restore(redLens, redOff);
            Restore(blueLens, blueOff);

            static void Restore(Renderer lens, Material worn)
            {
                if (!lens) return;
                if (worn) lens.sharedMaterial = worn;
                lens.SetPropertyBlock(null);
            }
        }

        bool FindOwnBar()
        {
            Renderer red = null, blue = null;
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == RedNode) red = r;
                else if (r.name == BlueNode) blue = r;
            }
            if (!red || !blue) return false;
            (redLens, blueLens) = (red, blue);
            (redOff, blueOff) = (red.sharedMaterial, blue.sharedMaterial);
            ownMap = redOff && redOff.HasProperty(BaseMapId) ? redOff.GetTexture(BaseMapId) : null;
            bar = new GameObject("PoliceLightBar").transform;
            bar.SetParent(body, false);
            bar.position = (red.bounds.center + blue.bounds.center) * 0.5f;
            bar.rotation = transform.rotation;
            AddLamp();
            return true;
        }

        void Build(Transform currentBody)
        {
            if (bar) Destroy(bar.gameObject);
            bar = null;
            OwnBarOff();
            body = currentBody;
            if (!body) return;
            ownBar = FindOwnBar();
            if (ownBar) return;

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

            // parented to the body so it leans with it
            bar = new GameObject("PoliceLightBar").transform;
            bar.SetParent(body, false);
            bar.position = transform.TransformPoint(new Vector3(0f, roof + 0.08f, Mathf.Lerp(back, front, 0.42f)));
            bar.rotation = transform.rotation;

            var plastic = new Color(0.1f, 0.1f, 0.11f);
            Part("FootL", new Vector3(-0.42f, -0.045f, 0f), new Vector3(0.09f, 0.07f, 0.26f), new Color(0.05f, 0.05f, 0.05f));
            Part("FootR", new Vector3(0.42f, -0.045f, 0f), new Vector3(0.09f, 0.07f, 0.26f), new Color(0.05f, 0.05f, 0.05f));
            Part("Base", new Vector3(0f, 0f, 0f), new Vector3(1.16f, 0.035f, 0.32f), new Color(0.16f, 0.16f, 0.17f));
            Part("Housing", new Vector3(0f, 0.07f, 0f), new Vector3(1.1f, 0.1f, 0.28f), plastic);
            Part("Centre", new Vector3(0f, 0.08f, 0f), new Vector3(0.16f, 0.13f, 0.3f), new Color(0.06f, 0.06f, 0.07f));
            Part("CapL", new Vector3(-0.545f, 0.075f, 0f), new Vector3(0.03f, 0.12f, 0.3f), new Color(0.2f, 0.2f, 0.21f));
            Part("CapR", new Vector3(0.545f, 0.075f, 0f), new Vector3(0.03f, 0.12f, 0.3f), new Color(0.2f, 0.2f, 0.21f));
            redLens = Part("LensRed", new Vector3(-0.31f, 0.085f, 0f), new Vector3(0.42f, 0.115f, 0.3f), Red * 0.3f, LensMaterial());
            blueLens = Part("LensBlue", new Vector3(0.31f, 0.085f, 0f), new Vector3(0.42f, 0.115f, 0.3f), Blue * 0.3f, LensMaterial());
            AddLamp();
        }

        void AddLamp()
        {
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

        Renderer Part(string name, Vector3 position, Vector3 scale, Color color, Material material = null)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(part.GetComponent<Collider>());
            part.name = name;
            part.transform.SetParent(bar, false);
            part.transform.SetLocalPositionAndRotation(position, Quaternion.identity);
            part.transform.localScale = scale;
            var renderer = part.GetComponent<Renderer>();
            if (material) renderer.sharedMaterial = material;
            else if (visuals && visuals.Library) renderer.sharedMaterial = visuals.Library.Material;
            var tint = new MaterialPropertyBlock();
            tint.SetTexture(BaseMapId, Texture2D.whiteTexture);
            tint.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(tint);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        static Material lens;

        // unlit, so the lit lens reads as a flat light surface in any light; the body material without the shader
        Material LensMaterial()
        {
            if (lens) return lens;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader || !shader.isSupported) return null;
            return lens = new Material(shader) { name = "PoliceLens" };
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
            float speed = Mathf.Abs(car.ForwardSpeed);
            siren.volume = Mathf.Lerp(0f, 0.3f, Mathf.InverseLerp(1f, 6f, speed));
            if (!siren.isPlaying) siren.Play();
        }

        void OnDisable()
        {
            OwnBarOff();
            if (siren) siren.Stop();
        }
    }
}
