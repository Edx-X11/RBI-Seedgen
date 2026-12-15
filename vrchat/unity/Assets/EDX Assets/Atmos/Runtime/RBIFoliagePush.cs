// RBI Atmos: foliage push, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Lets grass, plants and bushes using RBI/Atmos/Foliage bend away from players walking through them. Tells the
// shader where you and the three nearest other players are, a few times a second per frame budget. One per world.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace RBI.Atmos
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIFoliagePush : UdonSharpBehaviour
    {
        [Tooltip("How far round a player plants bend, in metres.")]
        public float radius = 0.7f;
        [Tooltip("Others further than this don't count.")]
        public float range = 25f;

        private VRCPlayerApi[] _players = new VRCPlayerApi[90];
        private int _count;
        private int _id0, _id1, _id2, _id3;
        private int _frame;

        private void Start()
        {
            _id0 = VRCShader.PropertyToID("_Udon_RBIPush0");
            _id1 = VRCShader.PropertyToID("_Udon_RBIPush1");
            _id2 = VRCShader.PropertyToID("_Udon_RBIPush2");
            _id3 = VRCShader.PropertyToID("_Udon_RBIPush3");
        }

        public override void OnPlayerJoined(VRCPlayerApi player) { Refresh(); }
        public override void OnPlayerLeft(VRCPlayerApi player) { SendCustomEventDelayedFrames(nameof(_Refresh), 1); }
        public void _Refresh() { Refresh(); }

        private void Refresh()
        {
            _count = VRCPlayerApi.GetPlayerCount();
            if (_players.Length < _count) _players = new VRCPlayerApi[_count];
            VRCPlayerApi.GetPlayers(_players);
        }

        private void Update()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            if (me == null) return;
            Vector3 mine = me.GetPosition();
            VRCShader.SetGlobalVector(_id0, new Vector4(mine.x, mine.y, mine.z, radius));
            // Others move the plants less often: every third frame is plenty.
            if (++_frame % 3 != 0) return;
            Vector4 a = Vector4.zero, b = Vector4.zero, c = Vector4.zero;
            float da = range * range, db = da, dc = da;
            for (int i = 0; i < _count && i < _players.Length; i++)
            {
                VRCPlayerApi p = _players[i];
                if (!Utilities.IsValid(p) || p.isLocal) continue;
                Vector3 pos = p.GetPosition();
                float d = (pos - mine).sqrMagnitude;
                Vector4 v = new Vector4(pos.x, pos.y, pos.z, radius);
                if (d < da) { c = b; dc = db; b = a; db = da; a = v; da = d; }
                else if (d < db) { c = b; dc = db; b = v; db = d; }
                else if (d < dc) { c = v; dc = d; }
            }
            VRCShader.SetGlobalVector(_id1, a);
            VRCShader.SetGlobalVector(_id2, b);
            VRCShader.SetGlobalVector(_id3, c);
        }
    }
}
