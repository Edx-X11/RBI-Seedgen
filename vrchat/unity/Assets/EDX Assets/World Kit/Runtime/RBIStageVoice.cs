// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the cozy world's stage voice zone (CozyStageVoiceZone).
// Anyone standing on the stage (a trigger collider on this object) is heard across the room: their voice range and gain
// go up, and go back to what they were when they step off. Late joiners and missed exits are caught by a periodic check.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIStageVoice : UdonSharpBehaviour
    {
        public float boostFar = 40f;
        public float boostGain = 18f;
        [Tooltip("The stage box, used by the periodic check (the builder fills it from the collider).")]
        public Collider stage;
        public float exitMargin = 0.35f;
        public float checkSeconds = 4f;
        public GameObject onAirLight;

        private int[] _ids;
        private float[] _far, _gain;
        private int _boosted;
        private bool _watching;

        private void Start()
        {
            _ids = new int[90]; _far = new float[90]; _gain = new float[90];
            for (int i = 0; i < _ids.Length; i++) _ids[i] = -1;
            if (stage == null) stage = GetComponent<Collider>();
            Light();
        }

        public override void OnPlayerTriggerEnter(VRCPlayerApi p) { Boost(p); }
        public override void OnPlayerTriggerExit(VRCPlayerApi p) { Restore(p); }

        public override void OnPlayerJoined(VRCPlayerApi p)
        {
            SendCustomEventDelayedSeconds(nameof(_Check), 3f);
            SendCustomEventDelayedSeconds(nameof(_Check), 10f);
        }

        public override void OnPlayerLeft(VRCPlayerApi p)
        {
            if (!Utilities.IsValid(p)) return;
            int s = Find(p.playerId);
            if (s >= 0) { _ids[s] = -1; _boosted = Mathf.Max(0, _boosted - 1); Light(); }
        }

        public void _Check()
        {
            if (stage == null) return;
            Bounds b = stage.bounds;
            VRCPlayerApi[] ps = VRCPlayerApi.GetPlayers(new VRCPlayerApi[Mathf.Max(1, VRCPlayerApi.GetPlayerCount())]);
            for (int i = 0; i < ps.Length; i++)
            {
                if (!Utilities.IsValid(ps[i])) continue;
                Vector3 pos = ps[i].GetPosition();
                if (b.Contains(pos)) Boost(ps[i]);
                else { Bounds wide = b; wide.Expand(exitMargin * 2f); if (!wide.Contains(pos)) Restore(ps[i]); }
            }
        }

        public void _Watch()
        {
            if (_boosted <= 0) { _watching = false; return; }
            _Check();
            SendCustomEventDelayedSeconds(nameof(_Watch), checkSeconds);
        }

        private int Find(int id)
        {
            for (int i = 0; i < _ids.Length; i++) if (_ids[i] == id) return i;
            return -1;
        }

        private void Boost(VRCPlayerApi p)
        {
            if (!Utilities.IsValid(p) || Find(p.playerId) >= 0) return;
            int s = Find(-1);
            if (s < 0) return;
            _ids[s] = p.playerId;
            _far[s] = p.GetVoiceDistanceFar();
            _gain[s] = p.GetVoiceGain();
            p.SetVoiceDistanceFar(boostFar);
            p.SetVoiceGain(boostGain);
            _boosted++;
            Light();
            if (!_watching) { _watching = true; SendCustomEventDelayedSeconds(nameof(_Watch), checkSeconds); }
        }

        private void Restore(VRCPlayerApi p)
        {
            if (!Utilities.IsValid(p)) return;
            int s = Find(p.playerId);
            if (s < 0) return;
            p.SetVoiceDistanceFar(_far[s]);
            p.SetVoiceGain(_gain[s]);
            _ids[s] = -1;
            _boosted = Mathf.Max(0, _boosted - 1);
            Light();
        }

        private void Light()
        {
            if (onAirLight != null) onAirLight.SetActive(_boosted > 0);
        }
    }
}
