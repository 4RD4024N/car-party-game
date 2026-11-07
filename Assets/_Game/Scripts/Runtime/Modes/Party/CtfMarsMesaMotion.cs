using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The small looks of the Mars mesas, the same on every machine near enough and touching nothing: a dish turning, a
    /// lamp pulsing, a far rover crawling round its ellipse. It also frees the mesh or material its object was given.
    /// </summary>
    public sealed class CtfMarsMesaMotion : MonoBehaviour
    {
        float spin;
        Material glow;
        Color glowColor;
        float glowRate, glowPhase;
        bool orbiting;
        Vector3 orbitCentre;
        float radiusX, radiusZ, orbitRate, orbitPhase;
        Mesh ownMesh;

        public void Spin(float degreesPerSecond) => spin = degreesPerSecond;

        public void Pulse(Color color, float rate, float phase)
        {
            glowColor = color;
            glowRate = rate;
            glowPhase = phase;
            glow = ArenaKit.Glow(color, 2.5f);
            var look = GetComponent<Renderer>();
            look.sharedMaterial = glow;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Orbit(Vector3 centre, float rx, float rz, float rate, float phase)
        {
            orbiting = true;
            orbitCentre = centre;
            radiusX = rx;
            radiusZ = rz;
            orbitRate = rate;
            orbitPhase = phase;
        }

        public void OwnMesh(Mesh mesh) => ownMesh = mesh;

        void Update()
        {
            if (spin != 0f) transform.Rotate(0f, spin * Time.deltaTime, 0f, Space.World);
            if (glow)
                ArenaKit.SetGlow(glow, glowColor, 0.7f + 3.2f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.time * glowRate + glowPhase), 3f));
            if (orbiting)
            {
                float t = Time.time * orbitRate + orbitPhase;
                Vector3 at = new(orbitCentre.x + Mathf.Cos(t) * radiusX, transform.position.y, orbitCentre.z + Mathf.Sin(t) * radiusZ);
                Vector3 heading = new(-Mathf.Sin(t) * radiusX, 0f, Mathf.Cos(t) * radiusZ);
                transform.SetPositionAndRotation(at, ArenaKit.Flat(heading));
            }
        }

        void OnDestroy()
        {
            if (glow) Destroy(glow);
            if (ownMesh) Destroy(ownMesh);
        }
    }
}
