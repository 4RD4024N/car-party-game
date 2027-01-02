using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CarParty.TrackGen.Game.EditorTools
{
    // The combat race's airport, of the same blocks as the race airports: its lap has no barriers, so cars come right onto the aprons
    public static partial class RaceBiomes
    {
        /// <summary>The combat map's key among the airfields (its seed is fixed: the blocks are laid to its lap).</summary>
        public const string CombatAirport = "CombatAirport";

        static void CombatField(Airfield field)
        {
            // the long side before the terminal: its apron comes right up to the road, the runway in use on the other side
            var gates = new Site(field, 245f, 552f, 0f);
            gates.Slab(-236f, 236f, 0f, 32f);
            Terminal(gates);
            Runway(new Site(field, -10f, 440f, 0f));
            // taxiways from the gates over the road to the runway
            var links = new Site(field, 0f, 0f, 0f);
            foreach (float x in new[] { 70f, 420f })
            {
                links.Slab(x - 12f, x + 12f, 497f, 584f);
                links.Line(x, 490f, x, 596f, 0.4f, Yellow);
            }
            // the hangars beside the start, their apron up to the road
            var sheds = new Site(field, -826f, 114f, 106f);
            sheds.Slab(-250f, 250f, 66f, 100f);
            Sheds(sheds);
            // a fight between stacked boxes and the works apron
            Cargo(new Site(field, 665f, 270f, 0f));
            Maintenance(new Site(field, 470f, 270f, 90f));
            links.Slab(446f, 470f, 380f, 418f);
            Tower(new Site(field, 480f, 40f, 0f));
            // the closed runway: a fight on its whole width
            var closed = new Site(field, 385f, -702f, 90f);
            closed.Slab(-30f, 30f, -230f, 230f, true);
            foreach (float s in new[] { -1f, 1f })
            {
                closed.Line(s * 27f, -222f, s * 27f, 222f, 0.9f, White);
                for (float o = -24f; o <= 24f; o += 3.6f) closed.Line(o, s * 218f, o, s * 192f, 1.8f, White);
                for (float z = -220f; z <= 220f; z += 30f) closed.Lamp(s * 29f, z, AirfieldGround.LampKind.White);
            }
            foreach (var (x, z, yaw) in new[] { (-380f, -385f, 15f), (-610f, -240f, 130f), (648f, -420f, 75f), (-425f, 562f, 40f), (100f, -535f, 30f), (-565f, 668f, 120f), (-120f, -395f, 80f) }) Remote(new Site(field, x, z, yaw));
            Cargo(new Site(field, 350f, -622f, 0f));
            field.socks.AddRange(new[] { new Vector2(-470f, 400f), new Vector2(470f, 400f), new Vector2(150f, -740f) });
        }

        /// <summary>The level ground of the combat airport, for its definition.</summary>
        public static List<TerrainFlatZone> CombatZones() => Field(CombatAirport).slabs.Select(s => AirfieldGround.Zone(s, 22f)).ToList();

        /// <summary>The parts beside the combat generator: made ground and mountains.</summary>
        public static void CombatGround(GameObject go, TrackSample[] samples, CrossSection[] sections)
        {
            var field = Field(CombatAirport);
            // blue lamps down both edges of the lap, as beside a taxiway
            float next = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                var s = samples[i];
                if (s.distance < next || s.position.y > 0.05f) continue;
                next = s.distance + 36f;
                foreach (bool right in new[] { false, true })
                {
                    var p = s.position + s.right * ((right ? 1f : -1f) * (TrackDistanceField.Outer(s, sections[i], right) + 1.6f));
                    field.lamps.Add(new AirfieldGround.Lamp { at = new Vector3(p.x, Deck, p.z), kind = AirfieldGround.LampKind.Blue });
                }
            }
            Ground(go, field, Load<Material>(Drift + "Airport_Land.mat"), 8);
        }

        /// <summary>What stands on the combat airport, put down anew in its scene once the map is built.</summary>
        public static void CombatDress(Scene scene, GameObject generator, Terrain terrain, TrackSample[] samples, CrossSection[] sections, string meshes)
        {
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "Dressing").ToList()) Object.DestroyImmediate(old);
            Dress(scene, generator.GetComponent<AirfieldGround>(), terrain, samples, sections, Field(CombatAirport), CombatAirport, meshes, true);
            // the boxes have no light copy, so no levels yet: one that ends
            foreach (var near in scene.GetRootGameObjects().First(g => g.name == "Dressing").GetComponentsInChildren<MeshRenderer>(true))
            {
                if (near.GetComponentInParent<LODGroup>(true) || near.bounds.size.magnitude > 20f || near.GetComponentInParent<DriftSpin>(true)) continue;
                var ends = near.gameObject.AddComponent<LODGroup>();
                ends.SetLODs(new[] { new LOD(0.01f, new Renderer[] { near }) });
                ends.RecalculateBounds();
            }
            // the laps of the race airports pass everything close by; here half the field is a kilometre off
            foreach (var group in scene.GetRootGameObjects().First(g => g.name == "Dressing").GetComponentsInChildren<LODGroup>(true))
            {
                if (group.size > 32f) continue;
                var levels = group.GetLODs();
                float gone = FarLook.At(group.size, group.size < 20f ? 300f : 520f);
                for (int i = 0; i < levels.Length; i++)
                    levels[i].screenRelativeTransitionHeight = Mathf.Max(levels[i].screenRelativeTransitionHeight, gone * (1f + 0.5f * (levels.Length - 1 - i)));
                group.SetLODs(levels);
            }
        }
    }
}
