using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>One mine's hole in the sand: an elliptical basin with an uneven outline.</summary>
    public struct SandCrater
    {
        /// <summary>No crater reaches further, outline included.</summary>
        public const float Reach = 7.4f;

        public Vector3 middle;
        public float radius, depth, cos, sin, aspect, phase, roughness;

        /// <summary>0 outside .. 1 in the middle. Also what the sand shader shows the deeper layer by.</summary>
        public readonly float Depression(float dx, float dz)
        {
            if (dx * dx + dz * dz > Reach * Reach) return 0f;
            float x = cos * dx - sin * dz, z = sin * dx + cos * dz;
            float theta = Mathf.Atan2(z, x);
            float outline = 1f + roughness * (0.65f * Mathf.Sin(theta * 3f + phase) + 0.35f * Mathf.Sin(theta * 5f - phase));
            float distance = Mathf.Sqrt(x * x + z * z / (aspect * aspect));
            float t = Mathf.Clamp01(1f - distance / (radius * outline));
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>A stretch of the minefield's sand. The untouched heights are kept, so a blast works out only the ground round it.</summary>
    public sealed class MineSandChunk
    {
        public readonly Vector3 corner;
        readonly int nx, nz;
        readonly float stepX, stepZ;
        readonly float[] untouched;
        public readonly Vector3[] vertices;
        public readonly Color[] colors;

        public MineSandChunk(Vector3 corner, float width, float length, int nx, int nz, System.Func<float, float, float> height)
        {
            this.corner = corner;
            this.nx = nx;
            this.nz = nz;
            stepX = width / nx;
            stepZ = length / nz;
            untouched = new float[(nx + 1) * (nz + 1)];
            vertices = new Vector3[untouched.Length];
            colors = new Color[untouched.Length];
            for (int z = 0, v = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++, v++)
            {
                untouched[v] = height(corner.x + x * stepX, corner.z + z * stepZ);
                vertices[v] = new Vector3(x * stepX, untouched[v], z * stepZ);
                colors[v] = new Color(0f, 0f, 0f, 1f);
            }
        }

        /// <summary>The ground within a crater's reach of a spot, worked out anew. False: the spot does not reach this stretch.</summary>
        public bool Redraw(Vector3 spot, IReadOnlyList<SandCrater> craters)
        {
            const float Reach = SandCrater.Reach;
            int x0 = Mathf.Max(0, Mathf.CeilToInt((spot.x - Reach - corner.x) / stepX)), x1 = Mathf.Min(nx, Mathf.FloorToInt((spot.x + Reach - corner.x) / stepX));
            int z0 = Mathf.Max(0, Mathf.CeilToInt((spot.z - Reach - corner.z) / stepZ)), z1 = Mathf.Min(nz, Mathf.FloorToInt((spot.z + Reach - corner.z) / stepZ));
            if (x0 > x1 || z0 > z1) return false;
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int v = z * (nx + 1) + x;
                float wx = corner.x + x * stepX, wz = corner.z + z * stepZ, height = untouched[v], deepest = 0f;
                for (int i = 0; i < craters.Count; i++)
                {
                    var crater = craters[i];
                    float depression = crater.Depression(wx - crater.middle.x, wz - crater.middle.z);
                    height -= crater.depth * depression;
                    deepest = Mathf.Max(deepest, depression);
                }
                vertices[v].y = height;
                colors[v].r = deepest;
            }
            return true;
        }
    }
}
