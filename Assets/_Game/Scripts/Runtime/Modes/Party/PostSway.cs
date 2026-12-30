using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>PARK USTASI's lamp posts: a car leans one over and it swings back up like a roly-poly. Every map's posts move by these numbers. Looks only.</summary>
    public sealed class PostSway
    {
        const float Reach = 1.5f, Stiffness = 90f, Damping = 5f, Push = 2600f, MaxTilt = 72f, Still = 0.05f;
        // a car flying over or on the level below does not touch it
        const float Above = 2.5f, Below = 1.5f;

        readonly Vector3[] feet, axis;
        readonly float[] tilt, speed;
        readonly bool[] changed;

        /// <param name="feet">Where each post stands, in the world.</param>
        public PostSway(Vector3[] feet)
        {
            this.feet = feet;
            axis = new Vector3[feet.Length];
            tilt = new float[feet.Length];
            speed = new float[feet.Length];
            changed = new bool[feet.Length];
        }

        /// <summary>Whether the last step moved this post (the one that brings it to rest too).</summary>
        public bool Changed(int post) => changed[post];

        /// <summary>How the post leans now, in the world; none when it stands.</summary>
        public Quaternion Lean(int post) => tilt[post] == 0f ? Quaternion.identity : Quaternion.AngleAxis(tilt[post], axis[post]);

        public void Step(float dt)
        {
            foreach (var car in CarController.All)
                if (car && car.IsInWorld) Shove(car.transform.position, dt);
            for (int i = 0; i < feet.Length; i++)
            {
                changed[i] = tilt[i] != 0f || speed[i] != 0f;
                if (!changed[i]) continue;
                speed[i] += (-Stiffness * tilt[i] - Damping * speed[i]) * dt;
                tilt[i] = Mathf.Clamp(tilt[i] + speed[i] * dt, -MaxTilt, MaxTilt);
                if (Mathf.Abs(tilt[i]) < Still && Mathf.Abs(speed[i]) < Still) tilt[i] = speed[i] = 0f;
            }
        }

        /// <summary>Pushes the posts round a car's middle away from it.</summary>
        public void Shove(Vector3 car, float dt)
        {
            for (int i = 0; i < feet.Length; i++)
            {
                float x = feet[i].x - car.x, z = feet[i].z - car.z, sqr = x * x + z * z;
                if (sqr > Reach * Reach || sqr < 0.0001f || car.y - feet[i].y > Above || feet[i].y - car.y > Below) continue;
                float far = Mathf.Sqrt(sqr);
                axis[i] = Vector3.Cross(Vector3.up, new Vector3(x / far, 0f, z / far));
                speed[i] += Push * (1f - far / Reach) * dt;
            }
        }
    }
}
