using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>The ground texture sets as one array (Art/Surfaces/_Built, made by GroundSetsBuilder), bound once for every map shader that includes MapSets.hlsl.</summary>
    public class GroundSets : ScriptableObject
    {
        /// <summary>In the order of MapSets.hlsl's MAPSET_ numbers.</summary>
        public enum Kind { None = -1, Turf, Earth, Sand, Dune, Gravel, Cliff, Beds, Paving, Asphalt, Concrete, Screed, Deck, Plate, Basalt }

        public const string ResourceName = "GroundSets";

        [SerializeField] Texture2DArray albedo, normal;
        [Tooltip("Tile (m), mean albedo (linear), mean smoothness, 1 = laid straight.")]
        [SerializeField] Vector4[] table;

        static readonly int AlbedoId = Shader.PropertyToID("_MapSetAlbedo"), NormalId = Shader.PropertyToID("_MapSetNormal"),
            TableId = Shader.PropertyToID("_MapSetTable"), OnId = Shader.PropertyToID("_MapSetsOn");

        // held here: a texture only a shader global points at counts as unused, and the first map change unloaded it. The ground
        // then read an empty array: smooth, shiny, its normals tilted, another colour from every side
        static GroundSets bound;

        public void Set(Texture2DArray albedoArray, Texture2DArray normalArray, Vector4[] values)
        {
            albedo = albedoArray;
            normal = normalArray;
            table = values;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Bind()
        {
            var sets = Resources.Load<GroundSets>(ResourceName);
            bool ready = sets && sets.albedo && sets.normal && sets.table is { Length: > 0 };
            bound = ready ? sets : null;
            Shader.SetGlobalFloat(OnId, bound ? 1f : 0f);
            if (!bound) return;
            Shader.SetGlobalTexture(AlbedoId, bound.albedo);
            Shader.SetGlobalTexture(NormalId, bound.normal);
            Shader.SetGlobalVectorArray(TableId, bound.table);
        }
    }
}
