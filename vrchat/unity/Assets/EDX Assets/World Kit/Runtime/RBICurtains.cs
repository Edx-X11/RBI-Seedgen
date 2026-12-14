// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Curtains (or blinds, shutters, a sliding door) that open and close smoothly (from the cozy world's CozyCurtainToggle).
// Each panel moves between an open and a closed pose. 'Shared' syncs it for everyone; otherwise it's just for you.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBICurtains : UdonSharpBehaviour
    {
        public Transform[] panels;
        public Vector3[] openPosition;
        public Vector3[] closedPosition;
        public Vector3[] openScale;
        public Vector3[] closedScale;
        public float seconds = 0.8f;
        public bool shared = true;
        public bool startClosed;
        public AudioSource sound;
        public Text label;
        public Renderer indicator;
        public Material openMaterial;
        public Material closedMaterial;

        [UdonSynced] [HideInInspector] public bool closed;   // synced when 'shared'
        private float _t;
        private bool _moving;

        private void Start()
        {
            closed = startClosed;
            _t = closed ? 1f : 0f;
            Pose();
            Label();
        }

        public override void Interact() { _Toggle(); }
        public void _Toggle() { Set(!closed); }
        public void _Open() { Set(false); }
        public void _Close() { Set(true); }

        private void Set(bool c)
        {
            if (c == closed) return;
            if (shared)
            {
                if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
                closed = c;
                RequestSerialization();
            }
            else closed = c;
            Begin();
        }

        public override void OnDeserialization()
        {
            if (shared) Begin();
        }

        private void Begin()
        {
            Label();
            if (sound != null) sound.Play();
            if (_moving) return;
            _moving = true;
            SendCustomEventDelayedFrames(nameof(_Step), 1);
        }

        public void _Step()
        {
            float d = seconds > 0.01f ? Time.deltaTime / seconds : 1f;
            _t = Mathf.Clamp01(_t + (closed ? d : -d));
            Pose();
            if ((closed && _t >= 1f) || (!closed && _t <= 0f)) { _moving = false; return; }
            SendCustomEventDelayedFrames(nameof(_Step), 1);
        }

        private void Pose()
        {
            float k = _t * _t * (3f - 2f * _t);
            for (int i = 0; panels != null && i < panels.Length; i++)
            {
                if (panels[i] == null) continue;
                if (openPosition != null && closedPosition != null && i < openPosition.Length && i < closedPosition.Length)
                    panels[i].localPosition = Vector3.Lerp(openPosition[i], closedPosition[i], k);
                if (openScale != null && closedScale != null && i < openScale.Length && i < closedScale.Length)
                    panels[i].localScale = Vector3.Lerp(openScale[i], closedScale[i], k);
            }
        }

        private void Label()
        {
            string s = closed ? "CLOSED" : "OPEN";
            InteractionText = "Curtains: " + s;
            if (label != null) label.text = "CURTAINS\n" + s;
            if (indicator != null) { Material m = closed ? closedMaterial : openMaterial; if (m != null) indicator.sharedMaterial = m; }
        }
    }
}
