using System.Reflection;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>For the stills: the paint war's floor as it looks halfway through a round.</summary>
    public static class PaintPreview
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        public static void Show(GameMode mode)
        {
            var type = typeof(PaintMode);
            var grid = (PaintGrid)type.GetProperty("Grid", Any).GetValue(mode);
            var random = new System.Random(5);
            for (int car = 0; car < 8; car++)
            {
                float x = 60f + 37f * Mathf.Sin((22.5f + car * 45f) * Mathf.Deg2Rad), z = 60f + 37f * Mathf.Cos((22.5f + car * 45f) * Mathf.Deg2Rad);
                float yaw = (202.5f + car * 45f) * Mathf.Deg2Rad, turn = 0f;
                for (int step = 0; step < 420; step++)
                {
                    if (step % 24 == 0) turn = ((float)random.NextDouble() - 0.5f) * 0.14f;
                    float nextYaw = yaw + turn, nx = x + Mathf.Sin(nextYaw), nz = z + Mathf.Cos(nextYaw);
                    if (nx < 9f || nz < 9f || nx > 111f || nz > 111f || grid.IsSolid((int)(nx / grid.Texel), (int)(nz / grid.Texel)))
                    {
                        yaw += 0.5f;
                        continue;
                    }
                    grid.StampSweep(x, z, yaw, nx, nz, nextYaw, 1f, 2.25f, (byte)(car + 1));
                    (x, z, yaw) = (nx, nz, nextYaw);
                }
            }
            for (int i = 0; i < 6; i++) grid.StampDisc(20f + (float)random.NextDouble() * 80f, 20f + (float)random.NextDouble() * 80f, 7.5f, (byte)(1 + i));
            type.GetMethod("FlushPaint", Any).Invoke(mode, null);
        }
    }
}
