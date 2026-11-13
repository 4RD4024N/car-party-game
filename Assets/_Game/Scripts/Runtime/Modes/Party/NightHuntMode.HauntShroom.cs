using UnityEngine;
using CarParty.Players;

namespace CarParty.Modes
{
    /// <summary>GECE AVI's "Dev Mantar Ormanı": see <see cref="HauntShroomArena"/>, <see cref="HauntShroomRig"/>.</summary>
    public partial class NightHuntMode
    {
        HauntShroomRig shroomRig;

        // Every machine. In place of the village: the same lists the village fills.
        void BuildShroomForest()
        {
            var forest = HauntShroomArena.Build(center);
            root = forest.Root;
            shroomRig = forest.Rig;
            hiderSpots.AddRange(forest.HiderSpots);
            hunterSpots.AddRange(forest.HunterSpots);
            hidingPlaces.AddRange(forest.HidingPlaces);
            patrol.AddRange(forest.Patrol);
        }

        // A bot pushed up a lookout comes back down (the first line of GetBotGoal).
        bool ShroomBotRoute(NetworkPlayer bot, out BotGoal goal)
        {
            goal = BotGoal.None;
            if (!shroomRig || !shroomRig.RouteDown(bot.transform.position, out Vector3 target)) return false;
            goal = BotGoal.DriveTo(target, 11f);
            return true;
        }

        // A hider in a spore cloud is not found by a hunting bot unless it is right there or given away.
        bool ShroomHidden(NetworkPlayer hider, float distance) =>
            shroomRig && distance > 8f && hider.RevealedFor <= 0f && shroomRig.InSpore(hider.transform.position);

        // A hider's own screen: the light is why it shows (HudCenter says "the exhaust" otherwise).
        bool ShroomCenterKeys(NetworkPlayer local, out string main, out string sub)
        {
            main = sub = null;
            if (!shroomRig || !IsHider(local) || !shroomRig.InLight(local)) return false;
            bool exposed = shroomRig.Exposed(local);
            main = exposed ? "hud.night.shroom" : null;
            sub = exposed ? "hud.night.shroom.seen" : "hud.night.shroom.lit";
            return true;
        }
    }
}
