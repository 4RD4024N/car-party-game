using CarParty.Audio;
using CarParty.Cars;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The lobby's car bowling: ten giant pins (networked props) on a lane. A roll is over once a pin is down and they
    /// have all come to rest: every machine hears how it went from what it sees (a strike: the stand cheers; else a
    /// pin-count chime), and a few seconds later the host stands the pins up on their spots again - once no car is on
    /// the pin deck, so none is stood up inside one. Nothing else is synced: the pins' own poses are.
    /// </summary>
    public class LobbyBowling : MonoBehaviour
    {
        [SerializeField] Rigidbody[] pins = new Rigidbody[0];
        [SerializeField] float deckRadius = 7f;   // round this (the marker, mid-deck) a car keeps the pins from being stood up

        const float DownTilt = 0.75f;         // the pin's up · world up under this: lying down
        const float DownMoved = 1.2f;         // m from its spot: knocked away
        const float StillSpeed = 0.25f;       // m/s: a pin slower than this is at rest
        const float SettleTime = 1.2f;        // s all at rest before the roll is called
        const float ResetAfter = 3.5f;        // s after the call before they are stood up again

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
                // From its motion, not its body: a client's pins are proxies that only follow the host.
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
                rolling = false;   // stood up again (here by the host, or its poses arrived)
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

        // Host: every pin back on its spot, still.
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
