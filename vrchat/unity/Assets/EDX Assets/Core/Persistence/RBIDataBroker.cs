// E_DX Udon Core: RBI Persistence Data Broker, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Saves a world's state (where things were left, what was switched on, values your scripts keep) between visits.
// VRChat only stores data per player, so one trusted player is the "keeper": the world is saved in the keeper's
// PlayerData and put back when they come in, then synced to everyone. Who counts as a keeper:
//   Instance owner       whoever owns the instance (the default)
//   Named keepers        players whose display names are in Keeper Names
//   CommonRBI access     players CommonRBI's AccessControl lets in (only when CommonRBI is installed)
//   Everyone             every player keeps their own copy; whoever arrives first with a save restores it
// The first keeper to arrive restores the world, once per instance; after that every keeper present saves it
// every few seconds when something has changed.
//
// What gets saved: any RBIPersistentItem pointing at this broker (RBIPersistentTransform, RBIPersistentToggles,
// RBIPersistentValues, E_DX Studio's paint, or your own). Each needs a key unique in the world.
// Limits: VRChat allows about 100 KB of PlayerData per player per world; a moved object takes about 60 bytes.
//
// For your own scripts: broker._SaveNow(), broker.restored, and listeners get _OnRestored and _OnSaved.
// broker._GetInt / _SetInt (and String) keep per-player values for the local player, safe to call any time.
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Persistence;
using VRC.SDKBase;
using VRC.Udon;

