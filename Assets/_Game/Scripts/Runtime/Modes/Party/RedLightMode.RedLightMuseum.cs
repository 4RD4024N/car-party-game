using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The red light's fourth arena, Gece Müzesi (<see cref="RedLightMuseumArena"/>): the mode's rules as they are, with
    /// progress, checkpoints, starts and the bots' way along its route (<see cref="RedLightMuseumLayout"/>), not along z.
    /// </summary>
    public partial class RedLightMode
    {
        const int MuseumArena = 3;

        RedLightMuseumLayout museumRoute;

        RedLightMuseumLayout MuseumRoute => museumRoute ??= new RedLightMuseumLayout(center);

        // The night's grade: cold, a touch of contrast; the moon does the rest.
        static ScreenGrade MuseumGrade => new()
        {
            Temperature = -14f, Saturation = -8f, Contrast = 10f, Exposure = 0.1f, Vignette = 0.14f, Filter = new Color(0.92f, 0.95f, 1.05f),
        };

        // Instead of BuildStrip on this arena. The mode's Update colours the lamps, rails and eyes it finds here, as on the
        // strip; its head is an empty (the guards are turned by RedLightMuseumRig).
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

        // Back to the checkpoint hall it last came to (never called with none: that is the start).
        void MuseumPutBack(NetworkPlayer p, int hall)
        {
            var pose = MuseumRoute.CheckpointPose(hall, p.Slot);
            p.Teleport(pose.position, pose.rotation);
        }

        Vector3 MuseumBotAhead(NetworkPlayer bot) => MuseumRoute.BotAhead(bot.transform.position, bot.Slot);
    }
}
