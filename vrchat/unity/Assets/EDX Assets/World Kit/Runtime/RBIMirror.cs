// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the cozy world's mirror toggle and mirror quality controller (CozyMirrorToggle, CozyMirrorQualityController).
//
// A mirror you control for yourself: Off, Low (players only), Medium (players and the room's main layers) or High
// (everything). Works either with one VRC Mirror (it changes what it reflects) or with separate HQ and LQ mirror objects.
// It switches itself off when you walk away (distance, or leaving its room box) and comes back when you return.
// Your choice can be remembered between visits. Two mirrors are never on at once.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIMirror : UdonSharpBehaviour
    {
        public const int Off = 0, Low = 1, Medium = 2, High = 3;

        [Header("One mirror whose layers change...")]
        public GameObject mirror;
        public VRC_MirrorReflection reflection;
        public LayerMask lowLayers = (1 << 9) | (1 << 10) | (1 << 18);                  // players, local player, mirror reflection
        public LayerMask mediumLayers = (1 << 0) | (1 << 4) | (1 << 9) | (1 << 10) | (1 << 18);
        public LayerMask highLayers = ~(1 << 5);                                         // everything but UI
        [Header("...or separate mirror objects (leave 'mirror' empty)")]
        public GameObject mirrorHigh;
        public GameObject mirrorLow;

        [Range(0, 3)] public int defaultMode = Off;
        [Tooltip("Remember the player's choice (key shared by every mirror that uses it).")]
        public bool remember = true;
        public string saveKey = "rbi_mirror_mode";

        [Header("Turn off when away")]
        public float autoOffDistance = 6f;
        [Tooltip("Optional room: only on while you're inside roomMin..roomMax (in this transform's space).")]
        public Transform room;
        public Vector3 roomMin;
        public Vector3 roomMax;

        [Header("Feedback")]
        public Text label;
        [Tooltip("Lights in the order Off, Low, Medium, High (repeat for more plaques).")]
        public Renderer[] indicators;
        public Material indicatorOn;
        public Material indicatorOff;
        public GameObject[] onWhileMirror;

        [System.NonSerialized] public int mode;
        private bool _away;

        private void Start()
        {
            Apply(defaultMode, false);
            DisableInteractive = !clickToChange;
            SendCustomEventDelayedSeconds(nameof(_CheckRange), 1f);
        }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!remember || !Utilities.IsValid(player) || !player.isLocal) return;
            int saved;
            if (PlayerData.TryGetInt(player, saveKey, out saved)) Apply(saved, false);
        }

        [Tooltip("Clicking the mirror itself steps through Off, Low, Medium and High. Off by default: it's easy to click by accident; the Welcome Guide and buttons still change it.")]
        public bool clickToChange = false;

        public override void Interact() { if (clickToChange) Apply((mode + 1) % 4, true); }
        public void _SetOff() { Apply(Off, true); }
        public void _SetLow() { Apply(Low, true); }
        public void _SetMedium() { Apply(Medium, true); }
        public void _SetHigh() { Apply(High, true); }
        public void _Cycle() { Apply((mode + 1) % 4, true); }

        public void _CheckRange()
        {
            SendCustomEventDelayedSeconds(nameof(_CheckRange), 1f);
            VRCPlayerApi me = Networking.LocalPlayer;
            if (!Utilities.IsValid(me)) return;
            Vector3 p = me.GetPosition();
            bool near = Vector3.Distance(p, transform.position) <= autoOffDistance;
            if (near && room != null)
            {
                Vector3 l = room.InverseTransformPoint(p);
                near = l.x >= roomMin.x && l.x <= roomMax.x && l.y >= roomMin.y && l.y <= roomMax.y && l.z >= roomMin.z && l.z <= roomMax.z;
            }
            if (near == !_away) return;
            _away = !near;
            Show();
        }

        private void Apply(int m, bool save)
        {
            mode = Mathf.Clamp(m, Off, High);
            Show();
            if (save && remember && Utilities.IsValid(Networking.LocalPlayer)) PlayerData.SetInt(saveKey, mode);
        }

        private void Show()
        {
            bool on = mode != Off && !_away;
            if (mirror != null)
            {
                mirror.SetActive(false);
                if (on && reflection != null)
                {
                    reflection.m_ReflectLayers = mode == Low ? lowLayers : mode == Medium ? mediumLayers : highLayers;
                    reflection.m_DisablePixelLights = mode != High;
                }
                mirror.SetActive(on);
            }
            else
            {
                bool high = on && mode == High, low = on && mode != High;
                if (!high && mirrorHigh != null) mirrorHigh.SetActive(false);
                if (!low && mirrorLow != null) mirrorLow.SetActive(false);
                if (high && mirrorHigh != null) mirrorHigh.SetActive(true);
                if (low && mirrorLow != null) mirrorLow.SetActive(true);
            }
            for (int i = 0; onWhileMirror != null && i < onWhileMirror.Length; i++) if (onWhileMirror[i] != null) onWhileMirror[i].SetActive(on);
            string[] names = { "Off", "Low", "Medium", "High" };
            if (label != null) label.text = "Mirror: " + names[mode] + (_away && mode != Off ? " (paused)" : "");
            InteractionText = "Mirror: " + names[mode] + " (just for you)";
            for (int i = 0; indicators != null && i < indicators.Length; i++)
            {
                if (indicators[i] == null) continue;
                Material mat = i % 4 == mode ? indicatorOn : indicatorOff;
                if (mat != null) indicators[i].sharedMaterial = mat;
            }
        }
    }
}
