using System;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Localization;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The prize wheel: a car drives into the upright button, the wheel turns the longer the harder it was hit, and the car it stops
    /// on belongs to that player. A module of its own: put it anywhere with <see cref="Place"/>, or drop Prefabs/Party/PrizeWheel in a
    /// scene. Its forward is the way the cars drive into it; it stands on its origin and needs about 11 x 6 m, 10 m high, and a run-up.
    /// </summary>
    public partial class PrizeWheel : MonoBehaviour
    {
        const float ShownFor = 6f, HitEvery = 1f;
        const float PressDepth = 0.3f, TickEvery = 0.045f;

        static readonly Color Ready = Hex(0x23A84B), Waiting = Hex(0x59616B);

        public enum Refusal { NoTurns, AllOwned }

        public static PrizeWheel Active { get; private set; }

        /// <summary>The wheel stopped (or was put away while turning): player's name and colour, the car's id, and whether it is ours.</summary>
        public static event Action<string, Color, string, bool> Won;
        /// <summary>Our own hit that turned nothing, and why.</summary>
        public static event Action<Refusal> Refused;

        float angle, from, stop, seconds, startedAt;
        bool turning, mine;
        string winner, prize;
        Color winnerColour;
        float claimedUntil, nextHit, shownUntil, pressedAt = float.NegativeInfinity;
        int lastEdge;
        float nextTick, flap, nextLook;
        string language;
        bool beaconLit;

        public static PrizeWheel Place(Transform parent, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("PrizeWheel");
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(position, rotation);
            var wheel = go.AddComponent<PrizeWheel>();
            wheel.Build();
            return wheel;
        }

        void OnEnable()
        {
            Active = this;
            Build();
        }

        void OnDisable()
        {
            if (Active == this) Active = null;
            if (turning) Tell(); // the round began before it stopped: the car is won all the same
            turning = false;
        }

        /// <summary>Host: the wheel for one hit, unless it is still turning or showing the last car.</summary>
        public bool Claim(float speed)
        {
            if (Time.time < claimedUntil) return false;
            claimedUntil = Time.time + WheelSpin.Seconds(speed) + 1.5f;
            return true;
        }

        void ButtonHit(Collision collision)
        {
            if (!collision.rigidbody || !collision.rigidbody.TryGetComponent(out NetworkPlayer player)) return;
            // each car is judged on its own machine
            if (!player.IsOwner || player.IsBot || Time.time < nextHit) return;
            float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, transform.forward));
            if (speed < WheelSpin.LightestHit || transform.InverseTransformPoint(player.transform.position).z > 0f) return;
            nextHit = Time.time + HitEvery;
            if (turning || !GameManager.Instance || GameManager.Instance.State != GameState.Lobby) return;

            int slice = WheelTickets.Draw();
            if (slice < 0 || WheelTickets.Left <= 0)
            {
                pressedAt = Time.time;
                Refused?.Invoke(slice < 0 ? Refusal.AllOwned : Refusal.NoTurns);
                return;
            }
            player.HitWheel(speed, slice, UnityEngine.Random.Range(-1f, 1f));
        }

        /// <summary>Every machine: turns to the slice drawn for this player.</summary>
        public void Spin(NetworkPlayer by, float speed, int slice, float within)
        {
            if (turning) Tell();
            int slices = WheelTickets.Cars.Length;
            from = Mathf.Repeat(angle, 360f);
            // another colour each time, the same on every machine: a colour must not give the car away
            int shown = (slice + Mathf.FloorToInt(Mathf.Abs(within) * 1000f)) % slices;
            stop = WheelSpin.Stop(from, speed, shown, slices, within);
            seconds = WheelSpin.Seconds(speed);
            startedAt = pressedAt = Time.time;
            lastEdge = Edge(from);
            winner = by.DisplayName;
            winnerColour = by.Color;
            mine = by.IsOwner && !by.IsBot;
            prize = WheelTickets.Cars[slice];
            turning = true;
            nextLook = 0f;
            SoundBank.PlayAt(SoundBank.Clank, button.position, 0.9f);
        }

        void Tell() => Won?.Invoke(winner, winnerColour, prize, mine);

        // lines between slices gone past the pointer
        static int Edge(float at) => Mathf.FloorToInt(at / (360f / WheelTickets.Cars.Length) + 0.5f);

        void Update()
        {
            if (!disc) return;
            float dt = Time.deltaTime;
            if (turning)
            {
                float t = Time.time - startedAt;
                angle = WheelSpin.At(from, stop, seconds, t);
                int edge = Edge(angle);
                if (edge != lastEdge)
                {
                    lastEdge = edge;
                    flap = 1f;
                    if (Time.time >= nextTick)
                    {
                        nextTick = Time.time + TickEvery;
                        SoundBank.PlayAt(SoundBank.Ratchet, pointer.position, 0.55f);
                    }
                }
                if (t >= seconds) Stopped();
                disc.localRotation = Quaternion.Euler(0f, 0f, -angle);
            }

            flap = Mathf.MoveTowards(flap, 0f, dt * 7f);
            pointer.localRotation = Quaternion.Euler(0f, 0f, -20f * flap);

            // in at once, out again slowly
            float since = Time.time - pressedAt;
            float pressed = since < 0.06f ? since / 0.06f : 1f - Mathf.Clamp01((since - 0.35f) / 0.5f);
            button.localPosition = Vector3.forward * (PressDepth * pressed);
            foreach (var spring in springs) spring.localScale = new Vector3(1f, 1f, 1f - PressDepth * pressed / SpringLength);

            // the beacon: on while it turns, quick when it has stopped on a car
            float beat = turning ? 2f : Time.time < shownUntil ? 5f : 0f;
            bool lit = beat > 0f && Mathf.Repeat(Time.time * beat, 1f) < 0.5f;
            if (lit != beaconLit)
            {
                beaconLit = lit;
                Tint(beacon, "Lamp", lit ? LampOn : LampOff, lit ? 3f : 0f);
            }

            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 0.25f;
                Look();
            }
        }

        void Stopped()
        {
            turning = false;
            angle = stop;
            shownUntil = Time.time + ShownFor;
            nextLook = 0f;
            Tell();
            SoundBank.PlayBig(SoundBank.Celebrate, disc.position, 0.9f, 20f, 140f);
            for (int i = 0; i < 70; i++)
            {
                Vector3 at = disc.position + transform.right * UnityEngine.Random.Range(-3.4f, 3.4f) - transform.forward * 1.3f + Vector3.up * 3f;
                Vector3 way = Vector3.up * UnityEngine.Random.Range(1f, 5f) - transform.forward * UnityEngine.Random.Range(1f, 5f);
                if (!FxBursts.Confetti(at, way, 0.6f, SliceColour(i % 12, 12))) break;
            }
        }

        // what this machine's player reads: their own turns, green while a hit would turn it
        void Look()
        {
            if (language != Loc.Language)
            {
                language = Loc.Language;
                WriteWord(Loc.T("lobby.wheel.hit"));
            }
            int turns = WheelTickets.Left;
            bool any = WheelTickets.Pool().Count > 0;
            Tint(pad, "Pad", any && turns > 0 && !turning ? Ready : Waiting);
            // the pit board: a line to say what, a big one to say how many or who
            bool shown = Time.time < shownUntil;
            Write(boardHead, turning || shown ? winner : Loc.T(!any ? "lobby.wheel.board.all" : turns > 0 ? "lobby.wheel.board.turns" : "lobby.wheel.board.none"), 0.3f, 2.2f);
            Write(boardLine, turning ? "?" : shown ? CarModelLibrary.ShownName(prize) : !any ? WheelTickets.Cars.Length + "/" + WheelTickets.Cars.Length : turns > 0 ? turns.ToString() : "+1", 0.8f, 2.2f);
        }
    }
}