namespace RBI.Core
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBIDataBroker : UdonSharpBehaviour
    {
        public const int InstanceOwner = 0, NamedKeepers = 1, CommonRBIAccess = 2, Everyone = 3;

        [Header("Saving")]
        [Tooltip("Names this world's save. Change it to start a fresh save; keep it the same between uploads.")]
        public string saveName = "world";
        [Tooltip("0 instance owner, 1 named keepers, 2 CommonRBI access (needs CommonRBI), 3 everyone keeps a copy")]
        [Range(0, 3)] public int keeperRule = InstanceOwner;
        public string[] keeperNames;
#if COMMON_RBI
        [Tooltip("CommonRBI's AccessControl, for keeper rule 2.")]
        public RBI.AccessControl accessControl;
#endif
        [Tooltip("How often a keeper saves changes, in seconds.")]
        public float saveEvery = 15f;

        [Header("What's saved")]
        [Tooltip("Items register themselves when they start; list them here too if you like.")]
        public RBIPersistentItem[] items = new RBIPersistentItem[0];

        [Header("Events")]
        public UdonBehaviour[] listeners;
        public string restoredEvent = "_OnRestored";
        public string savedEvent = "_OnSaved";

        // Synced so a second keeper arriving later doesn't restore over a world that's already in use.
        [UdonSynced] [HideInInspector] public bool restored;
        [UdonSynced] [HideInInspector] public string restoredBy = "";

        [System.NonSerialized] public bool localReady;   // the local player's PlayerData has arrived
        private string _lastSaved = "";
        private bool _saving;

        private string SaveKey()
        {
            return "rbi.save." + saveName;
        }

        // ---------------------------------------------------------------- items

        /// Adds an item to what's saved (items call this themselves). Safe to call twice.
        public void _Register(RBIPersistentItem item)
        {
            if (item == null) return;
            for (int i = 0; i < items.Length; i++) if (items[i] == item) return;
            RBIPersistentItem[] next = new RBIPersistentItem[items.Length + 1];
            for (int i = 0; i < items.Length; i++) next[i] = items[i];
            next[items.Length] = item;
            items = next;
        }

        // ---------------------------------------------------------------- keepers

        /// Whether the local player is a keeper by the world's rule.
        public bool _IsKeeper()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            if (me == null) return false;
            if (keeperRule == Everyone) return true;
            if (keeperRule == NamedKeepers)
            {
                if (keeperNames == null) return false;
                for (int i = 0; i < keeperNames.Length; i++) if (keeperNames[i] == me.displayName) return true;
                return false;
            }
#if COMMON_RBI
            if (keeperRule == CommonRBIAccess) return accessControl != null && accessControl._LocalHasAccess();
#else
            if (keeperRule == CommonRBIAccess) return false;   // CommonRBI isn't installed
#endif
            return Networking.IsInstanceOwner;
        }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (player == null || !player.isLocal) return;
            localReady = true;
            if (!_IsKeeper()) return;
            string saved;
            if (!restored && PlayerData.TryGetString(player, SaveKey(), out saved) && RBIStateCodec.Count(saved) > 0)
            {
                Restore(saved);
                _lastSaved = saved;
            }
            else
            {
                _lastSaved = Snapshot();
            }
            if (!_saving) { _saving = true; SendCustomEventDelayedSeconds(nameof(_AutoSave), Mathf.Max(3f, saveEvery)); }
        }

        private void Restore(string saved)
        {
            int n = RBIStateCodec.Count(saved);
            string[] keys = new string[n], values = new string[n];
            int read = RBIStateCodec.Decode(saved, keys, values);
            for (int i = 0; i < items.Length; i++)
            {
                RBIPersistentItem item = items[i];
                if (item == null) continue;
                for (int k = 0; k < read; k++)
                    if (keys[k] == item.key) { item._Restore(values[k]); break; }
            }
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            restored = true;
            restoredBy = Networking.LocalPlayer.displayName;
            RequestSerialization();
            EDXEvents.Send(listeners, restoredEvent);
        }

        public override void OnDeserialization()
        {
            if (restored) EDXEvents.Send(listeners, restoredEvent);
        }

        // ---------------------------------------------------------------- saving

        /// Every saveEvery seconds while the local player is a keeper: saves if anything has changed.
        public void _AutoSave()
        {
            if (_IsKeeper()) _SaveNow();
            SendCustomEventDelayedSeconds(nameof(_AutoSave), Mathf.Max(3f, saveEvery));
        }

        /// Saves now, if the local player is a keeper and their PlayerData has arrived.
        public void _SaveNow()
        {
            if (!localReady || !_IsKeeper()) return;
            string snapshot = Snapshot();
            if (snapshot == _lastSaved) return;
            PlayerData.SetString(SaveKey(), snapshot);
            _lastSaved = snapshot;
            EDXEvents.Send(listeners, savedEvent);
        }

        /// Forgets this world's save (for the local keeper). The world as it is now stays until people leave.
        public void _ForgetSave()
        {
            if (!localReady || !_IsKeeper()) return;
            PlayerData.SetString(SaveKey(), RBIStateCodec.Header);
            _lastSaved = RBIStateCodec.Header;
        }

        private string Snapshot()
        {
            string[] keys = new string[items.Length], values = new string[items.Length];
            int n = 0;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null || string.IsNullOrEmpty(items[i].key)) continue;
                keys[n] = items[i].key;
                values[n] = items[i]._Capture();
                n++;
            }
            return RBIStateCodec.Encode(keys, values, n);
        }

        // ---------------------------------------------------------------- per-player values

        /// The local player's own saved number (fallback until their PlayerData has arrived).
        public int _GetInt(string key, int fallback)
        {
            int v;
            if (!localReady || !PlayerData.TryGetInt(Networking.LocalPlayer, "rbi.p." + key, out v)) return fallback;
            return v;
        }

        public void _SetInt(string key, int value)
        {
            if (localReady) PlayerData.SetInt("rbi.p." + key, value);
        }

        public string _GetString(string key, string fallback)
        {
            string v;
            if (!localReady || !PlayerData.TryGetString(Networking.LocalPlayer, "rbi.p." + key, out v)) return fallback;
            return v;
        }

        public void _SetString(string key, string value)
        {
            if (localReady) PlayerData.SetString("rbi.p." + key, value == null ? "" : value);
        }
    }
}
