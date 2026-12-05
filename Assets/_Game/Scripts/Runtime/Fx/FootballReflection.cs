using System.Collections;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Football maps: one look around from over the pitch shortly after load, kept as the map's reflection
    /// (wet asphalt, ice and glass mirror the lamps and the stands). Drawn once, not every frame.</summary>
    [RequireComponent(typeof(ReflectionProbe))]
    public class FootballReflection : MonoBehaviour
    {
        [SerializeField] int size = 128;
        [SerializeField] float delay = 0.8f;
        RenderTexture cube;

        IEnumerator Start()
        {
            if (Application.isBatchMode) yield break;
            yield return new WaitForSeconds(delay);
            var probe = GetComponent<ReflectionProbe>();
            cube = new RenderTexture(size, size, 16, RenderTextureFormat.ARGBHalf)
            {
                dimension = UnityEngine.Rendering.TextureDimension.Cube, useMipMap = true, autoGenerateMips = true, name = "FootballReflection",
            };
            var go = new GameObject("Reflection camera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            if (Camera.main)
            {
                cam.clearFlags = Camera.main.clearFlags;
                cam.backgroundColor = Camera.main.backgroundColor;
            }
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1500f;
            cam.allowHDR = true;
            go.transform.position = transform.position;
            bool ok = cam.RenderToCubemap(cube);
            Destroy(go);
            if (!ok) yield break;
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            probe.customBakedTexture = cube;
        }

        void OnDestroy()
        {
            if (cube) cube.Release();
        }
    }
}
