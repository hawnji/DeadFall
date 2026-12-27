using System.Collections.Generic;
using Deadfall.Net;
using Deadfall.Rules.Progression;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Deadfall.Game
{
    // Only occupancy is shared. A peer can move its own indicator, never open another player's UI.
    public sealed class FobPresence : MonoBehaviour
    {
        private const string Use = "fob.use", State = "fob.state";
        private readonly Dictionary<ulong, byte> _users = new();
        private List<FobTerminal> _terminals;
        private SessionService _net;
        private byte _sent = 255, _active;

        internal void Bind(List<FobTerminal> terminals)
        {
            _terminals = terminals;
            foreach (var t in terminals) t.Presence = this;
        }

        internal bool Occupied(FacilityId id) => (_active & (1 << (int)id)) != 0;

        private void Update()
        {
            if (_net == null)
            {
                _net = SessionService.Current;
                if (_net == null) return;
                _net.RegisterHandler(Use, OnUse);
                _net.RegisterHandler(State, OnState);
                _net.PeerDisconnected += Left;
                _net.Stopped += ResetState;
            }
            if (!_net.IsHost && !_net.IsConnectedClient) return;
            byte mask = 0;
            foreach (var t in _terminals)
                if (FobPanel.IsUsing(t)) mask = (byte)(1 << (int)t.Facility);
            if (_sent == mask) return;
            _sent = mask;
            if (_net.IsHost) Set(_net.LocalClientId, mask);
            else Send(Use, mask);
        }

        private void OnUse(ulong sender, FastBufferReader reader)
        {
            if (!_net.IsHost || sender == _net.LocalClientId) return;
            reader.ReadValueSafe(out byte mask);
            if (mask >= 128 || (mask & (mask - 1)) != 0) return;
            Set(sender, mask); // Initial zero is also a request for the current snapshot.
        }

        private void OnState(ulong sender, FastBufferReader reader)
        {
            if (_net.IsConnectedClient && sender == NetworkManager.ServerClientId)
                reader.ReadValueSafe(out _active);
        }

        private void Left(ulong id) => Set(id, 0);
        private void Set(ulong id, byte mask)
        {
            if (mask == 0) _users.Remove(id);
            else _users[id] = mask;
            _active = 0;
            foreach (byte value in _users.Values) _active |= value;
            Send(State, _active);
        }

        private void Send(string name, byte mask)
        {
            using var writer = new FastBufferWriter(1, Allocator.Temp);
            writer.WriteValueSafe(mask);
            if (_net.IsHost) _net.SendToRemoteClients(name, writer, NetworkDelivery.ReliableSequenced);
            else _net.SendToServer(name, writer, NetworkDelivery.ReliableSequenced);
        }

        private void ResetState()
        {
            _sent = 255;
            _active = 0;
            _users.Clear();
        }

        private void OnDisable()
        {
            if (_net != null)
            {
                if (_net.IsConnectedClient && _sent != 0 && _sent != 255) Send(Use, 0);
                _net.UnregisterHandler(Use);
                _net.UnregisterHandler(State);
                _net.PeerDisconnected -= Left;
                _net.Stopped -= ResetState;
                _net = null;
            }
            ResetState();
        }
    }
}
