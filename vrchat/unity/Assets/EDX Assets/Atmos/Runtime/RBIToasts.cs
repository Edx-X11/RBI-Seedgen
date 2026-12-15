// RBI Atmos: toasts, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Small notices that slide in near the bottom of your view and fade: who joined or left, the weather turning,
// and anything your own scripts send with toasts._Show("text"). Local to each player; holds a short queue.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace RBI.Atmos
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIToasts : UdonSharpBehaviour
    {
        public Transform panel;
        public Text text;
        public CanvasGroup fade;
        [Tooltip("Metres in front of your eyes, and how far below the middle of your view.")]
        public float distance = 0.8f;
        public float below = 0.28f;
        public float followSpeed = 6f;
        public float hold = 3.5f;

        [Header("What to announce")]
        public bool joins = true;
        public bool leaves = true;
        public RBIWeather weather;
        public string weatherFormat = "The weather's turning: {0}";

        private string[] _queue = new string[8];
        private int _head, _count;
        private float _t = -1f;
        private bool _showing;
        private float _quietUntil;

        private void Start()
        {
            if (fade != null) fade.alpha = 0f;
            _quietUntil = Time.time + 8f;   // don't list everyone already here as you arrive
        }

        /// Shows a message (queued if one is up).
        public void _Show(string message)
        {
            if (message == null || message.Length == 0) return;
            bool full = _count == _queue.Length;
            _count = FeedRules.Push(_queue, _head, _count, message);
            if (full) _head = FeedRules.Next(_head, _queue.Length);
        }

        public override void OnPlayerJoined(VRCPlayerApi player)
        {
            if (joins && Time.time > _quietUntil && Utilities.IsValid(player) && !player.isLocal) _Show(player.displayName + " came in");
        }

        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            if (leaves && Utilities.IsValid(player)) _Show(player.displayName + " left");
        }

        public void _OnWeatherChanged()
        {
            if (weather != null && Time.time > _quietUntil) _Show(weatherFormat.Replace("{0}", weather._Name()));
        }

        public override void PostLateUpdate()
        {
            if (panel == null || text == null) return;
            if (!_showing)
            {
                if (_count == 0) return;
                text.text = _queue[_head];
                _queue[_head] = null;
                _head = FeedRules.Next(_head, _queue.Length);
                _count--;
                _showing = true;
                _t = 0f;
            }
            _t += Time.deltaTime;
            float a = FeedRules.Fade(_t, 0.3f, hold, 0.6f);
            if (fade != null) fade.alpha = a;
            if (_t > 0.3f + hold + 0.6f) { _showing = false; if (fade != null) fade.alpha = 0f; }

            VRCPlayerApi me = Networking.LocalPlayer;
            if (me == null) return;
            VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            Quaternion flat = head.rotation;
            Vector3 target = head.position + flat * new Vector3(0f, -below, distance);
            float k = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            panel.position = _t < 0.05f ? target : Vector3.Lerp(panel.position, target, k);
            panel.rotation = Quaternion.Slerp(panel.rotation, flat, k);
        }
    }
}
