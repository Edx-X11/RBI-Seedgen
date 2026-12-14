// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the cozy world's furniture switch (CozyFurnitureColliderToggle).
// Walk through furniture, or not: for you only, remembered between visits. Off moves the colliders to a walk-through
// layer, so pickups still rest on them while players pass through (or just turns them off if you prefer).
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIFurnitureColliders : UdonSharpBehaviour
    {
        [Tooltip("Solid when on (beds, sofas, tables).")]
        public Collider[] furniture;
        [Tooltip("Always walk-through to start with, even when on (stools, armchairs in the way).")]
        public Collider[] startOff;
        public bool startOn = true;
        public bool useWalkthroughLayer = true;
        [Tooltip("VRChat's Walkthrough layer is 17.")]
        public int walkthroughLayer = 17;
        public bool remember = true;
        public string saveKey = "rbi_furniture_solid";

        [Header("Feedback")]
        public Text[] labels;
        public Renderer[] indicators;
        public Material onMaterial;
        public Material offMaterial;

        [System.NonSerialized] public bool solid;
        private int[] _layers, _offLayers;

        private void Start()
        {
            _layers = Record(furniture);
            _offLayers = Record(startOff);
            Set(startOff, _offLayers, false);
            Apply(startOn, false);
        }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!remember || !Utilities.IsValid(player) || !player.isLocal) return;
            bool saved;
            if (PlayerData.TryGetBool(player, saveKey, out saved)) Apply(saved, false);
        }

        private int[] Record(Collider[] g)
        {
            int n = g == null ? 0 : g.Length;
            int[] l = new int[n];
            for (int i = 0; i < n; i++) l[i] = g[i] != null && g[i].gameObject.layer != walkthroughLayer ? g[i].gameObject.layer : 0;
            return l;
        }

        public override void Interact() { Apply(!solid, true); }
        public void _Toggle() { Apply(!solid, true); }
        public void _SetOn() { Apply(true, true); }
        public void _SetOff() { Apply(false, true); }
        public bool _IsOn() { return solid; }

        private void Apply(bool on, bool save)
        {
            solid = on;
            Set(furniture, _layers, on);
            string s = on ? "ON" : "OFF";
            InteractionText = "Furniture: " + s + " (just for you)";
            for (int i = 0; labels != null && i < labels.Length; i++) if (labels[i] != null) labels[i].text = "FURNITURE\n" + s;
            Material m = on ? onMaterial : offMaterial;
            for (int i = 0; indicators != null && i < indicators.Length; i++) if (indicators[i] != null && m != null) indicators[i].sharedMaterial = m;
            if (save && remember && Utilities.IsValid(Networking.LocalPlayer)) PlayerData.SetBool(saveKey, on);
        }

        private void Set(Collider[] g, int[] layers, bool on)
        {
            for (int i = 0; g != null && i < g.Length; i++)
            {
                if (g[i] == null) continue;
                if (useWalkthroughLayer) { g[i].enabled = true; g[i].gameObject.layer = on ? layers[i] : walkthroughLayer; }
                else g[i].enabled = on;
            }
        }
    }
}
