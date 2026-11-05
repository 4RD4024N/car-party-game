using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// A bolt of lightning between two points for a moment (<see cref="FxBursts.Zap"/>): a jagged line of light,
    /// struck anew every few frames, with a fainter branch, thinning and fading out over its life.
    /// </summary>
    public sealed class FxBolt : MonoBehaviour
    {
        const int Points = 18;
        const float Reshape = 0.035f;

        LineRenderer main, branch;
        Vector3 from, to;
        float width, life, age, nextShape;
        Color color;

        public static void Strike(Vector3 to, Vector3 from, float width, Color color, Material material, float life)
        {
            var go = new GameObject("Bolt");
            var bolt = go.AddComponent<FxBolt>();
            bolt.from = from;
            bolt.to = to;
            bolt.width = width;
            bolt.color = color;
            bolt.life = life;
            bolt.main = bolt.Line("Main", material, Points);
            bolt.branch = bolt.Line("Branch", material, Points / 2);
            bolt.Shape();
            bolt.Fade(0f);
        }

        LineRenderer Line(string name, Material material, int count)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.positionCount = count;
            line.useWorldSpace = true;
            line.textureMode = LineTextureMode.Stretch;
            line.alignment = LineAlignment.View;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= life)
            {
                Destroy(gameObject);
                return;
            }
            if (age >= nextShape) Shape();
            Fade(age / life);
        }

        // A new jagged path: points along the line pushed sideways, most in the middle, none at the ends.
        void Shape()
        {
            nextShape = age + Reshape;
            Vector3 along = to - from;
            float length = along.magnitude;
            Vector3 side = Vector3.Cross(along, Vector3.right).normalized, side2 = Vector3.Cross(along, side).normalized;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                float swing = Mathf.Sin(t * Mathf.PI) * length * 0.05f;
                main.SetPosition(i, from + along * t + (side * Random.Range(-1f, 1f) + side2 * Random.Range(-1f, 1f)) * swing);
            }
            // The branch: off the bolt's upper half, a short crooked arm to one side.
            int start = Random.Range(3, Points / 2);
            Vector3 origin = main.GetPosition(start);
            Vector3 heading = (along.normalized + (side * Random.Range(-1f, 1f) + side2 * Random.Range(-1f, 1f)) * 0.8f).normalized;
            int count = branch.positionCount;
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f);
                branch.SetPosition(i, origin + heading * length * 0.25f * t
                    + (side * Random.Range(-1f, 1f) + side2 * Random.Range(-1f, 1f)) * length * 0.02f * t);
            }
        }

        void Fade(float t)
        {
            // Flickering: bright, dimmer, bright again, gone.
            float flicker = Mathf.Lerp(1f, 0.35f, t) * (0.7f + 0.3f * Mathf.Abs(Mathf.Sin(age * 60f)));
            var c = new Color(color.r, color.g, color.b, flicker);
            main.startColor = main.endColor = c;
            main.widthMultiplier = width * Mathf.Lerp(1f, 0.4f, t);
            branch.startColor = c;
            branch.endColor = new Color(c.r, c.g, c.b, 0f);
            branch.widthMultiplier = width * 0.5f * Mathf.Lerp(1f, 0.3f, t);
        }
    }
}
