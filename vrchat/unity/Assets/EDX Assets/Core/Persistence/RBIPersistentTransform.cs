// E_DX Udon Core: RBI Persistence, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Saves where an object is, which way it faces and whether it's switched on: furniture players move, pickups they
// leave somewhere, doors left open. Put it on the object (or point Target at it). For pickups with VRC Object Sync,
// the keeper takes ownership and moves it, and Object Sync shows everyone.
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDKBase;

namespace RBI.Core
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIPersistentTransform : RBIPersistentItem
    {
        private void Start() { _JoinBroker(); }

        [Tooltip("The object to save; this one if left empty.")]
        public Transform target;
        [Tooltip("Save and restore whether it's switched on, too.")]
        public bool saveActive = true;

        public override string _Capture()
        {
            Transform t = target != null ? target : transform;
            Vector3 p = t.position;
            Quaternion q = t.rotation;
            return RBIStateCodec.Pose(p.x, p.y, p.z, q.x, q.y, q.z, q.w) + (saveActive ? (t.gameObject.activeSelf ? ",1" : ",0") : "");
        }

        public override void _Restore(string value)
        {
            Transform t = target != null ? target : transform;
            float[] pose = RBIStateCodec.ParsePose(value);
            Networking.SetOwner(Networking.LocalPlayer, t.gameObject);
            VRCObjectSync sync = (VRCObjectSync)t.GetComponent(typeof(VRCObjectSync));
            Quaternion q = new Quaternion(pose[3], pose[4], pose[5], pose[6]);
            if (q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f) q = Quaternion.identity;
            if (sync != null) sync.FlagDiscontinuity();   // jump there, don't glide
            t.SetPositionAndRotation(new Vector3(pose[0], pose[1], pose[2]), q.normalized);
            if (saveActive)
            {
                int[] all = RBIStateCodec.ParseInts(value, 8);
                if (value.Split(new char[] { ',' }).Length >= 8) t.gameObject.SetActive(all[7] == 1);
            }
        }
    }
}
