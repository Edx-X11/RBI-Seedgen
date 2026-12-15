// RBI Atmos: lens rain, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Raindrops landing on "the camera" while you're outside in the rain: more when you look up, sliding down, drying
// off when you go indoors. A thin quad held just in front of your view (only you see yours).
// Off in VR by default: drops right in front of your eyes can be uncomfortable there.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace RBI.Atmos
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBILensRain : UdonSharpBehaviour
    {
        public RBIWeather weather;
        public Renderer lens;
        public bool inVR = false;
        [Tooltip("How fast drops build up and dry off.")]
        public float wetSpeed = 0.15f;
        public float drySpeed = 0.25f;
        [Tooltip("Players can switch it off with this (e.g. a menu toggle calling _Toggle).")]
        public bool enabledByDefault = true;

        private float _wet;
        private bool _on;
        private MaterialPropertyBlock _block;
        private int _idWet;

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            _idWet = VRCShader.PropertyToID("_Wet");
            _on = enabledByDefault;
            VRCPlayerApi me = Networking.LocalPlayer;
            if (me != null && me.IsUserInVR() && !inVR) _on = false;
            if (lens != null) lens.enabled = false;
        }

        public void _Toggle() { _on = !_on; }

        public override void PostLateUpdate()
        {
            if (lens == null || weather == null) return;
            VRCPlayerApi me = Networking.LocalPlayer;
            if (me == null) return;
            VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            float rain = weather.indoors || !_on ? 0f : weather._Amount(WeatherRules.Precipitation);
            float up = Mathf.Clamp01((head.rotation * Vector3.forward).y * 0.5f + 0.6f);
            float target = rain * up;
            _wet = target > _wet ? Mathf.MoveTowards(_wet, target, wetSpeed * Time.deltaTime) : Mathf.MoveTowards(_wet, target, drySpeed * Time.deltaTime);
            bool show = _wet > 0.01f;
            lens.enabled = show;
            if (!show) return;
            lens.transform.SetPositionAndRotation(head.position + head.rotation * Vector3.forward * 0.12f, head.rotation);
            lens.GetPropertyBlock(_block);
            _block.SetFloat(_idWet, _wet);
            lens.SetPropertyBlock(_block);
        }
    }
}
