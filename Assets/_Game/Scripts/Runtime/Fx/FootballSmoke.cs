using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Thin columns of steam or smoke at a football map's markers (roof vents, far craters).</summary>
    public class FootballSmoke : MonoBehaviour
    {
        [SerializeField] Transform[] points = System.Array.Empty<Transform>();
        [SerializeField] float scale = 1f;

        public void Configure(Transform[] points, float scale)
        {
            this.points = points ?? System.Array.Empty<Transform>();
            this.scale = scale;
        }

        void Start()
        {
            if (Application.isBatchMode) return;
            foreach (var point in points)
                if (point) FxEmitters.SmokeColumn(transform, point.position, scale);
        }
    }
}
