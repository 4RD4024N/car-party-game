using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Lab ambience, looks only (robot arms, tunnel rotor, turntable, radar, probe lamps); the bays' rollers and fans belong to the mode.</summary>
    public class DynoLabRig : MonoBehaviour
    {
        class Robot
        {
            public Transform turret, shoulder, elbow, wrist;
            public float phase;
        }

        readonly List<Robot> robots = new();
        Transform tunnelRotor, proto, radar;
        Material lamp;

        static readonly Color LampColour = new(0.3f, 0.95f, 1f);

        public void SetParts(Transform tunnelRotor, Transform proto, Transform radar, Material lamp)
        {
            this.tunnelRotor = tunnelRotor;
            this.proto = proto;
            this.radar = radar;
            this.lamp = lamp;
        }

        public void AddRobot(Transform turret, Transform shoulder, Transform elbow, Transform wrist, float phase)
        {
            var robot = new Robot { turret = turret, shoulder = shoulder, elbow = elbow, wrist = wrist, phase = phase };
            robots.Add(robot);
            Pose(robot, 0f);
        }

        void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            foreach (var robot in robots)
                if (robot.turret.gameObject.activeInHierarchy) Pose(robot, t);
            if (tunnelRotor) tunnelRotor.Rotate(Vector3.forward, 70f * dt, Space.Self);
            if (proto) proto.Rotate(Vector3.up, 14f * dt, Space.Self);
            if (radar) radar.Rotate(Vector3.up, 55f * dt, Space.Self);
            if (lamp) ArenaKit.SetGlow(lamp, LampColour, 1.6f + 1.2f * Mathf.Sin(t * 4.2f));
        }

        // probe tip reaches 1.82 m out at 2.3 m up, at most 1.16 m from the bay's axis: over the car's side, never its roof line
        static void Pose(Robot robot, float t)
        {
            float p = robot.phase;
            robot.turret.localRotation = Quaternion.Euler(0f, -90f + 26f * Mathf.Sin(0.55f * t + p), 0f);
            robot.shoulder.localRotation = Quaternion.Euler(10f + 4f * Mathf.Sin(0.8f * t + p * 1.3f), 0f, 0f);
            robot.elbow.localRotation = Quaternion.Euler(80f + 7f * Mathf.Sin(0.6f * t + p * 1.7f), 0f, 0f);
            robot.wrist.localRotation = Quaternion.Euler(40f + 10f * Mathf.Sin(1.1f * t + p), 0f, 0f);
        }
    }
}
