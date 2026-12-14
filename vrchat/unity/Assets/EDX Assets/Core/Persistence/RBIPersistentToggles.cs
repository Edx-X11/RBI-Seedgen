// E_DX Udon Core: RBI Persistence, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// A row of on/off switches that everyone sees and the world remembers: lights, decorations, curtains, music.
// List the objects; buttons call _Toggle0 ... _Toggle7, or use _Set(index, on) from your scripts.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace RBI.Core
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBIPersistentToggles : RBIPersistentItem
    {
        public GameObject[] targets;
        public UdonBehaviour[] listeners;
        public string changedEvent = "_OnToggled";

        // Synced switch states, one per target. Hidden: set in play, and from the objects' starting states.
        [UdonSynced] [HideInInspector] public bool[] states = new bool[0];
        private bool _started;

        private void Start()
        {
            _JoinBroker();
            if (targets == null) targets = new GameObject[0];
            if (states == null || states.Length != targets.Length)
            {
                states = new bool[targets.Length];
                for (int i = 0; i < targets.Length; i++) states[i] = targets[i] != null && targets[i].activeSelf;
            }
            _started = true;
            Apply();
        }

        public void _Toggle0() { Flip(0); } public void _Toggle1() { Flip(1); } public void _Toggle2() { Flip(2); } public void _Toggle3() { Flip(3); }
        public void _Toggle4() { Flip(4); } public void _Toggle5() { Flip(5); } public void _Toggle6() { Flip(6); } public void _Toggle7() { Flip(7); }

        private void Flip(int i)
        {
            if (i < states.Length) _Set(i, !states[i]);
        }

        /// Switches target i on or off for everyone.
        public void _Set(int i, bool on)
        {
            if (i < 0 || i >= states.Length) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            states[i] = on;
            Apply();
            RequestSerialization();
        }

        public override void OnDeserialization()
        {
            if (_started) Apply();
        }

        private void Apply()
        {
            for (int i = 0; i < targets.Length && i < states.Length; i++) if (targets[i] != null) targets[i].SetActive(states[i]);
            EDXEvents.Send(listeners, changedEvent);
        }

        public override string _Capture()
        {
            int[] v = new int[states.Length];
            for (int i = 0; i < v.Length; i++) v[i] = states[i] ? 1 : 0;
            return RBIStateCodec.Ints(v);
        }

        public override void _Restore(string value)
        {
            int[] v = RBIStateCodec.ParseInts(value, states.Length);
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            for (int i = 0; i < states.Length; i++) states[i] = v[i] == 1;
            Apply();
            RequestSerialization();
        }
    }
}
