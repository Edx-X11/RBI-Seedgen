// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Counts who's in a room (a trigger collider on this object), for door signs and room lists. Every client counts for
// itself from player trigger events, so nothing is synced. Also mutes speakers for players outside, like the cozy world's
// room audio zone (CozyRoomAudioZone).
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIRoomPresence : UdonSharpBehaviour
    {
        public string roomName = "Room";
        [Tooltip("Speakers only heard by players inside this room.")]
        public AudioSource[] roomOnlySpeakers;
        [System.NonSerialized] public int count;
        [System.NonSerialized] public bool localInside;
        private int[] _ids = new int[90];

        private void Start()
        {
            for (int i = 0; i < _ids.Length; i++) _ids[i] = -1;
            Speakers();
        }

        public override void OnPlayerTriggerEnter(VRCPlayerApi p)
        {
            if (!Utilities.IsValid(p)) return;
            if (Find(p.playerId) < 0) { int s = Find(-1); if (s >= 0) { _ids[s] = p.playerId; count++; } }
            if (p.isLocal) { localInside = true; Speakers(); }
        }

        public override void OnPlayerTriggerExit(VRCPlayerApi p)
        {
            if (!Utilities.IsValid(p)) return;
            Remove(p.playerId);
            if (p.isLocal) { localInside = false; Speakers(); }
        }

        public override void OnPlayerLeft(VRCPlayerApi p)
        {
            if (Utilities.IsValid(p)) Remove(p.playerId);
        }

        private void Remove(int id)
        {
            int s = Find(id);
            if (s >= 0) { _ids[s] = -1; count = Mathf.Max(0, count - 1); }
        }

        private int Find(int id)
        {
            for (int i = 0; i < _ids.Length; i++) if (_ids[i] == id) return i;
            return -1;
        }

        private void Speakers()
        {
            for (int i = 0; roomOnlySpeakers != null && i < roomOnlySpeakers.Length; i++) if (roomOnlySpeakers[i] != null) roomOnlySpeakers[i].mute = !localInside;
        }
    }
}
