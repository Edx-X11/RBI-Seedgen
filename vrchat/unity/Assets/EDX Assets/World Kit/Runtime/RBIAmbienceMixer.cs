// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Background sound layers you mix for yourself (from the cozy world's CozyAmbience): rain on the window, a fire, the city.
// A master slider, one slider per layer and mute. Your mix is remembered between visits.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIAmbienceMixer : UdonSharpBehaviour
    {
        public AudioSource[] layers;
        public float[] layerMaxVolume;
        public Slider[] layerSliders;
        public Slider masterSlider;
        public Toggle muteToggle;
        [Range(0f, 1f)] public float defaultMaster = 0.8f;
        public bool remember = true;
        public string saveKey = "rbi_ambience";

        private bool _ready, _muted, _loading;

        private void Start()
        {
            if (masterSlider != null) masterSlider.value = defaultMaster;
            for (int i = 0; layers != null && i < layers.Length; i++) if (layers[i] != null) { layers[i].loop = true; if (!layers[i].isPlaying) layers[i].Play(); }
            _ready = true;
            Apply(false);
        }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!remember || !Utilities.IsValid(player) || !player.isLocal) return;
            string s;
            if (!PlayerData.TryGetString(player, saveKey, out s) || string.IsNullOrEmpty(s)) return;
            // "master;mute;layer0;layer1;..." with values in thousandths
            string[] p = s.Split(';');
            _loading = true;
            int v;
            if (p.Length > 0 && masterSlider != null && int.TryParse(p[0], out v)) masterSlider.value = v / 1000f;
            if (p.Length > 1 && int.TryParse(p[1], out v)) { _muted = v != 0; if (muteToggle != null) muteToggle.isOn = _muted; }
            for (int i = 0; layerSliders != null && i < layerSliders.Length && i + 2 < p.Length; i++)
                if (layerSliders[i] != null && int.TryParse(p[i + 2], out v)) layerSliders[i].value = v / 1000f;
            _loading = false;
            Apply(false);
        }

        public void _Changed() { if (_ready && !_loading) Apply(true); }
        public void _MuteChanged() { if (!_ready || _loading) return; if (muteToggle != null) _muted = muteToggle.isOn; Apply(true); }
        public void _ToggleMute() { _muted = !_muted; if (muteToggle != null) muteToggle.isOn = _muted; Apply(true); }

        private void Apply(bool save)
        {
            float master = masterSlider != null ? masterSlider.value : defaultMaster;
            string data = Mathf.RoundToInt(master * 1000f) + ";" + (_muted ? 1 : 0);
            for (int i = 0; layers != null && i < layers.Length; i++)
            {
                float layer = layerSliders != null && i < layerSliders.Length && layerSliders[i] != null ? layerSliders[i].value : 1f;
                float max = layerMaxVolume != null && i < layerMaxVolume.Length ? layerMaxVolume[i] : 1f;
                if (layers[i] != null) { layers[i].volume = Mathf.Clamp01(master * layer * max); layers[i].mute = _muted; }
                data += ";" + Mathf.RoundToInt(layer * 1000f);
            }
            if (save && remember && Utilities.IsValid(Networking.LocalPlayer)) PlayerData.SetString(saveKey, data);
        }
    }
}
