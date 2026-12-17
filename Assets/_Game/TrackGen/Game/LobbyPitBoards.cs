using CarParty.Players;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// The lobby's pit: each player's room shows their name across its band and takes their car's colour (the bay's
    /// GV_Team slot); a room nobody is in keeps the lobby's red and a made-up team's name. Reads who is where twice a
    /// second, on every machine, from the slots the room already spawns cars by: nothing goes over the network.
    /// </summary>
    public class LobbyPitBoards : MonoBehaviour
    {
        [SerializeField] Renderer[] bays = System.Array.Empty<Renderer>();
        [SerializeField] int[] teamSlot = System.Array.Empty<int>();
        [SerializeField] TextMesh[] bands = System.Array.Empty<TextMesh>();
        [SerializeField] float bandWidth = 5.5f, bandHeight = 0.62f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;
        Color[] shown;
        float next;

        public void Set(Renderer[] bayRenderers, int[] slots, TextMesh[] bandLines, float width, float height)
        {
            bays = bayRenderers;
            teamSlot = slots;
            bands = bandLines;
            bandWidth = width;
            bandHeight = height;
        }

        void OnEnable() => next = 0f;

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            int count = Mathf.Min(bays.Length, bands.Length);
            if (count == 0) return;
            block ??= new MaterialPropertyBlock();
            if (shown == null || shown.Length != count) shown = new Color[count];

            var players = NetworkPlayer.All;
            for (int i = 0; i < count; i++)
            {
                NetworkPlayer owner = null;
                foreach (var p in players)
                    if (p && Mathf.Abs(p.Slot) % count == i)
                    {
                        owner = p;
                        break;
                    }
                PitSigns.Set(bands[i], owner ? owner.DisplayName : PitSigns.Teams[i % PitSigns.Teams.Length], bandWidth, bandHeight);
                var colour = owner ? owner.Color : Color.clear;
                if (colour == shown[i]) continue;
                shown[i] = colour;
                var bay = bays[i];
                if (!bay || i >= teamSlot.Length || teamSlot[i] < 0) continue;
                if (colour.a <= 0f)
                {
                    block.Clear();
                    bay.SetPropertyBlock(block, teamSlot[i]);
                    if (bands[i]) bands[i].color = Color.white;
                    continue;
                }
                colour.a = 1f;
                block.Clear();
                block.SetColor(BaseColor, colour);
                bay.SetPropertyBlock(block, teamSlot[i]);
                PitSigns.Ink(bands[i], colour);
            }
        }
    }
}
