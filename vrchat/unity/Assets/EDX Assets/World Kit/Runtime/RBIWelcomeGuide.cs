// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the cozy world's Welcome Guide (CozyWelcomePopup).
//
// A welcome card that fades in when you arrive: pages (rooms, house rules, credits...), Night Mode, mirror quality,
// furniture and any other personal toggles, all in one place. "Don't show on join" is remembered per player.
// Open it again from a plaque, the wrist orb in VR or a key on desktop (RBI Welcome Plaque).
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;
using VRC.Udon;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIWelcomeGuide : UdonSharpBehaviour
    {
        [Header("Card")]
        public GameObject card;
        public CanvasGroup cardGroup;
        public float fadeSeconds = 0.45f;
        public bool showOnJoin = true;
        public string hideKey = "rbi_welcome_hidden";
        public Toggle dontShowToggle;

        [Header("Pages")]
        public GameObject[] pages;
        public Text pageLabel;
        public Button[] tabButtons;
        [Tooltip("The tab buttons' backgrounds: the open page's tab is lit up.")]
        public Image[] tabImages;
        [Tooltip("The Off / Low / Medium / High buttons' backgrounds: the mirrors' current setting is lit up.")]
        public Image[] mirrorImages;
        public Color activeColour = new Color(0.55f, 0.27f, 0.36f, 1f);
        public Color idleColour = new Color(0.2f, 0.1f, 0.149f, 1f);

        [Header("Settings it controls")]
        public RBINightMode nightMode;
        public RBIMirror[] mirrors;
        public RBIFurnitureColliders furniture;
        public Text furnitureLabel;
        [Tooltip("Extra on/off things (RBI Local Toggle, RBI Seat Prompts...). Each gets _Toggle.")]
        public UdonBehaviour[] extraToggles;

        [Header("Placement")]
        [Tooltip("Optional: the canvas is moved in front of you when opened from the plaque.")]
        public Transform canvas;
        public float distance = 1.4f;
        [Tooltip("True if the canvas reads correctly with its blue (Z) axis pointing away from you.")]
        public bool faceAway = true;

        [System.NonSerialized] public int page;
        private int _fadeDir;
        private bool _stepQueued, _hidden, _syncingToggle;

        private void Start()
        {
            InteractionText = "Open the Welcome Guide";
            if (card != null) card.SetActive(false);
            ShowPage(0);
            SendCustomEventDelayedSeconds(nameof(_MirrorLabels), 2f);   // after the mirrors have restored their saved setting
        }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player) || !player.isLocal) return;
            bool h;
            _hidden = PlayerData.TryGetBool(player, hideKey, out h) && h;
            _syncingToggle = true;
            if (dontShowToggle != null) dontShowToggle.isOn = _hidden;
            _syncingToggle = false;
            if (showOnJoin && !_hidden) _Open();
        }

        public override void Interact() { _OpenInFront(); }

        public void _Open()
        {
            if (card == null) return;
            if (!card.activeSelf && cardGroup != null) cardGroup.alpha = 0f;
            card.SetActive(true);
            if (cardGroup != null) { cardGroup.interactable = true; cardGroup.blocksRaycasts = true; }
            Labels();
            Fade(1);
        }

        /// Opens the card about a metre and a half in front of your head.
        public void _OpenInFront()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            if (canvas != null && Utilities.IsValid(me))
            {
                VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
                Vector3 fwd = head.rotation * Vector3.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                fwd.Normalize();
                canvas.position = head.position + fwd * distance;
                canvas.rotation = Quaternion.LookRotation(faceAway ? fwd : -fwd, Vector3.up);
            }
            _Open();
        }

        public void _Close()
        {
            if (card == null || !card.activeSelf) return;
            if (cardGroup != null) { cardGroup.interactable = false; cardGroup.blocksRaycasts = false; }
            Fade(-1);
        }

        public void _Toggle()
        {
            if (card != null && card.activeSelf) _Close();
            else _OpenInFront();
        }

        public void _DontShowChanged()
        {
            if (_syncingToggle || dontShowToggle == null) return;
            _hidden = dontShowToggle.isOn;
            if (Utilities.IsValid(Networking.LocalPlayer)) PlayerData.SetBool(hideKey, _hidden);
        }

        // ---------------------------------------------------------------- pages

        public void _NextPage() { ShowPage(page + 1); }
        public void _PreviousPage() { ShowPage(page - 1); }
        public void _Page0() { ShowPage(0); }
        public void _Page1() { ShowPage(1); }
        public void _Page2() { ShowPage(2); }
        public void _Page3() { ShowPage(3); }
        public void _Page4() { ShowPage(4); }
        public void _Page5() { ShowPage(5); }

        private void ShowPage(int p)
        {
            int n = pages == null ? 0 : pages.Length;
            if (n == 0) return;
            page = (p % n + n) % n;
            for (int i = 0; i < n; i++) if (pages[i] != null) pages[i].SetActive(i == page);
            // The open tab is lit up rather than greyed out (a disabled button drew blank).
            for (int i = 0; tabImages != null && i < tabImages.Length; i++) if (tabImages[i] != null) tabImages[i].color = i == page ? activeColour : idleColour;
            if (pageLabel != null) pageLabel.text = (page + 1) + " / " + n;
        }

        // ---------------------------------------------------------------- settings

        public void _MirrorOff() { for (int i = 0; mirrors != null && i < mirrors.Length; i++) if (mirrors[i] != null) mirrors[i]._SetOff(); _MirrorLabels(); }
        public void _MirrorLow() { for (int i = 0; mirrors != null && i < mirrors.Length; i++) if (mirrors[i] != null) mirrors[i]._SetLow(); _MirrorLabels(); }
        public void _MirrorMedium() { for (int i = 0; mirrors != null && i < mirrors.Length; i++) if (mirrors[i] != null) mirrors[i]._SetMedium(); _MirrorLabels(); }
        public void _MirrorHigh() { for (int i = 0; mirrors != null && i < mirrors.Length; i++) if (mirrors[i] != null) mirrors[i]._SetHigh(); _MirrorLabels(); }

        public void _Furniture()
        {
            if (furniture != null) furniture._Toggle();
            Labels();
        }

        public void _Extra0() { Extra(0); }
        public void _Extra1() { Extra(1); }
        public void _Extra2() { Extra(2); }
        public void _Extra3() { Extra(3); }

        private void Extra(int i)
        {
            if (extraToggles != null && i < extraToggles.Length && extraToggles[i] != null) extraToggles[i].SendCustomEvent("_Toggle");
        }

        public void _NightDarker() { if (nightMode != null) nightMode._Darker(); }
        public void _NightLighter() { if (nightMode != null) nightMode._Lighter(); }
        public void _NightOff() { if (nightMode != null) nightMode._Off(); }

        /// Lights up the button for the first mirror's setting (they're all set together from here).
        public void _MirrorLabels()
        {
            int mode = -1;
            for (int i = 0; mirrors != null && i < mirrors.Length && mode < 0; i++) if (mirrors[i] != null) mode = mirrors[i].mode;
            for (int i = 0; mirrorImages != null && i < mirrorImages.Length; i++) if (mirrorImages[i] != null) mirrorImages[i].color = i == mode ? activeColour : idleColour;
        }

        private void Labels()
        {
            _MirrorLabels();
            if (furnitureLabel != null && furniture != null) furnitureLabel.text = furniture.solid ? "Furniture: solid" : "Furniture: walk through";
        }

        // ---------------------------------------------------------------- fade (only while fading)

        private void Fade(int dir)
        {
            _fadeDir = dir;
            if (cardGroup == null) { Finish(); return; }
            if (!_stepQueued) { _stepQueued = true; SendCustomEventDelayedFrames(nameof(_FadeStep), 1); }
        }

        public void _FadeStep()
        {
            _stepQueued = false;
            if (_fadeDir == 0 || cardGroup == null) return;
            float step = fadeSeconds > 0.01f ? Time.deltaTime / fadeSeconds : 1f;
            float a = Mathf.Clamp01(cardGroup.alpha + _fadeDir * step);
            cardGroup.alpha = a;
            if ((_fadeDir > 0 && a >= 1f) || (_fadeDir < 0 && a <= 0f)) { Finish(); return; }
            _stepQueued = true;
            SendCustomEventDelayedFrames(nameof(_FadeStep), 1);
        }

        private void Finish()
        {
            if (_fadeDir < 0 && card != null) { if (cardGroup != null) cardGroup.alpha = 0f; card.SetActive(false); }
            else if (cardGroup != null) cardGroup.alpha = 1f;
            _fadeDir = 0;
        }
    }
}
