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
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color Red = new(1f, 0.1f, 0.08f), Blue = new(0.1f, 0.35f, 1f);
        const float FlashRate = 5f; // swaps per second

        NetworkPlayer player;
        CarController car;
        CarVisuals visuals;
        CarFx fx;
        Transform bar, body;
        Renderer redLamp, blueLamp;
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

            bool redTurn = Mathf.Repeat(Time.time * FlashRate, 2f) < 1f;
            SetLamp(redLamp, Red, redTurn);
            SetLamp(blueLamp, Blue, !redTurn);
            var cam = Camera.main;
            if (cam)
            {
                // The glows are flat: turned to face the camera.
                redLamp.transform.rotation = blueLamp.transform.rotation = cam.transform.rotation;
            }
        }

        void SetLamp(Renderer lamp, Color color, bool lit)
        {
            block.SetColor(BaseColorId, color * (lit ? 2.2f : 0.25f));
            lamp.SetPropertyBlock(block);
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

            var housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(housing.GetComponent<Collider>());
            housing.name = "Housing";
            housing.transform.SetParent(bar, false);
            housing.transform.localScale = new Vector3(1.1f, 0.14f, 0.3f);
            var housingRenderer = housing.GetComponent<Renderer>();
            if (visuals && visuals.Library) housingRenderer.sharedMaterial = visuals.Library.Material;
            var dark = new MaterialPropertyBlock();
            dark.SetColor(BaseColorId, new Color(0.12f, 0.12f, 0.14f));
            housingRenderer.SetPropertyBlock(dark);

            redLamp = Lamp("Red", -0.32f);
            blueLamp = Lamp("Blue", 0.32f);
        }

        Renderer Lamp(string name, float x)
        {
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(lamp.GetComponent<Collider>());
            lamp.name = name;
            lamp.transform.SetParent(bar, false);
            lamp.transform.localPosition = new Vector3(x, 0.12f, 0f);
            lamp.transform.localScale = Vector3.one * 0.9f;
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
