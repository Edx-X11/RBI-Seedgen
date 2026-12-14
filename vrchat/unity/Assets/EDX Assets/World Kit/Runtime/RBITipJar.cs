// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the Laughing Fox tip jar in Maddie's cozy world (CozyFoxTipJar).
//
// A tip jar for VRChat's creator economy. Click it and VRChat's purchase screen opens for that player only
// (Store.OpenListing). When anyone tips, every client celebrates: a bell, one coin dropping per tip (pooled, capped),
// the coin heap rising, a "Thanks, name!" line, and a running thank-you list for the instance. Late joiners don't replay
// old tips. Optionally the tipper gets a few BaaBucks as a thank-you (cosmetic only).
// A tip unlocks nothing. Keep this the only UdonBehaviour on its object (VRChat's store events can miss otherwise).
using TMPro;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.Economy;
using VRC.SDKBase;
using VRC.Udon;
using RBI.Core;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBITipJar : UdonSharpBehaviour
    {
        [Header("Store")]
        [Tooltip("Your tip Udon product. Referencing it here is also what lets the world receive its events.")]
        public UdonProduct tipProduct;
        [Tooltip("The Instant listing to open (listing IDs start with prod_). From vrchat.com > Marketplace > Storefront.")]
        public string tipListingId = "";
        public string interactText = "Leave a tip";

        [Header("Thank-you")]
        public AudioSource bell;
        public AudioSource clink;
        public AudioClip clinkClip;
        public GameObject pressGlow;
        public Text thanksText;
        public TextMeshPro thanksTmp;
        [Tooltip("Hidden while a thank-you shows (e.g. the clock it replaces).")]
        public GameObject[] hideWhileThanking;
        public float thanksSeconds = 6f;
        [Tooltip("This instance's tippers, newest first.")]
        public Text tipperList;
        public int tipperListLength = 6;
        [Tooltip("BaaBucks the tipper gets per tip, as a thank-you. 0 = none.")]
        public int baaBucksPerTip = 0;
        public RBIWallet wallet;

        [Header("Coins (pooled)")]
        public Transform[] coins;
        public int coinsPerTipCap = 10;
        public Transform coinHeap;
        public float heapBaseHeight = 0.02f;
        public float heapStepPerTip = 0.002f;
        public float heapMaxHeight = 0.09f;
        public float mouthHeight = 0.17f;
        public float coinScatterRadius = 0.03f;

        [Header("Card")]
        public TextMeshPro cardLine;
        public string fallbackLine = "Tips opening soon";

        [Header("Events")]
        public UdonBehaviour[] listeners;
        public string tipEvent = "_OnTip";

        [System.NonSerialized] public bool ready;
        [System.NonSerialized] public int tipsThisInstance;
        [System.NonSerialized] public string lastTipper = "";

        private float _heap;
        private int _thanksPending, _dropCount;
        private bool _dropLoop;
        private float[] _start, _targetY, _spin;
        private bool[] _landed;
        private Vector3[] _xz;
        private string[] _tippers;
        private int _tipperCount;

        private void Start()
        {
            int n = coins != null ? coins.Length : 0;
            _start = new float[n]; _targetY = new float[n]; _landed = new bool[n]; _xz = new Vector3[n]; _spin = new float[n];
            for (int i = 0; i < n; i++) if (coins[i] != null) coins[i].gameObject.SetActive(false);
            _tippers = new string[Mathf.Max(1, tipperListLength)];
            if (pressGlow != null) pressGlow.SetActive(false);
            ShowThanksObjects(false);
            _heap = heapBaseHeight;
            ApplyHeap();
            string id = tipListingId != null ? tipListingId.Trim() : "";
            ready = tipProduct != null && id.StartsWith("prod_");
            InteractionText = ready ? interactText : fallbackLine;
            if (!ready)
            {
                if (cardLine != null) cardLine.text = fallbackLine;
                Debug.LogWarning("[RBI Tip Jar] Not set up yet: " + (tipProduct == null ? "the tip product is empty" : "the listing ID is empty or doesn't start with prod_") + ".");
            }
            ShowTippers();
        }

        public override void Interact()
        {
            Flash();
            if (ready) Store.OpenListing(tipListingId.Trim());
        }

        private void Flash()
        {
            if (pressGlow == null) return;
            pressGlow.SetActive(true);
            SendCustomEventDelayedSeconds(nameof(_GlowOff), 0.35f);
        }

        public void _GlowOff()
        {
            if (pressGlow != null) pressGlow.SetActive(false);
        }

        public override void OnPurchaseConfirmedMultiple(IProduct product, VRCPlayerApi player, bool purchasedNow, int quantity)
        {
            if (!purchasedNow || product == null || tipProduct == null || product.ID != tipProduct.ID) return;
            string who = Utilities.IsValid(player) ? player.displayName : "friend";
            int q = quantity < 1 ? 1 : quantity;
            tipsThisInstance += q;
            lastTipper = who;
            if (bell != null) bell.Play();
            _heap = Mathf.Min(heapMaxHeight, _heap + heapStepPerTip * q);
            ApplyHeap();
            Drop(Mathf.Min(q, coinsPerTipCap));
            Thanks(who, q);
            AddTipper(who, q);
            if (baaBucksPerTip > 0 && wallet != null && Utilities.IsValid(player) && player.isLocal) wallet._Add(baaBucksPerTip * q);
            EDXEvents.Send(listeners, tipEvent);
        }

        public override void OnPurchaseExpired(IProduct product, VRCPlayerApi player)
        {
            // Instant tips have no duration and unlock nothing.
        }

        private void AddTipper(string who, int q)
        {
            string line = q > 1 ? who + " x" + q : who;
            for (int i = _tippers.Length - 1; i > 0; i--) _tippers[i] = _tippers[i - 1];
            _tippers[0] = line;
            if (_tipperCount < _tippers.Length) _tipperCount++;
            ShowTippers();
        }

        private void ShowTippers()
        {
            if (tipperList == null) return;
            if (_tipperCount == 0) { tipperList.text = "Be the first to tip!"; return; }
            string s = "";
            for (int i = 0; i < _tipperCount; i++) s += (i > 0 ? "\n" : "") + _tippers[i];
            tipperList.text = s;
        }

        private void ApplyHeap()
        {
            if (coinHeap == null || heapBaseHeight <= 0f) return;
            Vector3 s = coinHeap.localScale;
            coinHeap.localScale = new Vector3(s.x, _heap / heapBaseHeight, s.z);
        }

        private void Drop(int n)
        {
            if (coins == null) return;
            if (n > coins.Length) n = coins.Length;
            for (int i = 0; i < coins.Length; i++) if (coins[i] != null) coins[i].gameObject.SetActive(false);
            float now = Time.time;
            for (int i = 0; i < n; i++)
            {
                float a = Random.Range(0f, 6.2832f), r = Random.Range(0f, coinScatterRadius);
                _xz[i] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                _start[i] = now + i * 0.14f;
                _targetY[i] = _heap + 0.003f + i * 0.0015f;
                _landed[i] = false;
                _spin[i] = Random.Range(0f, 360f);
                if (coins[i] != null) coins[i].localPosition = new Vector3(_xz[i].x, mouthHeight, _xz[i].z);
            }
            _dropCount = n;
            if (!_dropLoop && n > 0) { _dropLoop = true; SendCustomEventDelayedFrames(nameof(_DropStep), 1); }
        }

        public void _DropStep()
        {
            bool any = false;
            float now = Time.time;
            for (int i = 0; i < _dropCount; i++)
            {
                if (_landed[i] || coins[i] == null) continue;
                float t = now - _start[i];
                if (t < 0f) { any = true; continue; }
                if (!coins[i].gameObject.activeSelf) coins[i].gameObject.SetActive(true);
                float y = mouthHeight - 4.9f * t * t;
                if (y <= _targetY[i])
                {
                    y = _targetY[i];
                    _landed[i] = true;
                    coins[i].localRotation = Quaternion.Euler(Random.Range(-12f, 12f), _spin[i], Random.Range(-12f, 12f));
                    if (clink != null && clinkClip != null) { clink.pitch = Random.Range(0.9f, 1.15f); clink.PlayOneShot(clinkClip, 0.85f); }
                }
                else
                {
                    any = true;
                    coins[i].localRotation = Quaternion.Euler(t * 900f, _spin[i], t * 420f);
                }
                coins[i].localPosition = new Vector3(_xz[i].x, y, _xz[i].z);
            }
            if (any) SendCustomEventDelayedFrames(nameof(_DropStep), 1);
            else _dropLoop = false;
        }

        private void Thanks(string who, int q)
        {
            string s = q > 1 ? "Thanks, " + who + "! x" + q : "Thanks, " + who + "!";
            if (thanksText != null) thanksText.text = s;
            if (thanksTmp != null) thanksTmp.text = s;
            ShowThanksObjects(true);
            _thanksPending++;
            SendCustomEventDelayedSeconds(nameof(_EndThanks), thanksSeconds);
        }

        public void _EndThanks()
        {
            _thanksPending--;
            if (_thanksPending > 0) return;
            _thanksPending = 0;
            ShowThanksObjects(false);
        }

        private void ShowThanksObjects(bool on)
        {
            if (thanksText != null) thanksText.gameObject.SetActive(on);
            if (thanksTmp != null) thanksTmp.gameObject.SetActive(on);
            for (int i = 0; hideWhileThanking != null && i < hideWhileThanking.Length; i++)
                if (hideWhileThanking[i] != null) hideWhileThanking[i].SetActive(!on);
        }
    }
}
