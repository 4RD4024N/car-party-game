using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Fx
{
    /// <summary>
    /// Flat ground ring or pad (CarParty/Fx Marker) in place of a light column or beam. Green says "go here", red says
    /// "taken or danger" (docs/ART_DIRECTION.md). Look only, no collider, casts no shadow.
    /// </summary>
    public static class FxGroundMarker
    {
        public enum Kind { Go, Danger }

        public static readonly Color GoGreen = new(0.15f, 0.9f, 0.35f, 0.35f);
        public static readonly Color DangerRed = new(0.9f, 0.22f, 0.27f, 0.4f);   // Yarış Kırmızısı #E63946

        const float Height = 0.02f, Lift = 0.04f;
        static readonly int ColorId = Shader.PropertyToID("_Color"), BaseColorId = Shader.PropertyToID("_BaseColor"),
            DashesId = Shader.PropertyToID("_Dashes"), SpinId = Shader.PropertyToID("_Spin"), PulseId = Shader.PropertyToID("_Pulse"),
            FillId = Shader.PropertyToID("_Fill");
        static Material goShared, dangerShared;

        public static Color ColorOf(Kind kind) => kind == Kind.Go ? GoGreen : DangerRed;

        /// <summary>New material per caller (colour or fill can be animated). Null when the shader is missing.</summary>
        public static Material NewMaterial(Kind kind)
        {
            var shader = Shader.Find("CarParty/Fx Marker");
            if (!shader || !shader.isSupported) return null;
            var m = new Material(shader) { name = kind == Kind.Go ? "GroundMarkerGo" : "GroundMarkerDanger" };
            // go: solid rim, slow calm pulse; danger: turning dashes, quicker pulse
            m.SetFloat(DashesId, kind == Kind.Go ? 0f : 20f);
            m.SetFloat(SpinId, 0.06f);
            m.SetFloat(PulseId, kind == Kind.Go ? 0.5f : 1.1f);
            m.SetFloat(FillId, 0f);
            Tint(m, ColorOf(kind));
            return m;
        }

        /// <summary>One material per kind, shared by every static marker</summary>
        public static Material Shared(Kind kind)
        {
            if (kind == Kind.Go) return goShared ? goShared : goShared = NewMaterial(kind);
            return dangerShared ? dangerShared : dangerShared = NewMaterial(kind);
        }

        public static void Tint(Material m, Color c)
        {
            if (!m) return;
            m.SetColor(ColorId, c);
            m.SetColor(BaseColorId, c);
        }

        /// <summary>A flat disc of the diameter lying on the ground at the point</summary>
        public static GameObject Create(Transform parent, Vector3 ground, float diameter, Kind kind, Material material = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = kind == Kind.Go ? "MarkerGo" : "MarkerDanger";
            var col = go.GetComponent<Collider>();
            if (col) Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.position = ground + Vector3.up * Lift;
            go.transform.localScale = new Vector3(diameter, Height * 0.5f, diameter);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var m = material ? material : Shared(kind);
            if (m) r.sharedMaterial = m;
            else
            {
                r.enabled = false;
                Debug.LogWarning("FxGroundMarker: CarParty/Fx Marker shader missing");
            }
            return go;
        }
    }
}
