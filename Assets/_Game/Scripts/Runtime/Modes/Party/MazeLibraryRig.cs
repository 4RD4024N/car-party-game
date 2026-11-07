using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves in "Dev Kütüphane": the one-way pivot bookcases, the rolling ladders, the turning globes, the lamps' light
    /// near the camera, the floating dust. A pivot follows the cars' poses (the replicated ones), so every machine swings it
    /// alike with nothing sent, and the machine simulating a car always has the stop right for it: the stop leaves the
    /// doorway when a car comes at the push side nose first, and comes back once no car is in the doorway, never onto a car.
    /// From the back there is no way to open it. Only regions' own cars can ever be this near: the regions are sealed.
    /// </summary>
    public class MazeLibraryRig : MonoBehaviour
    {
        // A car's middle (m from the door's plane, the push side negative): from where it opens one; where the slab starts
        // to swing and where it is out of the way (ahead of the nose all along); how far past a car is clear of the stop.
        const float OpenFrom = 3.6f, SwingFrom = 3.4f, SwingTo = 0.9f, PassedAt = 3.2f;
        const float WithinSide = 3.3f, Facing = 0.35f;
        const float OpenAngle = 92f, OpenSpeed = 420f, CloseSpeed = 130f;
        const int LampLights = 5;
        const float LampRange = 7f, LampIntensity = 2.4f, LampSearchEvery = 0.25f;

        sealed class Door
        {
            public GameObject holder;
            public Transform hinge;
            public Collider stop;
            public Vector3 middle, push, side;
            public float hingeX, angle;
            public bool open;
        }

        readonly List<Door> doors = new();
        readonly List<(Transform ladder, Vector3 home, Vector3 along, float speed, float phase)> ladders = new();
        readonly List<Transform> balls = new();
        readonly List<Vector3> lamps = new();
        readonly List<Light> lights = new();
        readonly List<(float distance, Vector3 at)> nearest = new();
        ParticleSystem dust;
        Material dustMaterial;
        float nextSearch;

        public void AddDoor(GameObject holder, Transform hinge, Collider stop, Vector3 middle, Vector3 push, Vector3 side, float hingeX) =>
            doors.Add(new Door { holder = holder, hinge = hinge, stop = stop, middle = middle, push = push, side = side, hingeX = hingeX });

        public void AddLadder(Transform ladder, Vector3 along, float period, float phase) =>
            ladders.Add((ladder, ladder.position, along, Mathf.PI * 2f / period, phase));

        public void AddBall(Transform ball) => balls.Add(ball);

        public void AddLamp(Vector3 at) => lamps.Add(at);

        /// <summary>The lights (a few, moved to the lamps nearest the camera) and the dust.</summary>
        public void Finish(Vector3 center)
        {
            for (int i = 0; i < LampLights; i++)
            {
                var go = new GameObject("LampLight");
                go.transform.SetParent(transform, false);
                go.transform.position = center + Vector3.up * 3f;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(0.72f, 1f, 0.58f);
                light.range = LampRange;
                light.intensity = 0f;
                light.shadows = LightShadows.None;
                lights.Add(light);
            }

            var dustObject = new GameObject("Dust");
            dustObject.transform.SetParent(transform, false);
            dustObject.transform.position = center + Vector3.up * 2f;
            dust = dustObject.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.loop = true;
            main.startLifetime = 8f;
            main.startSpeed = 0.12f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
            main.maxParticles = 220;
            main.gravityModifier = -0.004f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = dust.emission;
            emission.rateOverTime = 22f;
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 8f;
            dustMaterial = ArenaKit.Glow(new Color(1f, 0.9f, 0.68f), 1.1f);
            var renderer = dustObject.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dustMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            dust.Play();
        }

        void OnDestroy()
        {
            if (dustMaterial) Destroy(dustMaterial);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = doors.Count - 1; i >= 0; i--)
            {
                if (!doors[i].holder) doors.RemoveAt(i); // smashed
                else Step(doors[i], dt);
            }

            float now = Time.time;
            foreach (var (ladder, home, along, speed, phase) in ladders)
                if (ladder) ladder.position = home + along * (Mathf.Sin(now * speed + phase) * 1.75f);
            foreach (var ball in balls)
                if (ball) ball.Rotate(0f, 14f * dt, 0f, Space.World);

            var view = Camera.main;
            if (!view) return;
            Vector3 eye = view.transform.position;
            if (dust) dust.transform.position = eye - Vector3.up * 1.6f;
            if (now >= nextSearch)
            {
                nextSearch = now + LampSearchEvery;
                PlaceLights(eye);
            }
            for (int i = 0; i < lights.Count; i++)
                if (lights[i].enabled) lights[i].intensity = LampIntensity * (0.92f + 0.08f * Mathf.PerlinNoise(now * 3f, i * 7.3f));
        }

        void PlaceLights(Vector3 eye)
        {
            nearest.Clear();
            foreach (var at in lamps)
            {
                float d = (at - eye).sqrMagnitude;
                if (d > 22f * 22f) continue;
                nearest.Add((d, at));
            }
            nearest.Sort((a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < lights.Count; i++)
            {
                lights[i].enabled = i < nearest.Count;
                if (lights[i].enabled) lights[i].transform.position = nearest[i].at;
            }
        }

        void Step(Door door, float dt)
        {
            bool anyone = false;
            float furthest = float.NegativeInfinity;
            var all = NetworkPlayer.All;
            for (int i = 0; i < all.Count; i++)
            {
                var car = all[i];
                if (!car || !car.IsInWorld) continue;
                Vector3 rel = car.transform.position - door.middle;
                float across = Vector3.Dot(rel, door.side);
                if (Mathf.Abs(across) > WithinSide) continue;
                float along = Vector3.Dot(rel, door.push);
                if (door.open)
                {
                    if (along < -OpenFrom - 0.3f || along > PassedAt) continue;
                }
                else if (along < -OpenFrom || along >= 0f || Vector3.Dot(car.transform.forward, door.push) < Facing) continue;
                anyone = true;
                furthest = Mathf.Max(furthest, along);
            }

            if (anyone != door.open)
            {
                door.open = anyone;
                door.stop.enabled = !anyone;
                if (anyone) Pushed(door);
            }

            float share = door.open ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-SwingFrom, -SwingTo, furthest)) : 0f;
            float target = OpenAngle * share;
            door.angle = Mathf.MoveTowards(door.angle, target, (target > door.angle ? OpenSpeed : CloseSpeed) * dt);
            door.hinge.localRotation = Quaternion.Euler(0f, door.hingeX * door.angle, 0f);
        }

        // The slab starts to give: dust off the shelves, a small jolt for the one pushing it.
        void Pushed(Door door)
        {
            if (dust)
            {
                var burst = new ParticleSystem.EmitParams { applyShapeToPosition = false };
                for (int i = 0; i < 14; i++)
                {
                    burst.position = door.middle + door.side * Random.Range(-2.8f, 2.8f) + Vector3.up * Random.Range(0.4f, 3.6f);
                    burst.velocity = door.push * Random.Range(-0.4f, 0.8f) + Vector3.up * Random.Range(0f, 0.2f);
                    burst.startSize = Random.Range(0.05f, 0.12f);
                    burst.startLifetime = Random.Range(1.5f, 3f);
                    dust.Emit(burst, 1);
                }
            }
            var local = NetworkPlayer.Local;
            if (local && (local.transform.position - door.middle).sqrMagnitude < 36f) CameraShake.Add(0.12f);
        }
    }
}
