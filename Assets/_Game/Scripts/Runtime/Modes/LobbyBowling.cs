using CarParty.Audio;
using CarParty.Cars;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Lobby car bowling: networked pins on a lane; every machine judges a roll from what it sees, the host stands the pins up again once no car is on the deck</summary>
    public class LobbyBowling : MonoBehaviour
    {
        [SerializeField] Rigidbody[] pins = new Rigidbody[0];
        [SerializeField] float deckRadius = 7f;

        const float DownTilt = 0.75f;
        const float DownMoved = 1.2f;
        const float StillSpeed = 0.25f;
        const float SettleTime = 1.2f;
        const float ResetAfter = 3.5f;

        Vector3[] homePosition;
        Quaternion[] homeRotation;
        Vector3[] lastPosition;
        bool rolling, called;
        float stillFor, calledAt;
        float nextCarScan;
        CarController[] cars = new CarController[0];

        public void Configure(Rigidbody[] pinBodies) => pins = pinBodies;

        void Start()
        {
            homePosition = new Vector3[pins.Length];
            homeRotation = new Quaternion[pins.Length];
            lastPosition = new Vector3[pins.Length];
            for (int i = 0; i < pins.Length; i++)
            {
                if (!pins[i]) continue;
                homePosition[i] = lastPosition[i] = pins[i].transform.position;
                homeRotation[i] = pins[i].transform.rotation;
            }
        }

        static bool IsHost
        {
            get
            {
                var net = NetworkManager.Singleton;
                return !net || !net.IsListening || net.IsServer;
            }
        }

        bool Down(int i)
        {
            var t = pins[i].transform;
            return Vector3.Dot(t.up, Vector3.up) < DownTilt || (t.position - homePosition[i]).sqrMagnitude > DownMoved * DownMoved;
        }

        void Update()
        {
            if (homePosition == null || pins.Length == 0) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            int down = 0;
            bool moving = false;
            for (int i = 0; i < pins.Length; i++)
            {
                if (!pins[i]) continue;
                var p = pins[i].transform.position;
                // from its motion, not its body: client pins are proxies following the host
                if ((p - lastPosition[i]).sqrMagnitude > StillSpeed * StillSpeed * dt * dt) moving = true;
                lastPosition[i] = p;
                if (Down(i)) down++;
            }

            if (!rolling)
            {
                if (down == 0) return;
                rolling = true;
                called = false;
                stillFor = 0f;
            }

            stillFor = moving ? 0f : stillFor + dt;
            if (!called)
            {
                if (stillFor < SettleTime) return;
                called = true;
                calledAt = Time.time;
                Call(down);
                return;
            }

            if (down == 0)
            {
                rolling = false;
                SoundBank.PlayAt(SoundBank.Ratchet, transform.position, 0.7f);
                return;
            }
            if (IsHost && Time.time - calledAt >= ResetAfter && !CarOnDeck()) StandUp();
        }

        void Call(int down)
        {
            if (down >= pins.Length)
                SoundBank.PlayBig(SoundBank.Celebrate, transform.position, 0.9f, 20f, 140f);
            else
                SoundBank.PlayAt(SoundBank.Ding, transform.position, 0.8f);
        }

        bool CarOnDeck()
        {
            if (Time.time >= nextCarScan)
            {
                cars = FindObjectsByType<CarController>();
                nextCarScan = Time.time + 0.5f;
            }
            foreach (var car in cars)
                if (car && car.isActiveAndEnabled && (car.transform.position - transform.position).sqrMagnitude < deckRadius * deckRadius) return true;
            return false;
        }

        void StandUp()
        {
            for (int i = 0; i < pins.Length; i++)
            {
                var b = pins[i];
                if (!b) continue;
                if (!b.isKinematic)
                {
                    b.linearVelocity = Vector3.zero;
                    b.angularVelocity = Vector3.zero;
                }
                b.position = homePosition[i];
                b.rotation = homeRotation[i];
                b.transform.SetPositionAndRotation(homePosition[i], homeRotation[i]);
                if (b.TryGetComponent(out NetworkTransform networkTransform) && networkTransform.IsSpawned)
                    networkTransform.Teleport(homePosition[i], homeRotation[i], b.transform.localScale);
                lastPosition[i] = homePosition[i];
            }
        }
    }
}
