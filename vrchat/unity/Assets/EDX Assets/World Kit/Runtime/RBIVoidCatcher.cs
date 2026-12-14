// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the cozy world's void catcher (CozyVoidRespawn).
// A big trigger below the world: players who fall in go back to a spawn point, and pickups that fall in go home
// (synced ones by their owner, for everyone). Pickups that belong to a machine (like RBI Baa Gacha prizes) are handed back
// to it instead: each 'parker' gets _parkTarget set and _ParkIfPrize sent, and claims it with _parkHandled.
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIVoidCatcher : UdonSharpBehaviour
    {
        public Transform respawnPoint;
        [Tooltip("Pickups sent home when they fall in.")]
        public GameObject[] pickups;
        [Tooltip("Machines that take their own pieces back (RBI Baa Gacha).")]
        public UdonBehaviour[] parkers;

        private Vector3[] _p;
        private Quaternion[] _r;
        private bool[] _k, _g;

        private void Start()
        {
            int n = pickups == null ? 0 : pickups.Length;
            _p = new Vector3[n]; _r = new Quaternion[n]; _k = new bool[n]; _g = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (pickups[i] == null) continue;
                _p[i] = pickups[i].transform.position;
                _r[i] = pickups[i].transform.rotation;
                Rigidbody rb = pickups[i].GetComponent<Rigidbody>();
                _k[i] = rb != null && rb.isKinematic;
                _g[i] = rb == null || rb.useGravity;
            }
        }

        public override void OnPlayerTriggerEnter(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player) || !player.isLocal || respawnPoint == null) return;
            player.TeleportTo(respawnPoint.position, respawnPoint.rotation, VRC_SceneDescriptor.SpawnOrientation.AlignPlayerWithSpawnPoint, false);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!Utilities.IsValid(other)) return;
            Rigidbody body = other.attachedRigidbody;
            GameObject target = body != null ? body.gameObject : other.gameObject;
            VRC_Pickup pickup = (VRC_Pickup)target.GetComponent(typeof(VRC_Pickup));
            if (pickup != null && pickup.IsHeld) return;
            VRCObjectSync sync = (VRCObjectSync)target.GetComponent(typeof(VRCObjectSync));
            if (sync != null && !Networking.IsOwner(target)) return;   // its owner sends it home for everyone

            for (int i = 0; parkers != null && i < parkers.Length; i++)
            {
                if (parkers[i] == null) continue;
                parkers[i].SetProgramVariable("_parkTarget", target);
                parkers[i].SendCustomEvent("_ParkIfPrize");
                object handled = parkers[i].GetProgramVariable("_parkHandled");
                if (handled != null && (bool)handled) return;
            }

            int index = -1;
            for (int i = 0; pickups != null && i < pickups.Length; i++) if (pickups[i] == target) { index = i; break; }
            if (index < 0) return;
            target.transform.SetPositionAndRotation(_p[index], _r[index]);
            if (body != null)
            {
                body.position = _p[index];
                body.rotation = _r[index];
                if (!body.isKinematic) { body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            }
            if (sync != null) { sync.SetKinematic(_k[index]); sync.SetGravity(_g[index]); sync.FlagDiscontinuity(); }
            else if (body != null) { body.isKinematic = _k[index]; body.useGravity = _g[index]; }
        }
    }
}
