// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the cozy world's Welcome Guide toggle (CozyWelcomeMenuToggle).
// Opens and closes the Welcome Guide: click this object, tap the little orb on your left wrist in VR, or press a key on
// desktop (M by default).
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIWelcomePlaque : UdonSharpBehaviour
    {
        public RBIWelcomeGuide guide;
        [Header("VR wrist orb (this object follows your left hand in VR)")]
        public bool wristOrbInVR = true;
        public Vector3 wristOffset = new Vector3(0f, 0.05f, -0.03f);
        public Renderer orbRenderer;
        public Collider orbCollider;
        [Header("Desktop key")]
        public KeyCode desktopKey = KeyCode.M;

        private VRCPlayerApi _me;
        private bool _vr;

        private void Start()
        {
            _me = Networking.LocalPlayer;
            _vr = Utilities.IsValid(_me) && _me.IsUserInVR();
            bool orb = _vr && wristOrbInVR;
            if (orbRenderer != null) orbRenderer.enabled = orb || !wristOrbInVR;
            if (orbCollider != null) orbCollider.enabled = orb || !wristOrbInVR;
            InteractionText = "Welcome Guide";
        }

        private void Update()
        {
            if (!Utilities.IsValid(_me)) return;
            if (_vr && wristOrbInVR)
            {
                VRCPlayerApi.TrackingData h = _me.GetTrackingData(VRCPlayerApi.TrackingDataType.LeftHand);
                transform.SetPositionAndRotation(h.position + h.rotation * wristOffset, h.rotation);
            }
            else if (!_vr && Input.GetKeyDown(desktopKey) && guide != null) guide._Toggle();
        }

        public override void Interact()
        {
            if (guide != null) guide._Toggle();
        }
    }
}
