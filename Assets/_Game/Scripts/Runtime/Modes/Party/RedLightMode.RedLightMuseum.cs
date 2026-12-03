using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Red light's fourth arena, Gece Müzesi: progress, checkpoints, starts and bot route follow RedLightMuseumLayout, not z</summary>
    public partial class RedLightMode
    {
        const int MuseumArena = 3;

        RedLightMuseumLayout museumRoute;

        RedLightMuseumLayout MuseumRoute => museumRoute ??= new RedLightMuseumLayout(center);

        // night grade: cold, a touch of contrast
        static ScreenGrade MuseumGrade => new()
        {
            Temperature = -14f, Saturation = -8f, Contrast = 10f, Exposure = 0.1f, Vignette = 0.14f, Filter = new Color(0.92f, 0.95f, 1.05f),
        };

        // replaces BuildStrip; Update colours lamps, rails and eyes found here, head is an empty (RedLightMuseumRig turns the guards)
        void BuildMuseum()
        {
            root = ArenaKit.Root("RedLightMuseum");
            var arena = new RedLightMuseumArena(root, MuseumRoute);
            lamps = arena.Lamps;
            railMaterial = arena.Rail;
            eyeMaterial = arena.Eye;
            head = new GameObject("WatcherHead").transform;
            head.SetParent(root, false);
            headYaw = 180f;
        }

        bool MuseumPastFinish(NetworkPlayer p) => MuseumRoute.PastFinish(p.transform.position);

        int MuseumPercent(NetworkPlayer p) => MuseumRoute.Percent(p.transform.position);

        int MuseumCheckpoint(NetworkPlayer p) => MuseumRoute.Checkpoint(p.transform.position);

        // back to the checkpoint hall it last reached (never called with none)
        void MuseumPutBack(NetworkPlayer p, int hall)
        {
            var pose = MuseumRoute.CheckpointPose(hall, p.Slot);
            p.Teleport(pose.position, pose.rotation);
        }

        Vector3 MuseumBotAhead(NetworkPlayer bot) => MuseumRoute.BotAhead(bot.transform.position, bot.Slot);
    }
}
