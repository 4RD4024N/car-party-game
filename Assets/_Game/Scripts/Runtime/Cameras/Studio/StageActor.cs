using CarParty.Cars;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Cameras.Studio
{
    /// <summary>A car on the stage: the player's own prefab, never spawned on the network (so no mode counts it), moved by a take or
    /// standing on its spot. It shows the drive the way another player's car does: from its states, not by physics</summary>
    public sealed class StageActor
    {
        public StagePart Part;
        public NetworkPlayer Player { get; }
        public CarController Car { get; }

        readonly CarVisuals visuals;
        readonly CarLights lights;
        Vector3 velocity;
        bool moving, placed;
        float shownAt;

        /// <summary>When its drive is over on the scene's clock (0 for a parked car).</summary>
        public float End => Part.Take != null ? Part.Delay + Part.Take.Duration : 0f;

        public StageActor(GameObject prefab, in StagePart part, int horn)
        {
            Part = part;
            var go = Object.Instantiate(prefab, part.Position, part.Rotation);
            go.name = "StageCar";
            Object.DontDestroyOnLoad(go);
            Player = go.GetComponent<NetworkPlayer>();
            Car = go.GetComponent<CarController>();
            visuals = go.GetComponent<CarVisuals>();
            lights = go.GetComponent<CarLights>();
            if (go.TryGetComponent(out CarInput input)) input.enabled = false;
            if (go.TryGetComponent(out CarNetworkTransform sync)) sync.enabled = false;
            Car.Simulate = false;
            Car.OnRails = true;
            Car.ProxyPathVelocity = () => velocity;
            Car.ProxyYawRate = null;
            // placed every frame: the body's own smoothing would fight it
            Car.Body.interpolation = RigidbodyInterpolation.None;
            if (lights)
            {
                lights.HornStyle = horn;
                lights.AutoHeadlights = true;
            }
            ApplyLook();
            LeavePhysics();
        }

        // only seen: the player drives through it. A new body switches its colliders on again
        void LeavePhysics()
        {
            foreach (var c in Car.AllColliders)
                if (c && c.enabled) c.enabled = false;
        }

        public void ApplyLook()
        {
            Car.SetColor(Part.Look.color);
            if (visuals) visuals.SetLook(Part.Look);
            placed = false;
        }

        /// <summary>How high a car's origin stands over the road at rest: models differ in wheels and stance.</summary>
        public static float RideHeightOf(CarController car)
        {
            if (!car || car.Sim == null || car.Wheels.Count == 0) return 0f;
            float anchors = 0f;
            foreach (var wheel in car.Wheels) anchors += wheel.anchor ? wheel.anchor.localPosition.y : 0f;
            return car.WheelRadius + car.Sim.Profile.wheelCenterBelowAnchor - anchors / car.Wheels.Count;
        }

        /// <summary>Shows the car as it is at a moment of the scene; <paramref name="running"/>: the clock is going.</summary>
        public void Show(float clock, bool running)
        {
            LeavePhysics();

            float time = clock - Part.Delay;
            var take = Part.Take;
            bool drives = take != null && running && time >= 0f && time < take.Duration;
            var sample = take != null ? take.At(time)
                : new StageSample { Position = Part.Position, Rotation = Part.Rotation };
            float lift = RideHeightOf(Car) - (take?.RideHeight ?? Part.RideHeight);
            var position = sample.Position + sample.Rotation * Vector3.up * lift;

            var handling = take?.Handling ?? CarHandling.Normal;
            if (Car.Handling != handling) Car.SetHandling(handling);

            bool jumped = !placed || time < shownAt || (position - Car.transform.position).sqrMagnitude > StageTake.JumpDistance * StageTake.JumpDistance
                          || !drives && (moving || (position - Car.transform.position).sqrMagnitude > 1e-6f);
            velocity = drives ? sample.Velocity : Vector3.zero;
            if (jumped) Car.Teleport(position, sample.Rotation);
            else if (drives)
            {
                Car.transform.SetPositionAndRotation(position, sample.Rotation);
                Car.Body.position = position;
                Car.Body.rotation = sample.Rotation;
            }
            placed = true;
            moving = drives;
            shownAt = time;

            // standing: its lamps as they were, feet off the pedals
            var input = drives ? sample.Input
                : new CarInputState(0f, 0f, false, false, false, sample.Input.Headlights, sample.Input.Signal);
            Car.SetInput(input.Throttle, input.Steer, input.Handbrake, input.Boost, input.Burnout);
            Car.SetProxyBoosting(drives && sample.Boosting != 0);
            Car.SetProxyMuffled(input.Muffle);
            if (drives) Car.SetProxyDrivetrain(sample.Drivetrain);
            if (lights) lights.ApplyState(input);
        }

        public void Remove()
        {
            if (Car) Object.Destroy(Car.gameObject);
        }
    }
}
