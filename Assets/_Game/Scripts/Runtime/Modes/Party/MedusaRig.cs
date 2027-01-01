using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The gorgon of a RedLightMode map, on every machine: her head turns between the road and the players, her eyes kindle, every fire
    /// and lamp takes their colour while she looks, and those she caught stand about as stone for a while.</summary>
    public sealed class MedusaRig : MonoBehaviour
    {
        const float TurnSeconds = 1.2f, AwaySeconds = 0.85f;
        const float StoneSeconds = 7f, CrumbleSeconds = 0.9f;
        const int MostStones = 5;

        static readonly int GazeId = Shader.PropertyToID("_Gaze");
        static readonly int[] FlameIds = { Shader.PropertyToID("_Heart"), Shader.PropertyToID("_Body"), Shader.PropertyToID("_Skin") };
        static readonly Color Violet = new(0.66f, 0.24f, 1f);
        static readonly Color StoneDust = new(0.66f, 0.63f, 0.57f, 0.7f);

        struct Lamp
        {
            public Light Light;
            public Color Own;
        }

        Transform head;
        Quaternion facing;
        readonly List<Material> skins = new(), flames = new();
        readonly List<Color[]> flameOwn = new();
        readonly List<Lamp> lamps = new();
        readonly List<(Transform at, float since)> stones = new();
        Light beam;
        Material stone;
        float turned, gaze, shownGaze = -1f;

        /// <summary>Her place on a map that has come up; she looks away from the road until told.</summary>
        public static MedusaRig On(PartyMap map)
        {
            var rig = map.gameObject.AddComponent<MedusaRig>();
            rig.Find(map);
            rig.Show();
            return rig;
        }

        void Find(PartyMap map)
        {
            head = map.Moving("head");
            var own = new Dictionary<Material, Material>();
            foreach (var renderer in map.GetComponentsInChildren<MeshRenderer>(true))
            {
                var worn = renderer.sharedMaterial;
                if (!worn) continue;
                if (!stone && renderer.name.Contains("_statues_")) stone = worn;
                bool hers = head && renderer.transform.IsChildOf(head), flame = worn.shader.name == "CarParty/Sumo Fire";
                if (!hers && !flame) continue;
                if (!own.TryGetValue(worn, out var mine))
                {
                    own[worn] = mine = new Material(worn) { name = worn.name + " (gaze)" };
                    (hers ? skins : flames).Add(mine);
                    if (flame) flameOwn.Add(FlameIds.Select(id => worn.GetColor(id)).ToArray());
                }
                renderer.sharedMaterial = mine;
            }
            // fire lamps only: daylight and moonlight stay as they are
            foreach (var light in map.GetComponentsInChildren<Light>(true))
                if (light.type != LightType.Directional && light.color.b < light.color.r * 0.6f) lamps.Add(new Lamp { Light = light, Own = light.color });
            if (!head) return;
            facing = head.localRotation;
            var eyes = head.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.Contains("eyes"));
            beam = new GameObject("Gaze").AddComponent<Light>();
            beam.transform.SetParent(head, false);
            if (eyes) beam.transform.position = eyes.bounds.center + head.forward * 2f;
            beam.transform.localRotation = Quaternion.Euler(11f, 0f, 0f);
            beam.type = LightType.Spot;
            beam.spotAngle = 74f;
            beam.innerSpotAngle = 30f;
            beam.range = 260f;
            beam.color = Violet;
            beam.shadows = LightShadows.None;
        }

        /// <summary>Every frame: what she does now (RedLightMode.Green, Amber, Red or Idle).</summary>
        public void Look(int phase)
        {
            bool turning = phase is RedLightMode.Amber or RedLightMode.Red;
            turned = Mathf.MoveTowards(turned, turning ? 1f : 0f, Time.deltaTime / (turning ? TurnSeconds : AwaySeconds));
            float want = phase == RedLightMode.Red ? 1f : phase == RedLightMode.Amber ? 0.45f : 0f;
            gaze = Mathf.MoveTowards(gaze, want, Time.deltaTime * (want > 0.9f ? 6f : want > 0f ? 0.6f : 2.5f));
            Show();
            for (int i = stones.Count - 1; i >= 0; i--)
            {
                var (at, since) = stones[i];
                float over = Time.time - since - StoneSeconds;
                if (at && over < CrumbleSeconds)
                {
                    if (over > 0f) at.position += Vector3.down * (2.2f * Time.deltaTime / CrumbleSeconds);
                    continue;
                }
                if (at) Crumble(at);
                stones.RemoveAt(i);
            }
        }

        void Show()
        {
            if (head) head.localRotation = facing * Quaternion.Euler(0f, 180f * (1f - Mathf.SmoothStep(0f, 1f, turned)), 0f);
            // kindling eyes flicker, open ones burn steady
            float shown = gaze * (gaze < 0.9f ? 0.82f + 0.18f * Mathf.Sin(Time.time * 31f) : 1f);
            if (Mathf.Abs(shown - shownGaze) < 0.002f) return;
            shownGaze = shown;
            foreach (var skin in skins) skin.SetFloat(GazeId, shown);
            for (int i = 0; i < flames.Count; i++)
                for (int k = 0; k < FlameIds.Length; k++)
                {
                    var own = flameOwn[i][k];
                    var hers = Violet * (own.maxColorComponent * (k == 0 ? 1.1f : 0.9f));
                    hers.a = own.a;
                    flames[i].SetColor(FlameIds[k], Color.Lerp(own, hers, gaze));
                }
            foreach (var lamp in lamps) lamp.Light.color = Color.Lerp(lamp.Own, Violet, gaze);
            if (!beam) return;
            beam.enabled = shown > 0.02f;
            beam.intensity = 3600f * shown * shown;
        }

        /// <summary>She caught this car here: a stone copy of it stays behind, in a puff of dust.</summary>
        public void Petrify(CarController car, Vector3 point, float yaw, bool mine)
        {
            FxBursts.Dust(point + Vector3.up * 0.8f, 3.4f, StoneDust);
            FxBursts.DustRing(point + Vector3.up * 0.1f, 2.6f, StoneDust);
            SoundBank.PlayAt(SoundBank.Crunch, point, 1f);
            SoundBank.PlayAt(SoundBank.Thud, point, 0.9f);
            if (mine) CameraShake.Hit(0.5f);
            if (!car || !car.BodyVisual || !stone) return;
            var copy = new GameObject("Petrified").transform;
            copy.SetParent(transform, false);
            var toCar = car.transform.worldToLocalMatrix;
            foreach (var filter in car.BodyVisual.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !CarShell.Solid(filter.GetComponent<MeshRenderer>())) continue;
                var at = toCar * filter.transform.localToWorldMatrix;
                if (Vector3.Scale(mesh.bounds.size, at.lossyScale).magnitude < 0.3f) continue;
                var part = new GameObject(filter.name);
                part.transform.SetParent(copy, false);
                part.transform.localPosition = at.GetPosition();
                part.transform.localRotation = at.rotation;
                part.transform.localScale = at.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = Enumerable.Repeat(stone, mesh.subMeshCount).ToArray();
            }
            copy.SetPositionAndRotation(point, Quaternion.Euler(0f, yaw, 0f));
            if (stones.Count >= MostStones)
            {
                if (stones[0].at) Crumble(stones[0].at);
                stones.RemoveAt(0);
            }
            stones.Add((copy, Time.time));
        }

        static void Crumble(Transform at)
        {
            FxBursts.Dust(new Vector3(at.position.x, at.position.y + 1.2f, at.position.z), 2.6f, StoneDust);
            Destroy(at.gameObject);
        }

        void OnDestroy()
        {
            foreach (var material in skins.Concat(flames))
                if (Application.isPlaying) Destroy(material);
                else DestroyImmediate(material);
        }
    }
}
