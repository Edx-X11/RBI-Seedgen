// E_DX Udon Core: typing hold, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Keeps you standing still while you type into a text box, so the letters you type don't walk you around (on
// desktop, WASD both types and moves). Every text box E_DX builders make has one: selecting the box holds you,
// pressing Enter or clicking away lets you go. It also lets go by itself after a couple of minutes, and when its
// text box is switched off, so nobody can get stuck.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace RBI.Core
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBITypingHold : UdonSharpBehaviour
    {
        [Tooltip("Let go anyway after this many seconds.")]
        public float maxSeconds = 120f;

        private bool _held;
        private float _since;

        public void _Hold()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            if (me == null) return;
            me.Immobilize(true);
            _since = Time.time;
            if (!_held) { _held = true; SendCustomEventDelayedSeconds(nameof(_Check), 5f); }
        }

        public void _Release()
        {
            if (!_held) return;
            _held = false;
            VRCPlayerApi me = Networking.LocalPlayer;
            if (me != null) me.Immobilize(false);
        }

        public void _Check()
        {
            if (!_held) return;
            if (Time.time - _since > maxSeconds) { _Release(); return; }
            SendCustomEventDelayedSeconds(nameof(_Check), 5f);
        }

        private void OnDisable() { _Release(); }
    }
}
