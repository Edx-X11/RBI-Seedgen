// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Night Mode: dims the world for you only, in steps (like the cozy world's brightness slider), remembered between visits.
// A dark tint on a small sphere round your head (RBI Screen Fade shader). Works with sliders on any number of panels.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBINightMode : UdonSharpBehaviour
    {
        [Tooltip("A small inside-out sphere with the RBI/World Kit/Screen Fade material (the builder makes one).")]
        public Renderer tint;
        public Color tintColour = new Color(0.02f, 0.01f, 0.04f, 1f);
        [Tooltip("Darkness for each level, 0 to 1. Level 0 should be 0.")]
        public float[] levels = { 0f, 0.2f, 0.35f, 0.5f, 0.65f, 0.8f };
        public string[] levelNames = { "Off", "Dusk", "Evening", "Night", "Late night", "Lights out" };
        public Slider[] sliders;
        public Text[] labels;
        public bool remember = true;
        public string saveKey = "rbi_night_level";

        [System.NonSerialized] public int level;
        private MaterialPropertyBlock _block;
        private bool _syncing;

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            Apply(0, false);
        }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!remember || !Utilities.IsValid(player) || !player.isLocal) return;
            int saved;
            if (PlayerData.TryGetInt(player, saveKey, out saved)) Apply(saved, false);
        }

        public void _Darker() { Apply(level + 1, true); }
        public void _Lighter() { Apply(level - 1, true); }
        public void _Off() { Apply(0, true); }

        /// Sets a level (other scripts can call it).
        public void _SetLevel(int l)
        {
            Apply(l, true);
        }

        /// Slider listener: reads whichever slider moved.
        public void _SliderChanged()
        {
            if (_syncing || sliders == null) return;
            for (int i = 0; i < sliders.Length; i++)
            {
                if (sliders[i] == null) continue;
                int v = Mathf.RoundToInt(sliders[i].value);
                if (v != level) { Apply(v, true); return; }
            }
        }

        private void Apply(int l, bool save)
        {
            int max = levels == null ? 0 : levels.Length - 1;
            level = Mathf.Clamp(l, 0, Mathf.Max(0, max));
            float a = levels != null && levels.Length > 0 ? levels[level] : 0f;
            if (tint != null)
            {
                tint.enabled = a > 0.001f;
                tint.GetPropertyBlock(_block);
                Color c = tintColour; c.a = a;
                _block.SetColor("_Color", c);
                tint.SetPropertyBlock(_block);
            }
            _syncing = true;
            for (int i = 0; sliders != null && i < sliders.Length; i++)
                if (sliders[i] != null) { sliders[i].maxValue = max; sliders[i].wholeNumbers = true; if (Mathf.RoundToInt(sliders[i].value) != level) sliders[i].value = level; }
            _syncing = false;
            string name = levelNames != null && level < levelNames.Length ? levelNames[level] : "Level " + level;
            for (int i = 0; labels != null && i < labels.Length; i++) if (labels[i] != null) labels[i].text = name;
            if (save && remember && Utilities.IsValid(Networking.LocalPlayer)) PlayerData.SetInt(saveKey, level);
        }

        public override void PostLateUpdate()
        {
            if (tint == null || !tint.enabled) return;
            VRCPlayerApi me = Networking.LocalPlayer;
            if (!Utilities.IsValid(me)) return;
            tint.transform.position = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        }
    }
}
