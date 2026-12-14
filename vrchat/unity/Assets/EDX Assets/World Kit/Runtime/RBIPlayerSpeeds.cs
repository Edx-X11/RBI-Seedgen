// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Walking, running and jumping for the world (from the cozy world's CozyPlayerComfort), with presets players can pick
// for themselves (Cosy, Normal, Quick) and a remembered choice.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIPlayerSpeeds : UdonSharpBehaviour
    {
        public string[] presetNames = { "Cosy", "Normal", "Quick" };
        public float[] walk = { 1.8f, 2f, 3f };
        public float[] run = { 3.5f, 4f, 6f };
        public float[] strafe = { 1.8f, 2f, 3f };
        public float[] jump = { 3f, 3f, 3.5f };
        public int defaultPreset = 0;
        public bool remember = true;
        public string saveKey = "rbi_speed_preset";
        public Text label;

        [System.NonSerialized] public int preset;

        private void Start() { Apply(defaultPreset, false); }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!remember || !Utilities.IsValid(player) || !player.isLocal) return;
            int saved;
            if (PlayerData.TryGetInt(player, saveKey, out saved)) Apply(saved, false);
        }

        public override void Interact() { _Next(); }
        public void _Next() { Apply(preset + 1, true); }
        public void _Preset0() { Apply(0, true); }
        public void _Preset1() { Apply(1, true); }
        public void _Preset2() { Apply(2, true); }

        private void Apply(int p, bool save)
        {
            int n = walk == null ? 0 : walk.Length;
            if (n == 0) return;
            preset = (p % n + n) % n;
            VRCPlayerApi me = Networking.LocalPlayer;
            if (Utilities.IsValid(me))
            {
                me.SetWalkSpeed(walk[preset]);
                if (run != null && preset < run.Length) me.SetRunSpeed(run[preset]);
                if (strafe != null && preset < strafe.Length) me.SetStrafeSpeed(strafe[preset]);
                if (jump != null && preset < jump.Length) me.SetJumpImpulse(jump[preset]);
                if (save && remember) PlayerData.SetInt(saveKey, preset);
            }
            string name = presetNames != null && preset < presetNames.Length ? presetNames[preset] : "Preset " + (preset + 1);
            if (label != null) label.text = "Speed: " + name;
            InteractionText = "Speed: " + name;
        }
    }
}
