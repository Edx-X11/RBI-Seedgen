// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Show or hide things for yourself (from the cozy world's CozyLocalVisibilityToggle and CozySeatPromptToggle): objects,
// renderers, colliders, pickups (dropped and made ungrabbable when hidden), and seats' "Sit" prompts. Remembered between
// visits if you give it a save key.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;
using VRC.Udon;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBILocalToggle : UdonSharpBehaviour
    {
        public string title = "PICKUPS";
        public bool startOn = true;
        [Tooltip("Remembered per player under this key (empty = not remembered).")]
        public string saveKey = "";
        public GameObject[] objects;
        public Renderer[] renderers;
        public Collider[] colliders;
        public VRC_Pickup[] pickups;
        [Tooltip("Behaviours whose hover prompt is turned off while off (seats, buttons).")]
        public UdonBehaviour[] prompts;
        public Text label;
        public Renderer indicator;
        public Material onMaterial;
        public Material offMaterial;

        [System.NonSerialized] public bool isOn;

        private void Start() { Apply(startOn, false); }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (string.IsNullOrEmpty(saveKey) || !Utilities.IsValid(player) || !player.isLocal) return;
            bool saved;
            if (PlayerData.TryGetBool(player, saveKey, out saved)) Apply(saved, false);
        }

        public override void Interact() { _Toggle(); }
        public void _Toggle() { Apply(!isOn, true); }
        public void _SetOn() { Apply(true, true); }
        public void _SetOff() { Apply(false, true); }

        private void Apply(bool on, bool save)
        {
            isOn = on;
            for (int i = 0; pickups != null && i < pickups.Length; i++) { if (pickups[i] == null) continue; if (!on) pickups[i].Drop(); pickups[i].pickupable = on; }
            for (int i = 0; objects != null && i < objects.Length; i++) if (objects[i] != null) objects[i].SetActive(on);
            for (int i = 0; renderers != null && i < renderers.Length; i++) if (renderers[i] != null) renderers[i].enabled = on;
            for (int i = 0; colliders != null && i < colliders.Length; i++)
            {
                Collider c = colliders[i];
                if (c == null) continue;
                // a hidden pickup keeps its own collider (Pickup layer 13) so it doesn't fall out of the world
                if (!on && c.attachedRigidbody != null && c.gameObject.layer == 13) { c.enabled = true; continue; }
                c.enabled = on;
            }
            for (int i = 0; prompts != null && i < prompts.Length; i++) if (prompts[i] != null) prompts[i].DisableInteractive = !on;
            string s = on ? "ON" : "OFF";
            if (label != null) label.text = title + "\n" + s;
            if (indicator != null) { Material m = on ? onMaterial : offMaterial; if (m != null) indicator.sharedMaterial = m; }
            InteractionText = title + ": " + s + " (just for you)";
            if (save && !string.IsNullOrEmpty(saveKey) && Utilities.IsValid(Networking.LocalPlayer)) PlayerData.SetBool(saveKey, on);
        }
    }
}
