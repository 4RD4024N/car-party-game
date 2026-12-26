using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// The trackside's modelled props (Resources/TrackKit.asset, made by Car Party/Maps/Apply Track Kit). The same prefabs are
    /// placed by hand on other maps; without the asset the generator falls back on plain boxes.
    /// </summary>
    public class TrackKit : ScriptableObject
    {
        static TrackKit instance;
        public static TrackKit Instance => instance ? instance : instance = Resources.Load<TrackKit>("TrackKit");

        public GameObject marshalPost;
        [Tooltip("The boards before a corner by their stripes: one, two, three.")]
        public GameObject[] brakeBoards = new GameObject[3];

        public GameObject Model(TracksideProp prop) => prop.kind switch
        {
            TracksideKind.MarshalPost => marshalPost,
            TracksideKind.BrakeBoard when prop.count >= 1 && prop.count <= brakeBoards.Length => brakeBoards[prop.count - 1],
            _ => null,
        };
    }
}
