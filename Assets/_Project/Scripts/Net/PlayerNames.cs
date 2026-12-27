using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Deadfall.Net
{
    public static class PlayerNames
    {
        public const int Limit = 16;
        private const string Key = "deadfall.displayName";
        public const string Message = "df.names";
        private static readonly Dictionary<ulong, string> Names = new Dictionary<ulong, string>();
        private static string _local;
        public static string Local => _local ??= Clean(PlayerPrefs.GetString(Key, ""));

        public static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            var b = new StringBuilder(Limit);
            foreach (char c in value.Trim())
            {
                if (c == '<' || c == '>' || char.IsControl(c) || char.IsSurrogate(c) ||
                    char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) continue;
                b.Append(char.IsWhiteSpace(c) ? ' ' : c);
                if (b.Length == Limit) break;
            }
            return b.ToString().Trim();
        }

        public static void Save(string value)
        {
            string name = Clean(value);
            if (name.Length == 0) return;
            PlayerPrefs.SetString(Key, _local = name);
            PlayerPrefs.Save();
        }

        public static string For(ulong id) => Names.TryGetValue(id, out string name) ? name : $"Player {id}";
        public static void Clear() => Names.Clear();
        public static void Forget(ulong id) => Names.Remove(id);

        public static void Start(SessionService session)
        {
            if (Local.Length == 0) return;
            Names[session.LocalClientId] = Local;
            if (!session.IsHost) Send(session, session.LocalClientId, Local);
        }

        public static void Snapshot(SessionService session, ulong peer)
        {
            foreach (var pair in Names) Send(session, pair.Key, pair.Value, peer);
        }

        private static void Send(SessionService session, ulong id, string name, ulong peer = ulong.MaxValue)
        {
            using var w = new FastBufferWriter(9 + 2 * Limit, Allocator.Temp);
            w.WriteValueSafe(id);
            w.WriteValueSafe((byte)name.Length);
            foreach (char c in name) w.WriteValueSafe((ushort)c);
            const NetworkDelivery reliable = NetworkDelivery.ReliableSequenced;
            if (!session.IsHost) session.SendToServer(Message, w, reliable);
            else if (peer == ulong.MaxValue) session.SendToRemoteClients(Message, w, reliable);
            else session.SendToClient(Message, peer, w, reliable);
        }

        public static void Receive(SessionService session, ulong sender, FastBufferReader r)
        {
            if (!session.IsHost && sender != NetworkManager.ServerClientId) return;
            if (r.Length - r.Position < 9) return;
            r.ReadValueSafe(out ulong id);
            r.ReadValueSafe(out byte count);
            if (count > Limit || r.Length - r.Position != count * 2) return;
            if (session.IsHost) id = sender;
            var chars = new char[count];
            for (int i = 0; i < count; i++)
            {
                r.ReadValueSafe(out ushort c);
                chars[i] = (char)c;
            }
            string name = Clean(new string(chars));
            if (name.Length == 0 || (Names.TryGetValue(id, out string previous) && previous == name)) return;
            Names[id] = name;
            if (session.IsHost) Send(session, id, name);
        }
    }
}
