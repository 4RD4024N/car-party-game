using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves at the red light's Lale Bahçeleri, on every machine from the host's light: the mills' sails race on
    /// green, slow on amber and stand dead still on red (the big mill is the watcher); the barge between the bridges
    /// stops with them. Only looks, so nothing here is synced or touches a car.
    /// </summary>
    public sealed class RedLightTulipRig : MonoBehaviour
    {
        const float GreenSpin = 62f, AmberSpin = 16f, IdleSpin = 20f;  // degrees a second
        const float SpinUp = 70f, SpinDown = 170f;                     // degrees a second, each second

        readonly List<(Transform sails, Quaternion rest, float rate)> mills = new();
        readonly List<(Transform boat, Vector3 home, float reach, float phase)> boats = new();
        readonly List<Mesh> meshes = new();
        RedLightMode mode;
        float spin = IdleSpin, angle, drift;

        public void Init(RedLightMode owner) => mode = owner;

        /// <summary>A mill's sails: they turn about their own Z, through the box's middle (the hub).</summary>
        public void AddSails(Transform sails, float rate = 1f)
        {
            mills.Add((sails, sails.rotation, rate));
            Fx.SurfaceLibrary.AttachToObject(sails.gameObject);
        }

        /// <summary>A boat bobbing at home; with a reach, it also goes to and fro along the canal, that far either way.</summary>
        public void AddBoat(Transform boat, float reach)
        {
            boats.Add((boat, boat.position, reach, boats.Count * 1.7f));
            Fx.SurfaceLibrary.AttachToObject(boat.gameObject);
        }

        public void Own(Mesh mesh) => meshes.Add(mesh);

        void Update()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool live = net && gm && gm.IsSpawned && gm.Mode == mode && gm.State == GameState.Playing;
            int phase = live ? net.Phase : RedLightMode.Idle;
            float want = phase switch
            {
                RedLightMode.Green => GreenSpin,
                RedLightMode.Amber => AmberSpin,
                RedLightMode.Red => 0f,
                _ => IdleSpin,
            };
            spin = Mathf.MoveTowards(spin, want, (want < spin ? SpinDown : SpinUp) * Time.deltaTime);
            angle = Mathf.Repeat(angle + spin * Time.deltaTime, 360f);
            drift += spin / GreenSpin * Time.deltaTime;

            foreach (var (sails, rest, rate) in mills)
                if (sails) sails.rotation = rest * Quaternion.Euler(0f, 0f, angle * rate);
            for (int i = 0; i < boats.Count; i++)
            {
                var (boat, home, reach, shift) = boats[i];
                if (!boat) continue;
                Vector3 at = home;
                at.z += Mathf.Sin(drift * 0.16f + shift) * reach;
                at.y += Mathf.Sin(Time.time * 0.9f + shift) * 0.035f;
                boat.position = at;
            }
        }

        void OnDestroy()
        {
            foreach (var mesh in meshes)
                if (mesh) Destroy(mesh);
        }
    }
}
