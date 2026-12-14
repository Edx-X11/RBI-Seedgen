// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// A wall button that sends an event to one or more behaviours (from the cozy world's CozyPanelButton). Optional press
// glow, click sound and a label that shows a short message after pressing.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIPanelButton : UdonSharpBehaviour
    {
        public UdonBehaviour[] targets;
        public string eventName = "_Toggle";
        public string interactText = "Press";
        public GameObject pressGlow;
        public AudioSource click;
        public Text label;
        public string pressedText = "";
        public float cooldown = 0.25f;
        private string _idleText;
        private float _last = -10f;

        private void Start()
        {
            InteractionText = interactText;
            if (label != null) _idleText = label.text;
        }

        public override void Interact()
        {
            if (Time.time - _last < cooldown) return;
            _last = Time.time;
            for (int i = 0; targets != null && i < targets.Length; i++) if (targets[i] != null) targets[i].SendCustomEvent(eventName);
            if (click != null) click.Play();
            if (pressGlow != null) { pressGlow.SetActive(true); SendCustomEventDelayedSeconds(nameof(_Idle), 0.35f); }
            if (label != null && pressedText.Length > 0) { label.text = pressedText; SendCustomEventDelayedSeconds(nameof(_Idle), 1.5f); }
        }

        public void _Idle()
        {
            if (pressGlow != null) pressGlow.SetActive(false);
            if (label != null && pressedText.Length > 0) label.text = _idleText;
        }
    }
}
