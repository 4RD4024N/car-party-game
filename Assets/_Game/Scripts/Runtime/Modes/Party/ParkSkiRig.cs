using System;
using System.Collections.Generic;
using CarParty.Core;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// PARK USTASI's ski resort (Map_Park_Ski): clock-driven chairlift over the lot, bay beams, swaying pines.
    /// The black ice is the scene's own (a DriveSurfaceTag on each patch): the same on every machine with nothing to send.
    /// </summary>
    public class ParkSkiRig : MonoBehaviour
    {
        /// <summary>Cable speed (m/s)</summary>
        public const float ChairSpeed = 2.6f;
        // heading is read off the loop this far ahead and behind, so a chair turns round a sheave instead of snapping
        const float Lead = 1.6f;

        [SerializeField] ParkingHallView hall;
        [Tooltip("One carrier a chair: the grip on the cable, the chair hanging under it.")]
        [SerializeField] Transform[] chairs = Array.Empty<Transform>();
        [Tooltip("Local: the cable's loop, up one side and back down the other.")]
        [SerializeField] Vector3[] loop = Array.Empty<Vector3>();
        [SerializeField] Transform[] crowns = Array.Empty<Transform>();

#if UNITY_EDITOR
        public void Configure(ParkingHallView hall, Transform[] chairs, Vector3[] loop, Transform[] crowns)
        {
            this.hall = hall;
            this.chairs = chairs;
            this.loop = loop;
            this.crowns = crowns;
            along = null;
        }
#endif

        float[] along;
        float total;
        Quaternion[] crownRest = Array.Empty<Quaternion>();
        readonly Dictionary<int, (GameObject beam, Material material)> beams = new();

        void Awake()
        {
            crownRest = new Quaternion[crowns.Length];
            for (int i = 0; i < crowns.Length; i++) if (crowns[i]) crownRest[i] = crowns[i].localRotation;
            Place(Now());
        }

        void OnDestroy()
        {
            foreach (var b in beams.Values) if (b.material) Destroy(b.material);
            beams.Clear();
        }

        static double Now()
        {
            var network = NetworkManager.Singleton;
            return network && network.IsListening ? network.ServerTime.FixedTime : Time.fixedTimeAsDouble;
        }

        void Measure()
        {
            along = new float[loop.Length + 1];
            for (int i = 0; i < loop.Length; i++)
                along[i + 1] = along[i] + Vector3.Distance(loop[i], loop[(i + 1) % loop.Length]);
            total = along[loop.Length];
        }

        // local point this far round the loop
        Vector3 At(double distance)
        {
            float d = (float)(distance - Math.Floor(distance / total) * total);
            int i = 0;
            while (i < loop.Length - 1 && along[i + 1] <= d) i++;
            float span = along[i + 1] - along[i];
            return Vector3.Lerp(loop[i], loop[(i + 1) % loop.Length], span > 0.001f ? (d - along[i]) / span : 0f);
        }

        /// <summary>Every chair where the clock says: the same on every machine</summary>
        public void Place(double now)
        {
            if (loop.Length < 3 || chairs.Length == 0) return;
            if (along == null || along.Length != loop.Length + 1) Measure();
            if (total < 1f) return;
            double head = now * ChairSpeed;
            double gap = total / (double)chairs.Length;
            float t = (float)(now - Math.Floor(now / 3600.0) * 3600.0);
            for (int i = 0; i < chairs.Length; i++)
            {
                if (!chairs[i]) continue;
                double d = head + i * gap;
                Vector3 way = At(d + Lead) - At(d - Lead);
                way.y = 0f;
                var heading = way.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(transform.TransformDirection(way), Vector3.up) : chairs[i].rotation;
                // hangs plumb whatever the cable's slope, rocking a little
                var rock = Quaternion.AngleAxis(Mathf.Sin(t * 0.9f + i * 1.3f) * 2.4f, Vector3.forward)
                           * Quaternion.AngleAxis(Mathf.Sin(t * 0.7f + i * 2.1f) * 1.6f, Vector3.right);
                chairs[i].SetPositionAndRotation(transform.TransformPoint(At(d)), heading * rock);
            }
        }

        void Update()
        {
            Place(Now());
            float t = Time.time;
            for (int i = 0; i < crowns.Length; i++)
                if (crowns[i])
                    crowns[i].localRotation = Quaternion.AngleAxis(Mathf.Sin(t * 1.1f + i * 1.7f) * 1.8f, Vector3.right)
                                              * Quaternion.AngleAxis(Mathf.Sin(t * 0.8f + i) * 1.3f, Vector3.forward) * crownRest[i];
            Beams();
        }

        void Beams()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            int count = hall ? hall.Bays.Length : 0;
            bool on = net && gm && gm.IsSpawned && gm.Mode is ParkingMode
                      && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd && net.CellCount == count;
            bool cars = on && net.ParkedCarCount == count;
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 6f);
            for (int i = 0; i < count; i++)
            {
                bool lit = on && net.Cell(i) == 1 && !(cars && net.ParkedCar(i) != 0);
                beams.TryGetValue(i, out var shown);
                if (!lit)
                {
                    if (!shown.beam) continue;
                    Destroy(shown.beam);
                    if (shown.material) Destroy(shown.material);
                    beams.Remove(i);
                    continue;
                }
                if (!shown.beam)
                {
                    shown = NewBeam(i);
                    beams[i] = shown;
                }
                if (shown.material) ArenaKit.SetColor(shown.material, new Color(0.3f, 1f, 0.45f, 0.25f * pulse));
            }
        }

        (GameObject, Material) NewBeam(int bay)
        {
            Vector3 at = hall.transform.TransformPoint(hall.Bays[bay].position);
            var material = ArenaKit.Fade(new Color(0.3f, 1f, 0.45f, 0.25f));
            var holder = new GameObject($"BayBeam_{bay}");
            holder.transform.SetParent(transform, false);
            holder.transform.position = at;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(holder.transform, false);
            go.transform.localPosition = Vector3.up * 14f;
            go.transform.localScale = new Vector3(2.4f, 14f, 2.4f);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var sign = ArenaKit.Model(holder.transform, "ParkTargetSign");
            if (sign) sign.transform.position = at + Vector3.up * 3.5f;
            return (holder, material);
        }
    }
}
