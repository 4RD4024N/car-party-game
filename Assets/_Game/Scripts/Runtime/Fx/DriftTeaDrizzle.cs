using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// The light drizzle of "Rize Çay Bahçeleri" (Map_Drift_Pass): one particle system kept over the camera, its streaks left in the world as it moves.
    /// Visual only; stops when the camera leaves the map.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class DriftTeaDrizzle : MonoBehaviour
    {
        public const string MapName = "Rize Çay Bahçeleri";

        [Tooltip("The camera this near the map's middle (m): it rains over it.")]
        [SerializeField] float reach = 900f;
        [SerializeField] Vector3 middle;
        [SerializeField] float above = 13f, ahead = 12f;
        ParticleSystem system;

        public void Configure(Vector3 middle, float reach)
        {
            this.middle = middle;
            this.reach = reach;
        }

        void Awake() => system = GetComponent<ParticleSystem>();

        void LateUpdate()
        {
            var cam = Camera.main;
            bool here = cam && (cam.transform.position - middle).sqrMagnitude < reach * reach;
            if (here)
            {
                Vector3 forward = cam.transform.forward;
                forward.y = 0f;
                transform.position = cam.transform.position + Vector3.up * above + forward.normalized * ahead;
                if (!system.isPlaying) system.Play();
            }
            else if (system.isPlaying) system.Stop();
        }
    }
}
