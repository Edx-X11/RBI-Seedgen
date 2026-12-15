// E_DX Udon Core: RBI Persistence, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Named values your scripts keep for the whole world, synced to everyone and saved by the broker: a shop's stock,
// a high score, how many times a door was opened, the text on a sign.
//   values._SetInt("visits", values._GetInt("visits", 0) + 1);
//   string sign = values._GetString("sign", "Welcome");
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace RBI.Core
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBIPersistentValues : RBIPersistentItem
    {
        private void Start() { _JoinBroker(); }

        public UdonBehaviour[] listeners;
        public string changedEvent = "_OnValuesChanged";

        // Every value, in the codec's text form. Hidden: set by scripts in play.
        [UdonSynced] [HideInInspector] public string data = RBIStateCodec.Header;

        public string _GetString(string name, string fallback)
        {
            return RBIStateCodec.Find(data, name, fallback);
        }

        public int _GetInt(string name, int fallback)
        {
            string v = RBIStateCodec.Find(data, name, null);
            if (v == null) return fallback;
            int[] n = RBIStateCodec.ParseInts(v, 1);
            return n[0];
        }

        public void _SetInt(string name, int value)
        {
            _SetString(name, value.ToString());
        }

        /// Sets a value for everyone (and for the next save).
        public void _SetString(string name, string value)
        {
            if (string.IsNullOrEmpty(name)) return;
            int n = RBIStateCodec.Count(data);
            string[] keys = new string[n + 1], values = new string[n + 1];
            int read = RBIStateCodec.Decode(data, keys, values);
            bool found = false;
            for (int i = 0; i < read; i++) if (keys[i] == name) { values[i] = value; found = true; }
            if (!found) { keys[read] = name; values[read] = value; read++; }
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            data = RBIStateCodec.Encode(keys, values, read);
            RequestSerialization();
            EDXEvents.Send(listeners, changedEvent);
        }

        public override void OnDeserialization()
        {
            EDXEvents.Send(listeners, changedEvent);
        }

        public override string _Capture()
        {
            return data;
        }

        public override void _Restore(string value)
        {
            if (RBIStateCodec.Count(value) == 0 && value != RBIStateCodec.Header) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            data = value;
            RequestSerialization();
            EDXEvents.Send(listeners, changedEvent);
        }
    }
}
