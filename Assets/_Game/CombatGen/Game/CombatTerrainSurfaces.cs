using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.CombatGen.Game
{
    /// <summary>
    /// The land's drive surface by the layer painted where a tyre touches it: the biome's main layer, the earth along the
    /// road, the rock on steep ground each give their own dust, flung bits and marks (a desert's sand is not grass). Which
    /// surface a layer is follows from its name (sand, dirt, soil, rock, stone, grass, paving...). Sits on the terrain.
    /// </summary>
    [DisallowMultipleComponent]
    public class CombatTerrainSurfaces : MonoBehaviour, IDriveSurfaceProvider
    {
        Terrain terrain;
        byte[] dominant;   // the strongest layer per alphamap texel
        int resolution;
        DriveSurface[] perLayer;
        DriveSurface fallback;

        /// <summary>Reads the painted layers once; <paramref name="otherwise"/> where a layer's name says nothing.</summary>
        public void Set(Terrain land, DriveSurface otherwise)
        {
            terrain = land;
            fallback = otherwise;
            var data = land ? land.terrainData : null;
            if (!data || data.alphamapLayers == 0) return;
            resolution = data.alphamapResolution;
            int layers = data.alphamapLayers;
            var maps = data.GetAlphamaps(0, 0, resolution, resolution);
            dominant = new byte[resolution * resolution];
            for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                int best = 0;
                float strongest = -1f;
                for (int l = 0; l < layers; l++)
                    if (maps[y, x, l] > strongest)
                    {
                        strongest = maps[y, x, l];
                        best = l;
                    }
                dominant[y * resolution + x] = (byte)best;
            }
            perLayer = new DriveSurface[layers];
            for (int l = 0; l < layers; l++)
                perLayer[l] = ForLayer(data.terrainLayers[l]) ?? fallback;
            DriveSurfaces.Forget();
        }

        public DriveSurface SurfaceAt(Vector3 point)
        {
            if (!terrain || dominant == null) return fallback;
            var data = terrain.terrainData;
            var local = point - terrain.transform.position;
            int x = Mathf.Clamp(Mathf.FloorToInt(local.x / data.size.x * resolution), 0, resolution - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt(local.z / data.size.z * resolution), 0, resolution - 1);
            int layer = dominant[y * resolution + x];
            return layer < perLayer.Length && perLayer[layer] ? perLayer[layer] : fallback;
        }

        static DriveSurface ForLayer(TerrainLayer layer)
        {
            if (!layer) return null;
            string name = (layer.name + " " + (layer.diffuseTexture ? layer.diffuseTexture.name : "")).ToLowerInvariant();
            string ground = name.Contains("sand") || name.Contains("dune") ? "Sand"
                : name.Contains("rock") || name.Contains("stone") || name.Contains("gravel") || name.Contains("travertine") ? "Gravel"
                : name.Contains("dirt") || name.Contains("soil") || name.Contains("mud") || name.Contains("earth") ? "Dirt"
                : name.Contains("paving") || name.Contains("concrete") ? "Concrete"
                : name.Contains("grass") || name.Contains("moss") ? "Grass"
                : null;
            var registry = DriveSurfaceRegistry.Instance;
            return ground != null && registry ? registry.Find(ground) : null;
        }
    }
}
