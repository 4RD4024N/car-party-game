using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Switches realtime lights off while every camera is far past their reach. A light another script toggles is left alone after that.</summary>
    public sealed class FarLightCull : MonoBehaviour
    {
        const float Margin = 45f, Every = 0.3f;

        sealed class Entry { public Light light; public bool culled; }
        readonly List<Entry> lights = new();
        readonly HashSet<Light> owned = new();
        float next;

        void Start()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var l in root.GetComponentsInChildren<Light>(true))
                    if (l.type is LightType.Point or LightType.Spot && l.bakingOutput.lightmapBakeType != LightmapBakeType.Baked && l.enabled)
                        lights.Add(new Entry { light = l });
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Every;
            var cameras = Camera.allCameras;
            if (cameras.Length == 0) return;
            foreach (var e in lights)
            {
                var l = e.light;
                if (!l || owned.Contains(l)) continue;
                // someone else turned it back on (or off): theirs from now on
                if (e.culled == l.enabled)
                {
                    owned.Add(l);
                    continue;
                }
                float reach = l.range + Margin, reach2 = reach * reach;
                bool near = false;
                var at = l.transform.position;
                foreach (var c in cameras)
                    if ((c.transform.position - at).sqrMagnitude < reach2) { near = true; break; }
                if (near == !e.culled) continue;
                e.culled = !near;
                l.enabled = near;
            }
        }

        void OnDisable()
        {
            foreach (var e in lights)
                if (e.light && e.culled && !owned.Contains(e.light)) e.light.enabled = true;
            foreach (var e in lights) e.culled = false;
        }
    }
}
