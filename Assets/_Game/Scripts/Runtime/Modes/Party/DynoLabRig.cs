using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves in the lab for looks only (no collider, nothing a car can touch, so nothing host-timed): each bay's robot
    /// arm scanning along its car, the wind tunnel's rotor, the prototype on its turntable, the radar on the control
    /// room's roof and the arms' probe lamps. The bays' rollers and fans are the mode's.
    /// </summary>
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

        // Standing at the bay's side, the turret looks across at the car (-90 about Y, the bay's -X) and sweeps along it. Reach:
        // the arm leans 10 degrees, the forearm is level, the probe tilts down: its tip is 1.82 m out at 2.3 m up, 1.16 m
        // from the bay's axis at the most: over the side of the car, never over its roof line.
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
