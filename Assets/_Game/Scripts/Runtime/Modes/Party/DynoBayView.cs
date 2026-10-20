using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Editable prefab references for one dyno station and its scoreboard column.</summary>
    public class DynoBayView : MonoBehaviour
    {
        public Transform RearRoller;
        public Transform FrontRoller;
        public Transform FanRotor;
        public TextMesh HpLabel;
        public TextMesh NameLabel;
        public Transform BarFill;
        public Renderer BarRenderer;
        public Transform PeakMarker;
        public Renderer PeakRenderer;
        public Renderer StripLeft;
        public Renderer StripRight;
    }
}
