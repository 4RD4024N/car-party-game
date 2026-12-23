using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Fx
{
    /// <summary>The light the game's own sky sheds on everything, as spherical harmonics: the map's three ambient colours keep their
    /// brightness and tint by height, and the sun's side of the sky is brighter and warmer than the far one, as the sky is drawn.
    /// Follows whatever sets <see cref="RenderSettings"/>' colours; flat and hand-lit rooms (a rig's own probe) are left alone.</summary>
    public static class SkyAmbient
    {
        const int Around = 24, Up = 12;
        // the sun side's share: whole would put a second, soft sun next to the real one
        const float Share = 0.7f;
        static Color sky, equator, ground;
        static Vector3 sunwards;
        static SkyLook look;
        static float strength;
        static bool made;
        static SphericalHarmonicsL2 probe;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            made = false;
            Enabled = false;
        }

        /// <summary>Off while a rig lights the map with a probe of its own.</summary>
        public static bool Enabled { get; set; }

        /// <summary>Call before the cameras draw: whoever changed the ambient colours this frame has by then.</summary>
        public static void Keep(in SkyLook shown)
        {
            var mode = RenderSettings.ambientMode;
            if (!Enabled || mode != AmbientMode.Trilight && mode != AmbientMode.Custom) return;
            var sun = RenderSettings.sun;
            var towards = sun ? -sun.transform.forward : Vector3.up;
            // a room under a dimmed sun has no bright side
            float now = sun && sun.isActiveAndEnabled ? Mathf.Clamp01(sun.intensity) * Share : 0f;
            if (!made || sky != RenderSettings.ambientSkyColor || equator != RenderSettings.ambientEquatorColor || ground != RenderSettings.ambientGroundColor
                || Mathf.Abs(now - strength) > 0.02f || Vector3.Dot(towards, sunwards) < 0.9995f || SkyLook.Distance(shown, look) > 0.05f)
            {
                made = true;
                (sky, equator, ground) = (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor);
                (sunwards, strength, look) = (towards, now, shown);
                probe = Project(shown, sky.linear, equator.linear, ground.linear, towards, now);
            }
            // under Trilight Unity makes the probe itself; the three colours stay readable under Custom, for whoever saves and restores them
            if (mode != AmbientMode.Custom) RenderSettings.ambientMode = AmbientMode.Custom;
            if (RenderSettings.ambientProbe != probe) RenderSettings.ambientProbe = probe;
        }

        static SphericalHarmonicsL2 Project(in SkyLook look, Color sky, Color equator, Color ground, Vector3 sunwards, float strength)
        {
            var sum = new SphericalHarmonicsL2();
            var row = new Color[Around];
            for (int v = 0; v < Up; v++)
            {
                // rows of equal solid angle
                float y = 1f - (v + 0.5f) / Up * 2f, flat = Mathf.Sqrt(1f - y * y);
                var level = y > 0f ? Color.Lerp(equator, sky, y) : Color.Lerp(equator, ground, -y);
                var plain = Plain(look, y);
                var mean = Color.black;
                for (int u = 0; u < Around; u++)
                {
                    float a = (u + 0.5f) / Around * Mathf.PI * 2f;
                    row[u] = plain + Glow(look, new Vector3(Mathf.Cos(a) * flat, y, Mathf.Sin(a) * flat), sunwards) * strength;
                    mean += row[u] / Around;
                }
                for (int u = 0; u < Around; u++)
                {
                    float a = (u + 0.5f) / Around * Mathf.PI * 2f;
                    var c = new Color(level.r * row[u].r / Mathf.Max(mean.r, 1e-3f), level.g * row[u].g / Mathf.Max(mean.g, 1e-3f), level.b * row[u].b / Mathf.Max(mean.b, 1e-3f));
                    sum.AddDirectionalLight(new Vector3(Mathf.Cos(a) * flat, y, Mathf.Sin(a) * flat), c, 1f);
                }
            }
            // one light of colour c from every side adds up to c, however many it is split into
            var one = new SphericalHarmonicsL2();
            for (int v = 0; v < Up; v++)
                for (int u = 0; u < Around; u++)
                {
                    float y = 1f - (v + 0.5f) / Up * 2f, flat = Mathf.Sqrt(1f - y * y), a = (u + 0.5f) / Around * Mathf.PI * 2f;
                    one.AddDirectionalLight(new Vector3(Mathf.Cos(a) * flat, y, Mathf.Sin(a) * flat), Color.white, 1f);
                }
            return sum * (1f / Mathf.Max(one[0, 0] / WhiteLevel, 1e-4f));
        }

        // the first coefficient of plain white ambient light
        static readonly float WhiteLevel = White();

        static float White()
        {
            var white = new SphericalHarmonicsL2();
            white.AddAmbientLight(Color.white);
            return white[0, 0];
        }

        // PartySkybox's sky without what differs round it, and what does
        static Color Plain(in SkyLook look, float y)
        {
            if (y < 0f) return Color.Lerp(look.horizon.linear, look.ground.linear, Mathf.SmoothStep(0f, 1f, -y / 0.3f));
            var c = Color.Lerp(look.horizon.linear, look.mid.linear, Mathf.SmoothStep(0f, 1f, y / 0.32f));
            return Color.Lerp(c, look.zenith.linear, Mathf.SmoothStep(0f, 1f, (y - 0.2f) / 0.7f));
        }

        static Color Glow(in SkyLook look, Vector3 dir, Vector3 sunwards)
        {
            if (dir.y < -0.02f) return Color.black;
            float dot = Mathf.Max(0f, Vector3.Dot(dir, sunwards));
            float halo = Mathf.Pow(dot, 8f) * 0.35f + Mathf.Pow(dot, 48f) * 0.55f;
            float low = 1f - Mathf.Clamp01(sunwards.y * 3f);
            float round = Mathf.Max(0f, Vector2.Dot(new Vector2(dir.x, dir.z).normalized, new Vector2(sunwards.x, sunwards.z).normalized));
            float arc = round * round * round * Mathf.Pow(1f - Mathf.Abs(dir.y), 6f) * low * 0.35f;
            return look.sun.linear * ((halo + arc) * look.sunGlow);
        }
    }
}
