using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.UI
{
    /// <summary>Back into the garage from free roam by driving up to it: in front of the roller door it opens, the car rolls
    /// in by itself, the menu comes up and the camera follows it in through the door; on the lift the car is parked (a short
    /// dip while it is turned to face the door, the way the lift holds it).</summary>
    public partial class GameUI
    {
        // 1 rolling in under the chase camera, 2 the garage's camera flying in, 3 the dip, 4 out of the dip
        int arriveStage;
        float arriveAt;
        bool arriveArmed;

        const float ArriveReach = 7f, ArriveWidth = 2.6f, ArriveArmAt = 14f;

        // every frame, menu or not
        void WatchGarageArrival()
        {
            if (arriveStage >= 2) return;
            float now = Time.unscaledTime;
            var car = offlineCar;
            bool roaming = view == View.Main && !menuOpen && openMenuWithEscape && garage && garage.OnFreeRoam && !garageActive && !IntroPlaying
                           && car && car.isActiveAndEnabled;
            if (!roaming)
            {
                if (arriveStage == 1 && !(menuOpen && view == View.Main)) StopArrival();
                return;
            }
            Vector3 d = car.transform.position - garage.DoorCentre;
            Vector3 outward = garage.Outward;
            float along = Vector3.Dot(d, outward);
            float side = Vector3.Dot(d, Vector3.Cross(Vector3.up, outward));
            if (arriveStage == 0)
            {
                // only once the car has been well away from the door: not on its way out
                if (along > ArriveArmAt || Mathf.Abs(side) > ArriveArmAt) arriveArmed = true;
                if (!arriveArmed || along < 0.3f || along > ArriveReach || Mathf.Abs(side) > ArriveWidth) return;
                // coming at the door, or stopped before it; not backing away
                if (-Vector3.Dot(car.Velocity, outward) < -1f) return;
                var driver = car.GetComponent<LocalCarDriver>();
                if (!driver) return;
                arriveStage = 1;
                arriveAt = now;
                arriveArmed = false;
                driving = driver;
                driver.Autopilot = DriveIn;
                garage.SetDoor(true);
                return;
            }
            // through the door: the menu comes up and the garage's camera takes over
            if (along < -0.6f || now - arriveAt > 8f)
            {
                menuOpen = true;
                ShowPage(Page.Title);
            }
        }

        void StopArrival()
        {
            arriveStage = 0;
            if (driving)
            {
                driving.Autopilot = null;
                driving = null;
            }
        }

        /// <summary>EnterGarage with the car rolling in: the light eases in, the camera flies in behind it to the title shot.</summary>
        void BeginArrivalInside()
        {
            arriveStage = 2;
            arriveAt = Time.unscaledTime;
            rig.From(garageCam.transform.position, garageCam.transform.rotation, garageCam.fieldOfView);
            Vector3 door = garage.DoorCentre, outward = garage.Outward;
            float y = garage.CarLift.position.y + 2.4f;
            var vias = new List<Vector3> { new Vector3(door.x, y, door.z) + outward * 1.2f, new Vector3(door.x, y, door.z) - outward * 1.5f };
            TitleShot(out var titleAt, out _, out _);
            vias.AddRange(garage.PathVias(vias[^1], titleAt));
            Go(TitleShot, 2.4f, vias: vias);
        }

        void TickArrive(float now)
        {
            if (arriveStage < 2) return;
            var car = offlineCar;
            if (!car)
            {
                StopArrival();
                SetFade(0f);
                return;
            }
            float t = now - arriveAt;
            if (arriveStage == 2)
            {
                if (garage.DoorOpen > 0.99f && Vector3.Dot(car.transform.position - garage.DoorCentre, garage.Outward) < -3f) garage.SetDoor(false);
                Vector3 flat = Vector3.ProjectOnPlane(car.transform.position - garage.CarLift.position, Vector3.up);
                bool there = flat.magnitude < 0.7f && car.Velocity.magnitude < 1.5f;
                if (there || t > 6f)
                {
                    arriveStage = 3;
                    arriveAt = now;
                }
                return;
            }
            if (arriveStage == 3)
            {
                SetFade(Mathf.SmoothStep(0f, 1f, t / 0.22f));
                if (t < 0.24f) return;
                if (driving)
                {
                    driving.Autopilot = null;
                    driving = null;
                }
                garage.Park(car);
                garage.SetDoor(false, snap: true);
                arriveStage = 4;
                arriveAt = now;
                return;
            }
            SetFade(1f - Mathf.SmoothStep(0f, 1f, t / 0.35f));
            if (t >= 0.35f)
            {
                arriveStage = 0;
                SetFade(0f);
            }
        }

        // in through the opening once the door is well up, then onto the lift, slowing to a stop
        CarInputState DriveIn()
        {
            var car = offlineCar;
            if (!car || !garage) return default;
            Vector3 position = car.transform.position;
            Vector3 outward = garage.Outward;
            Vector3 lift = garage.CarLift.position;
            float along = Vector3.Dot(position - garage.DoorCentre, outward);
            Vector3 aim = along > 0.5f ? garage.DoorCentre - outward * 2f : lift - outward * 1.5f;
            Vector3 to = Vector3.ProjectOnPlane(aim - position, Vector3.up);
            float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(car.transform.forward, Vector3.up), to, Vector3.up);
            float speed = Vector3.Dot(car.Velocity, car.transform.forward);
            float left = Vector3.ProjectOnPlane(position - lift, Vector3.up).magnitude;
            float want = Mathf.Clamp(left * 0.8f, 0f, 4f);
            // the door is not up yet: wait before it
            if (garage.DoorOpen < 0.7f && along < 3f && along > 0f) want = 0f;
            float throttle = speed < want - 0.3f ? 0.5f : speed > want + 0.6f ? -0.5f : 0.05f;
            bool hold = left < 0.6f || want <= 0f && speed < 0.5f;
            if (hold) throttle = 0f;
            return new CarInputState(throttle, Mathf.Clamp(angle / 25f, -1f, 1f), hold, false);
        }
    }
}
