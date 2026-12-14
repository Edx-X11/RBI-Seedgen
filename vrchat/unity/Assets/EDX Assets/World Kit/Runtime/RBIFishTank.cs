// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Fish that swim round a tank (from the cozy world's CozyAquariumFish): each follows its own looping path inside a box,
// turning to face where it's going, and the tank sleeps when nobody's near.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIFishTank : UdonSharpBehaviour
    {
        [Tooltip("The fish (direct children of this object).")]
        public Transform[] fish;
        [Tooltip("Swim box centre and half size, in this object's space.")]
        public Vector3 boxCentre = Vector3.zero;
        public Vector3 boxHalf = new Vector3(0.15f, 0.05f, 0.05f);
        [Tooltip("Per fish: turns its travel direction onto the model's nose (leave empty if noses point along +Z).")]
        public Vector3[] noseRotation;
        public float speed = 0.45f;
        public float activeRange = 10f;

        private float[] _phase, _rate;
        private bool _near, _queued;

        private void Start()
        {
            int n = fish == null ? 0 : fish.Length;
            _phase = new float[n]; _rate = new float[n];
            for (int i = 0; i < n; i++) { _phase[i] = i * 2.1f + 0.7f; _rate[i] = speed * (0.8f + 0.17f * i); Place(i); }
            _Range();
        }

        public void _Range()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            _near = Utilities.IsValid(me) && Vector3.Distance(me.GetPosition(), transform.position) < activeRange;
            if (_near && !_queued) { _queued = true; SendCustomEventDelayedFrames(nameof(_Swim), 1); }
            SendCustomEventDelayedSeconds(nameof(_Range), 1f);
        }

        public void _Swim()
        {
            if (!_near || fish == null) { _queued = false; return; }
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            for (int i = 0; i < fish.Length; i++) { _phase[i] += dt * _rate[i]; Place(i); }
            SendCustomEventDelayedFrames(nameof(_Swim), 1);
        }

        private void Place(int i)
        {
            Transform f = fish[i];
            if (f == null) return;
            float a = _phase[i];
            float s = 1f - 0.25f * i / Mathf.Max(1, fish.Length);
            Vector3 h = boxHalf * 0.85f;
            Vector3 p = new Vector3(Mathf.Sin(a) * h.x * s, Mathf.Sin(a * 0.5f + i) * h.y * 0.8f, Mathf.Sin(2f * a) * h.z * s);
            Vector3 d = new Vector3(Mathf.Cos(a) * h.x * s, 0.4f * Mathf.Cos(a * 0.5f + i) * h.y, 2f * Mathf.Cos(2f * a) * h.z * s);
            f.localPosition = boxCentre + p;
            if (d.sqrMagnitude > 1e-10f)
            {
                Quaternion nose = noseRotation != null && i < noseRotation.Length ? Quaternion.Euler(noseRotation[i]) : Quaternion.identity;
                f.localRotation = Quaternion.LookRotation(d.normalized, Vector3.up) * nose;
            }
        }
    }
}
