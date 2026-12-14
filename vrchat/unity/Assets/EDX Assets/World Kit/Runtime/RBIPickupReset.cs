// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the cozy world's "reset bottles & props" (CozyPickupResetManager).
//
// Puts pickups back where they started, for everyone. Synced pickups (VRCObjectSync): the presser takes ownership, puts
// each one back, cuts the interpolation (no flying home) and restores its physics. Local pickups: everyone puts their own
// copies back. Held and hidden pickups are left alone. Optional auto-reset when nobody has touched a pickup for a while.
// Listeners get _OnPickupReset (the RBI Baa Gacha sends its idle prizes home).
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common.Interfaces;
using RBI.Core;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBIPickupReset : UdonSharpBehaviour
    {
        public VRCObjectSync[] syncedPickups;
        public GameObject[] localPickups;
        public float cooldown = 3f;
        [Tooltip("Reset pickups left alone for this many minutes (0 = only by button). Run by the instance master.")]
        public float autoResetMinutes = 0f;
        [Tooltip("Only pickups this far from where they started are moved (metres).")]
        public float moveThreshold = 0.05f;
        public UdonBehaviour[] listeners;
        public string resetEvent = "_OnPickupReset";

        private Vector3[] _lp, _sp;
        private Quaternion[] _lr, _sr;
        private bool[] _lk, _lg, _sk, _sg;
        private float _last = -100f, _lastLocal = -100f;

        private void Start()
        {
            Record(localPickups, out _lp, out _lr, out _lk, out _lg);
            int m = syncedPickups == null ? 0 : syncedPickups.Length;
            GameObject[] g = new GameObject[m];
            for (int i = 0; i < m; i++) g[i] = syncedPickups[i] != null ? syncedPickups[i].gameObject : null;
            Record(g, out _sp, out _sr, out _sk, out _sg);
            if (autoResetMinutes > 0f) SendCustomEventDelayedSeconds(nameof(_Auto), autoResetMinutes * 60f);
        }

        private void Record(GameObject[] g, out Vector3[] p, out Quaternion[] r, out bool[] k, out bool[] gr)
        {
            int n = g == null ? 0 : g.Length;
            p = new Vector3[n]; r = new Quaternion[n]; k = new bool[n]; gr = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (g[i] == null) continue;
                p[i] = g[i].transform.position;
                r[i] = g[i].transform.rotation;
                Rigidbody rb = g[i].GetComponent<Rigidbody>();
                k[i] = rb != null && rb.isKinematic;
                gr[i] = rb == null || rb.useGravity;
            }
        }

        public override void Interact() { _Reset(); }

        public void _Auto()
        {
            if (Networking.IsMaster) _Reset();
            SendCustomEventDelayedSeconds(nameof(_Auto), autoResetMinutes * 60f);
        }

        /// Resets everything (button press).
        public void _Reset()
        {
            if (Time.time - _last < cooldown) return;
            _last = Time.time;
            VRCPlayerApi me = Networking.LocalPlayer;
            if (!Utilities.IsValid(me)) return;
            for (int i = 0; syncedPickups != null && i < syncedPickups.Length && i < _sp.Length; i++)
            {
                VRCObjectSync s = syncedPickups[i];
                if (s == null) continue;
                GameObject g = s.gameObject;
                if (!g.activeInHierarchy || Held(g) || Vector3.Distance(g.transform.position, _sp[i]) < moveThreshold) continue;
                Networking.SetOwner(me, g);
                Put(g, _sp[i], _sr[i]);
                s.SetKinematic(_sk[i]);
                s.SetGravity(_sg[i]);
                s.FlagDiscontinuity();
            }
            EDXEvents.Send(listeners, resetEvent);
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(ResetLocal));
        }

        /// Everyone puts their own local pickups back (sent over the network by _Reset).
        [NetworkCallable]
        public void ResetLocal()
        {
            if (Time.time - _lastLocal < 1f) return;   // ignore floods
            _lastLocal = Time.time;
            for (int i = 0; localPickups != null && i < localPickups.Length && i < _lp.Length; i++)
            {
                GameObject g = localPickups[i];
                if (g == null || !g.activeInHierarchy || Held(g)) continue;
                Put(g, _lp[i], _lr[i]);
                Rigidbody rb = g.GetComponent<Rigidbody>();
                if (rb != null) { rb.isKinematic = _lk[i]; rb.useGravity = _lg[i]; }
            }
        }

        private void Put(GameObject g, Vector3 p, Quaternion r)
        {
            g.transform.SetPositionAndRotation(p, r);
            Rigidbody rb = g.GetComponent<Rigidbody>();
            if (rb == null) return;
            rb.position = p;   // an interpolated body would undo a transform-only move
            rb.rotation = r;
            if (!rb.isKinematic) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        }

        private bool Held(GameObject g)
        {
            VRC_Pickup p = (VRC_Pickup)g.GetComponent(typeof(VRC_Pickup));
            return p != null && p.IsHeld;
        }
    }
}
