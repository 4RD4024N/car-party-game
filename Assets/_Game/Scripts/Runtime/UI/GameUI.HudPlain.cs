using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Controls;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Localization;
using CarParty.Modes;
using CarParty.Modes.Hud;
using CarParty.Players;
using CarParty.UI.Hud;
using UnityEngine;

namespace CarParty.UI
{
    // the pared-down HUD (docs/HUD_SIMPLIFY.md) (GameMode.PlainHud; which lines are written: HudSay)
    public partial class GameUI
    {
        HudCarRing carRing;
        HudTurnBack turnBack;
        HudSigns signs;
        HudAimBar aimBar;
        readonly List<HudSign> signData = new();
        readonly List<HudThreat> threats = new();
        bool plainHud, teaching;
        CarController ringCar;
        CarFx ringFx;

        void SetPlain(bool plain)
        {
            if (plainHud == plain) return;
            plainHud = plain;
            tower.Near = slots.Plain = header.Plain = personalPlate.Plain = pointsHud.Plain = lapTimes.Plain = matchStrip.Plain = feed.Plain = plain;
            slots.EnableInClassList("hud-slots--plain", plain);
            hudTitle.EnableInClassList("hud-title--plain", plain);
            shownClock = int.MinValue;
            carRing.Clear();
            signs.Clear();
        }

        /// <summary>Per frame while a match runs: the signs round the car.</summary>
        void RefreshCarRing(GameManager gm, bool playing, CarController car)
        {
            var local = NetworkPlayer.Local;
            bool watching = chaseCamera && chaseCamera.IsSpectating || ChaosDrone.Instance && ChaosDrone.Instance.Flying;
            bool on = plainHud && playing && local && car && car.IsInWorld && !watching && !menuOpen && !dynoHud.Shown;
            Show(carRing, on);
            turnBack.Refresh(on && gm.Mode.HudTurnBack(local));
            Show(signs, on);
            HudAim aim = default;
            aimBar.Refresh(on && gm.Mode.HudAimSpeed(local, out aim), aim);
            if (!on)
            {
                carRing.Clear();
                signs.Clear();
                return;
            }
            var cam = Camera.main;
            carRing.Place(cam, car, chaseCamera && chaseCamera.Mode == Cameras.CarCameraMode.Hood);

            if (car != ringCar)
            {
                ringCar = car;
                ringFx = car.GetComponent<CarFx>();
            }
            float boost = car.SimulatedHere ? car.BoostNormalized : local.BoostNormalized;
            if (carRing.DriveNitro(boost, car.IsBoosting, car.BoostEmptyFor))
            {
                // not where a bang gives a car away
                if (ringFx && gm.Mode.HudLayout != HudArchetype.Asymmetric) ringFx.Pop(0.45f);
                Rumble.Add(0.1f, 0.3f, 0.1f);
            }
            if (boost <= 0.01f && !CarInput.Blocked && KeyBindings.WasPressed("Boost"))
            {
                carRing.Deny();
                SoundBank.Play2D(SoundBank.Tap, 0.5f);
            }

            threats.Clear();
            gm.Mode.FillHudThreats(local, threats);
            HudThreat.KeepNearest(threats, HudCarRing.MostThreats);
            carRing.Threaten(threats, cam ? cam.transform.forward : car.transform.forward, car.transform.position, ThreatWords());

            signData.Clear();
            gm.Mode.FillHudSigns(local, signData);
            signs.Hear(gm.Mode.HudNoise(local), car.transform.position + Vector3.up * 0.1f);
            signs.Refresh(signData, carRing.Side, signs.Through(cam), GraphicsOptions.Shake.Value);
        }

        /// <summary>Watching or flying the drone: who, the key that matters and the open bet, in one line; every key only while it is new.</summary>
        string WatchLine(GameManager gm, ChaosDrone drone, NetworkPlayer watched)
        {
            string line;
            if (drone && drone.Flying)
            {
                string what = drone.Target ? Plainly(drone.Target.DisplayName) : ChaosDrone.KindName(gm.Mode.Chaos);
                line = drone.ReadyIn > 0f ? HintText("ui.watch.drone.wait", ("a", what), ("b", Mathf.CeilToInt(drone.ReadyIn))) : HintText("ui.watch.drone.ready", ("a", what));
            }
            else line = watched ? HintText("ui.watch.player", ("player", Plainly(watched.DisplayName))) : Loc.T("ui.spectate.waiting");
            if (!gm.BetsOpen) return line;
            var target = BetTarget();
            if (gm.LocalBet)
                line += Between + Loc.T("ui.watch.bet.placed", ("player", Plainly(gm.LocalBet.DisplayName)), ("s", gm.LocalBetStake), ("w", GameManager.Winnings(gm.LocalBetStake, gm.LocalBetOdds)));
            else if (gm.CanBet(target))
            {
                float odds = gm.OddsFor(target);
                line += Between + HintText("ui.watch.bet", ("o", Loc.Number(odds, 1)), ("s", GameManager.LocalStake), ("w", GameManager.Winnings(GameManager.LocalStake, odds)));
            }
            return line;
        }

        const string Between = "   ·   ";

        // a name goes into a line of key pictures: its braces must not become one
        static string Plainly(string name) => name.Replace('{', '(').Replace('}', ')').Replace('\n', ' ');

        // a big word leaves the road free again after this long; longer while its sentence has to be read
        const float CenterFor = 2f, CenterReadFor = 4f;
        string centerKey;
        float centerSince;

        /// <summary>What of the mode's middle text is shown now.</summary>
        void PlainCenter(ref HudText main, ref HudText sub)
        {
            main = HudSay.Center(main);
            sub = HudSay.CenterSub(sub);
            bool stays = HudSay.Stays(main, sub);
            string key = main.IsEmpty ? sub.Key : main.Key;
            if (key != centerKey)
            {
                centerKey = key;
                centerSince = Time.unscaledTime;
            }
            if (stays || Time.unscaledTime - centerSince < (sub.IsEmpty ? CenterFor : CenterReadFor)) return;
            main = sub = default;
        }

        // only the nearest one's, and only while it is new to the player
        string ThreatWords()
        {
            if (threats.Count == 0) return null;
            if (threats[0].Words != null) return HudTeach.Words(threats[0].Words) ? threats[0].Words : null;
            return threats[0].Look switch
            {
                HudThreatLook.Leader => HudTeach.Words("leader") ? "hud.threat.leader" : null,
                HudThreatLook.Hitting => HudTeach.Words("gunfire") ? "hud.threat.gunfire" : null,
                _ => HudTeach.Words("rocket") ? "hud.threat.rocket" : null,
            };
        }
    }
}
