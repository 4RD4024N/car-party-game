using System.Collections.Generic;
using CarParty.Fx;
using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The metro's ground, walls and buildings, one modelled land (BombLand_Metro, ArtSource/Maps/_build/BombLands.py); the loose things and
    /// the moving ones are put on it in BombMode.Arena.Metro.cs.
    /// </summary>
    public partial class BombMode
    {
        /// <summary>Puts the land up at the arena's middle: colliders from its Col_ meshes, earth and lamps in their own materials.</summary>
        void Land(string key, Color window, float glow = 1.6f)
        {
            var land = ArenaKit.Place(arenaRoot, "BombLand_" + key, center, Quaternion.identity);
            if (!land)
            {
                Debug.LogError($"[Bomb] BombLand_{key} is missing: run ArtSource/Maps/_build/BombLands.py");
                ArenaKit.Box(arenaRoot, "Floor", At(0f, 0f, -0.5f), new Vector3(150f, 1f, 150f), Asphalt);
                return;
            }
            var grounds = DriveSurfaceRegistry.Instance;
            var earth = Resources.Load<Material>("Party/BombYardDirt");
            foreach (var filter in land.GetComponentsInChildren<MeshFilter>())
            {
                var look = filter.GetComponent<MeshRenderer>();
                string name = filter.name;
                if (name.StartsWith("Col_"))
                {
                    look.enabled = false;
                    filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                    var ground = grounds ? grounds.Find(name.Split('_')[1]) : null;
                    if (ground) DriveSurfaceTag.Set(filter.gameObject, ground);
                }
                else if (name.StartsWith("Dirt_"))
                {
                    if (earth) look.sharedMaterial = earth;
                    look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (name.StartsWith("Glow_"))
                {
                    look.sharedMaterial = name == "Glow_Windows" ? ArenaKit.Glow(window, glow) : ArenaKit.Glow(new Color(1f, 0.93f, 0.76f), 2.2f);
                    look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (name is "Look_Behind" or "Look_Trees" or "Look_Ground" or "Look_Marks" or "Look_Floor" or "Look_Rim")
                    look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>Somewhere a car may be put back: on the arena's own floor.</summary>
        bool InYard(Vector3 world)
        {
            if (map) return map.HasFloor(world);
            Vector3 p = world - center;
            if (Modelled) return Mathf.Abs(p.x) < Half - 2f && Mathf.Abs(p.z) < Half - 2f;
            float past = Mathf.Max(0f, Mathf.Abs(p.x) - MetroHall) / (MetroEnd - 2.5f);
            return past * past + Mathf.Pow(p.z / (MetroSide - 2f), 2f) < 1f;
        }

        void Air(Vector3 sun, Color sunColour, float sunPower, Color fog, float density, Color sky, Color up, Color round, Color below, SkyStyle style)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(arenaRoot, false);
            at.transform.position = center;
            at.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky().Sky(style)
                .Configure(sun, sunColour, sunPower, fog, density, sky, up, round, below, 1f);
        }

        void FlatThingsThrowNoShade()
        {
            foreach (var r in arenaRoot.GetComponentsInChildren<Renderer>())
                if (r.bounds.size.y < 0.2f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
