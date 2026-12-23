using System;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>A room as shown in the browser (backed by a Steam lobby).</summary>
    public class RoomInfo
    {
        public ulong LobbyId;
        public string Name;
        public string Code;
        public string HostName;
        public int Players;
        public int MaxPlayers;
        public bool IsPublic;
        public bool InGame;

        public bool IsFull => Players >= MaxPlayers;
    }

    /// <summary>Sent by every client when connecting; validated by the host in connection approval.</summary>
    [Serializable]
    public class ConnectionPayload
    {
        public int protocolVersion;
        public string playerName;
        public ulong steamId;
        public int carModel;
        public int colorIndex = -1;
        public int paintFinish;
        public int rimColor = -1;
        public int hat = -1;
        public int pearlColor = -1;
        public int horn = -1;
        // the number plates' text (Cars.CarPlate)
        public string plate = "";
        // garage add-ons (Cars.CarKit, packed)
        public int kit;
        // the car's modelled parts (Cars.CarParts)
        public string parts = "";
        // watches and films the matches instead of driving in them
        public bool spectator;

        public byte[] ToBytes() => System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(this));

        public static ConnectionPayload FromBytes(byte[] data)
        {
            if (data == null || data.Length == 0 || data.Length > 1024) return null;
            try
            {
                return JsonUtility.FromJson<ConnectionPayload>(System.Text.Encoding.UTF8.GetString(data));
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
