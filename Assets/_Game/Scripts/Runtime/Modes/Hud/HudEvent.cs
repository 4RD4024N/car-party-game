using System;
using CarParty.Players;

namespace CarParty.Modes.Hud
{
    /// <summary>
    /// Where an event shows: the feed on the right (zone D), big in the middle (zone E), or a number popping up over the
    /// slots and floating away (+24 dealt, -18 taken, +1 PARK).
    /// </summary>
    public enum HudEventPlace
    {
        Feed,
        Center,
        Popup,
    }

    /// <summary>A popup's colour: a gain yellow, a loss red, anything else white.</summary>
    public enum HudTone
    {
        Neutral,
        Gain,
        Loss,
    }

    /// <summary>
    /// Something that just happened (a knock-off, a goal, a catch): an icon between two players for the feed
    /// ("Vites 💥 Turbo", no sentence), or a key for the middle. Raised on every machine from replicated state (or
    /// from a client RPC the mode already sends), never as host text: <see cref="HudEvents.Raise"/>.
    /// </summary>
    public struct HudEvent
    {
        public HudEventPlace Place;
        public HudIcon Icon;
        public NetworkPlayer By;
        public NetworkPlayer To;
        /// <summary>The middle's text, or the feed's word when an icon is not enough; null: icon and names only.</summary>
        public HudText Text;
        /// <summary>The middle's smaller line.</summary>
        public HudText Sub;
        /// <summary>A popup's colour.</summary>
        public HudTone Tone;

        public static HudEvent Feed(HudIcon icon, NetworkPlayer by, NetworkPlayer to = null) =>
            new() { Place = HudEventPlace.Feed, Icon = icon, By = by, To = to };

        public static HudEvent Center(HudText text, HudText sub = default) =>
            new() { Place = HudEventPlace.Center, Text = text, Sub = sub };

        /// <summary>A number popping up (the local player's own: damage dealt or taken, points won).</summary>
        public static HudEvent Popup(HudText text, HudTone tone) =>
            new() { Place = HudEventPlace.Popup, Text = text, Tone = tone };
    }

    /// <summary>This machine's HUD events: modes raise them, the HUD (H-03's queue) shows them one big one at a time.</summary>
    public static class HudEvents
    {
        public static event Action<HudEvent> Raised;

        public static void Raise(HudEvent e) => Raised?.Invoke(e);

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Raised = null;
    }
}
