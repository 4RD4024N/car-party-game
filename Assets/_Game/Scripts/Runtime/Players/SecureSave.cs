using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CarParty.Networking;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>
    /// XP, the record and earned achievements in one signed, scrambled PlayerPrefs entry, with a backup of the last good one.
    /// In memory every value is masked and checked on each read. An edited save or value falls back to the last good save.
    /// Keeps out save editors and memory scanners; it cannot stop someone who rewrites the game itself.
    /// </summary>
    public static class SecureSave
    {
        const string SaveKey = "carparty.save";
        const string BackupKey = "carparty.save.bak";
        const string Header = "cp1";

        // values from builds before this one were plain PlayerPrefs; taken in once each, only until the game has its own App ID
        static bool TakesOldValues => SteamBootstrap.AppId == 480;

        static Dictionary<string, Masked> values;
        static bool dirty;
        static byte[] secret;

        /// <summary>An edited save or value was found this run (and undone).</summary>
        public static bool Tampered { get; private set; }

        public static int GetInt(string key) => (int)Math.Clamp(Read(key, false), int.MinValue, int.MaxValue);

        public static void SetInt(string key, int value) => Write(key, value);

        public static void AddInt(string key, int amount) => Write(key, (long)GetInt(key) + amount);

        public static float GetFloat(string key) => BitConverter.Int32BitsToSingle((int)Read(key, true));

        public static void SetFloat(string key, float value) => Write(key, BitConverter.SingleToInt32Bits(value));

        /// <summary>Writes what changed, signed, and keeps the save before it as the backup.</summary>
        public static void Save()
        {
            Ensure();
            if (!dirty) return;
            dirty = false;
            string previous = PlayerPrefs.GetString(SaveKey, string.Empty);
            if (Parse(previous) != null) PlayerPrefs.SetString(BackupKey, previous);
            PlayerPrefs.SetString(SaveKey, Pack());
            PlayerPrefs.Save();
        }

        static long Read(string key, bool isFloat)
        {
            Ensure();
            if (!values.TryGetValue(key, out var masked)) return TakeOld(key, isFloat);
            if (masked.TryRead(out long value)) return value;
            Debug.LogWarning("[SecureSave] a value was changed in memory; back to the last save");
            Tampered = true;
            Reload();
            return values.TryGetValue(key, out masked) && masked.TryRead(out value) ? value : 0;
        }

        static void Write(string key, long value)
        {
            Ensure();
            values[key] = Masked.Of(value);
            dirty = true;
        }

        // a plain value an older build left: moved into the save and removed
        static long TakeOld(string key, bool isFloat)
        {
            if (!TakesOldValues || !PlayerPrefs.HasKey(key)) return 0;
            long value = isFloat ? BitConverter.SingleToInt32Bits(PlayerPrefs.GetFloat(key, 0f)) : PlayerPrefs.GetInt(key, 0);
            PlayerPrefs.DeleteKey(key);
            values[key] = Masked.Of(value);
            dirty = true;
            return value;
        }

        static void Ensure()
        {
            if (values != null) return;
            Reload();
        }

        static void Reload()
        {
            var save = Parse(PlayerPrefs.GetString(SaveKey, string.Empty));
            // a missing save next to a backup was removed by hand
            if (save == null && (PlayerPrefs.HasKey(SaveKey) || PlayerPrefs.HasKey(BackupKey)))
            {
                Debug.LogWarning("[SecureSave] the save was edited or broken; using the backup");
                Tampered = true;
                save = Parse(PlayerPrefs.GetString(BackupKey, string.Empty));
                values = save ?? new Dictionary<string, Masked>();
                dirty = true;
                Save();
                return;
            }
            values = save ?? new Dictionary<string, Masked>();
            dirty = false;
        }

        static string Pack()
        {
            var keys = new List<string>(values.Keys);
            keys.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder(Header).Append('\n');
            foreach (var key in keys)
                if (values[key].TryRead(out long value))
                    sb.Append(key).Append('=').Append(value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            byte[] body = Encoding.UTF8.GetBytes(sb.ToString());
            byte[] sign = Sign(body);
            Scramble(body);
            return Convert.ToBase64String(body) + "." + Convert.ToBase64String(sign);
        }

        static Dictionary<string, Masked> Parse(string packed)
        {
            if (string.IsNullOrEmpty(packed)) return null;
            int dot = packed.IndexOf('.');
            if (dot <= 0) return null;
            byte[] body, sign;
            try
            {
                body = Convert.FromBase64String(packed.Substring(0, dot));
                sign = Convert.FromBase64String(packed.Substring(dot + 1));
            }
            catch (FormatException)
            {
                return null;
            }
            Scramble(body);
            if (!SameBytes(Sign(body), sign)) return null;

            var lines = Encoding.UTF8.GetString(body).Split('\n');
            if (lines.Length == 0 || lines[0] != Header) return null;
            var read = new Dictionary<string, Masked>();
            for (int i = 1; i < lines.Length; i++)
            {
                int eq = lines[i].LastIndexOf('=');
                if (eq <= 0) continue;
                if (long.TryParse(lines[i].Substring(eq + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out long value))
                    read[lines[i].Substring(0, eq)] = Masked.Of(value);
            }
            return read;
        }

        static byte[] Sign(byte[] body)
        {
            using var hmac = new HMACSHA256(Secret());
            return hmac.ComputeHash(body);
        }

        // keeps the numbers out of plain sight in the registry; the signature is what guards them
        static void Scramble(byte[] body)
        {
            byte[] pad = Secret();
            for (int i = 0; i < body.Length; i++) body[i] ^= (byte)(pad[i % pad.Length] + i * 31);
        }

        static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        static byte[] Secret()
        {
            if (secret != null) return secret;
            // assembled at run time so it is not one string in the build
            var parts = new[] { 0x5A3C91E7u, 0x0B7D44F2u, 0xC16E2A89u, 0x7F03D5B4u, 0x92A8E61Du, 0x3E5F0C77u, 0xD4199B2Eu, 0x6820F3C5u };
            secret = new byte[parts.Length * 4];
            for (int i = 0; i < parts.Length; i++)
            {
                uint p = parts[i] ^ (0x9E3779B9u * (uint)(i + 1));
                for (int b = 0; b < 4; b++) secret[i * 4 + b] = (byte)(p >> (8 * b));
            }
            return secret;
        }

        // a value XORed with a key that changes on every write, and a check of both
        struct Masked
        {
            long bits, key, check;

            public static Masked Of(long value)
            {
                long key = NextKey();
                return new Masked { bits = value ^ key, key = key, check = Mix(value, key) };
            }

            public bool TryRead(out long value)
            {
                value = bits ^ key;
                return check == Mix(value, key);
            }
        }

        static ulong state = (ulong)DateTime.UtcNow.Ticks | 1UL;

        static long NextKey()
        {
            unchecked
            {
                state ^= state << 13;
                state ^= state >> 7;
                state ^= state << 17;
                return (long)state;
            }
        }

        static long Mix(long value, long key)
        {
            unchecked
            {
                ulong x = (ulong)value * 0x9E3779B97F4A7C15UL ^ (ulong)key;
                x ^= x >> 30;
                x *= 0xBF58476D1CE4E5B9UL;
                x ^= x >> 27;
                x *= 0x94D049BB133111EBUL;
                return (long)(x ^ (x >> 31));
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            values = null;
            dirty = false;
            Tampered = false;
            Application.quitting -= Save;
            Application.quitting += Save;
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Car Party/Debug/Progression/Wipe Secure Save")]
        static void Wipe()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.DeleteKey(BackupKey);
            PlayerPrefs.Save();
            values = null;
        }
#endif
    }
}
