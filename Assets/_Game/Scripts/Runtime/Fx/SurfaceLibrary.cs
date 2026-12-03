using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Surface textures (asphalt, grass, brick...) over the flat colours: built from Art/Surfaces (SurfaceSetup) into texture arrays, drawn by the "CarParty/Surface Triplanar" shader.
    /// Projected in metres along the object's own axes, as "base" (its own colour) or a grey detail over the flat colour.</summary>
    [CreateAssetMenu(menuName = "Car Party/Surface Library")]
    public class SurfaceLibrary : ScriptableObject
    {
        [Serializable]
        public struct ColorSurface
        {
            public Color32 color;
            /// <summary>Index into the arrays; -1 keeps the colour flat.</summary>
            public int index;
            /// <summary>Drawn as a detail over the colour, else as its own colour.</summary>
            public bool detail;
            /// <summary>Shader _Finish: 0 matte, 1 gloss, 2 metal, 3 chrome, 4 glass, 5 rubber, 6 satin.</summary>
            public byte finish;
        }

        [SerializeField] Shader shader;
        [SerializeField] Texture2DArray albedo, detail, normal, mask;
        [Tooltip("16×16, one pixel a palette cell: R the surface + 1 (0 none), G 1 for a detail, B the finish.")]
        [SerializeField] Texture2D cellSurfaces;
        [Tooltip("One pixel a surface: R its scale (1 / the metres one tile of it covers).")]
        [SerializeField] Texture2D surfaceScales;
        [SerializeField] string[] surfaceNames = Array.Empty<string>();
        [SerializeField] List<ColorSurface> colors = new();

        public Shader Shader => shader;
        public Texture2D CellSurfaces => cellSurfaces;
        public IReadOnlyList<string> SurfaceNames => surfaceNames;

        static SurfaceLibrary instance;
        static bool looked;

        /// <summary>The library, or null while none has been built.</summary>
        public static SurfaceLibrary Instance
        {
            get
            {
                if (!looked || (!instance && Application.isEditor))
                {
                    looked = true;
                    instance = Resources.Load<SurfaceLibrary>("SurfaceLibrary");
                }
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            instance = null;
            looked = false;
        }

        static readonly int AlbedoId = Shader.PropertyToID("_SurfaceAlbedo"), DetailId = Shader.PropertyToID("_SurfaceDetail"),
            NormalId = Shader.PropertyToID("_SurfaceNormal"), MaskId = Shader.PropertyToID("_SurfaceMask"),
            IdsId = Shader.PropertyToID("_SurfaceIds"), ScalesId = Shader.PropertyToID("_SurfaceParams"),
            IndexId = Shader.PropertyToID("_SurfaceIndex"), UseId = Shader.PropertyToID("_SurfaceUse"),
            ObjectSpaceId = Shader.PropertyToID("_SurfaceObjectSpace"), FinishId = Shader.PropertyToID("_Finish");

        /// <summary>The textures on material (one of this shader's).</summary>
        public void Bind(Material material)
        {
            material.SetTexture(AlbedoId, albedo);
            material.SetTexture(DetailId, detail);
            material.SetTexture(NormalId, normal);
            material.SetTexture(MaskId, mask);
            material.SetTexture(IdsId, cellSurfaces);
            material.SetTexture(ScalesId, surfaceScales);
        }

        /// <summary>The surface a code-painted colour stands for (within rounding), if any.</summary>
        public bool TryFind(Color color, out int index, out bool asDetail) => TryFind(color, out index, out asDetail, out _);

        /// <summary>As TryFind(Color, out int, out bool), with the colour's finish (0 matte).</summary>
        public bool TryFind(Color color, out int index, out bool asDetail, out int finish)
        {
            Color32 c = color;
            foreach (var entry in colors)
            {
                var e = entry.color;
                if (Mathf.Abs(e.r - c.r) > 2 || Mathf.Abs(e.g - c.g) > 2 || Mathf.Abs(e.b - c.b) > 2) continue;
                index = entry.index;
                asDetail = entry.detail;
                finish = entry.finish;
                return index >= 0;
            }
            index = -1;
            asDetail = false;
            finish = 0;
            return false;
        }

        /// <summary>Material of color with its surface on it (code-built arena wall, floor...), or null when the colour has none.</summary>
        public Material TryCreate(Color color, float smoothness)
        {
            if (!shader || !TryFind(color, out int index, out bool asDetail, out int finish)) return null;
            var material = new Material(shader) { name = $"Surface_{surfaceNames[Mathf.Clamp(index, 0, surfaceNames.Length - 1)]}" };
            Bind(material);
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat(IndexId, index);
            material.SetFloat(UseId, asDetail ? 1f : 0f);
            material.SetFloat(FinishId, finish);
            return material;
        }

        static MaterialPropertyBlock attachBlock;

        /// <summary>Makes surfaces on root's renderers follow it as it moves (turning wheel, pushed crate); the still world stays world-aligned so floor and wall pieces meet seamlessly.</summary>
        public static void AttachToObject(GameObject root)
        {
            if (!root) return;
            attachBlock ??= new MaterialPropertyBlock();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                bool any = false;
                foreach (var m in renderer.sharedMaterials)
                    if (m && m.HasProperty(ObjectSpaceId)) any = true;
                if (!any) continue;
                renderer.GetPropertyBlock(attachBlock);
                attachBlock.SetFloat(ObjectSpaceId, 1f);
                renderer.SetPropertyBlock(attachBlock);
            }
        }
    }
}
