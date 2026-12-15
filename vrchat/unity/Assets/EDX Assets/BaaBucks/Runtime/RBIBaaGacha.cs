// RBI BaaBucks, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the BaaBucks gacha in Maddie's cozy world (CozyGachaMachine).
//
// A gacha machine paid in BaaBucks (from the RBI Wallet):
//   • Spin: pay 'spinCost', roll a tier (weights you set, Common/Rare/Ultra-rare by default), then a prize in that tier.
//     A pity timer guarantees a tier (Rare by default) after so many spins without one. Saved per player.
//   • Collection: unlocked prizes are saved per player (an int mask, up to 31 prizes). Duplicates refund a few BaaBucks
//     by tier. Finishing the set pays a completion bonus, once.
//   • Prizes: ONE pooled pickup per prize, parked inside the machine; a synced mask shows which are out. A prize that's out
//     shows "In use" rather than spawning twice. Unlocked prizes can be spawned again from the board.
//   • Everyone sees the crank turn and the rare / ultra-rare bursts; late joiners adopt the state without replays.
//   • Hooks: RBI Pickup Reset calls _OnPickupReset (idle prizes go home); RBI Void Catcher calls _ParkIfPrize.
// No Update loop: the crank and the board tick are self-scheduled. A fun counter, not a secure economy.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDK3.Persistence;
using VRC.SDKBase;
using VRC.Udon;
using RBI.Core;

namespace RBI.BaaBucks
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBIBaaGacha : UdonSharpBehaviour
    {
        [Header("Money")]
        public RBIWallet wallet;
        public int spinCost = 5;
        public int spinCooldownMs = 4000;

        [Header("Odds")]
        public string[] tierNames = { "Common", "Rare", "Ultra-rare" };
        [Tooltip("Relative chance of each tier (55 / 33 / 12 matches the cozy world).")]
        public int[] tierWeights = { 55, 33, 12 };
        public Color[] tierColours = { new Color(0.85f, 0.85f, 0.85f), new Color(0.45f, 0.7f, 1f), new Color(1f, 0.75f, 0.3f) };
        [Tooltip("Guarantee tier 'pityTier' or better after this many spins without one. 0 = no pity.")]
        public int pityAt = 10;
        public int pityTier = 1;
        [Tooltip("BaaBucks back for a duplicate, by tier.")]
        public int[] duplicateRefund = { 1, 2, 4 };
        [Tooltip("BaaBucks for collecting every prize (paid once).")]
        public int completionBonus = 25;

        [Header("Saved per player")]
        [Tooltip("Keep \"gacha_unlocked_mask\" to share a collection with the cozy world's gacha in the same world.")]
        public string collectionKey = "gacha_unlocked_mask";
        public string pityKey = "rbi_gacha_pity";
        public string completeKey = "rbi_gacha_complete";
        public string spinsKey = "rbi_gacha_spins";

        [Header("Prizes (up to 31, one pooled pickup each)")]
        public GameObject[] prizes;
        public string[] prizeNames;
        public int[] prizeTier;
        public Sprite[] prizeIcons;
        [Tooltip("Where a prize comes out.")]
        public Transform tray;

        [Header("Machine")]
        public Transform crank;
        public float crankSeconds = 1f;
        public ParticleSystem[] tierBursts;
        public AudioSource spinSound;
        public AudioSource[] tierSounds;
        public Text machineLabel;

        [Header("Board (optional)")]
        public Text balanceText;
        public Text collectedText;
        public Text pityText;
        public GameObject banner;
        public Text bannerText;
        public Image[] cardIcons;
        public Text[] cardNames;
        public Text[] cardTags;
        public Button[] spawnButtons;
        public Text[] spawnLabels;
        public Color lockedTint = new Color(0.165f, 0.165f, 0.18f, 1f);

        [Header("Events")]
        public UdonBehaviour[] listeners;
        public string prizeEvent = "_OnGachaPrize";

        [UdonSynced] [HideInInspector] public int spinCount;      // synced: bumps on every spin, so everyone plays the effects
        [UdonSynced] [HideInInspector] public int lastPrize = -1;
        [UdonSynced] [HideInInspector] public int outMask;        // prizes currently out of the machine
        [UdonSynced] [HideInInspector] public int lastSpinMs;

        [System.NonSerialized] public int collection;
        [System.NonSerialized] public int pity;
        [System.NonSerialized] public int mySpins;
        // For RBI Void Catcher: set _parkTarget, send _ParkIfPrize, read _parkHandled.
        [System.NonSerialized] public GameObject _parkTarget;
        [System.NonSerialized] public bool _parkHandled;

        private bool _restored, _syncedOnce, _crankBusy;
        private int _seenSpin;
        private float _crankT;
        private Vector3[] _parkPos;
        private Quaternion[] _parkRot;

        private void Start()
        {
            int n = prizes == null ? 0 : prizes.Length;
            _parkPos = new Vector3[n];
            _parkRot = new Quaternion[n];
            for (int i = 0; i < n; i++)
                if (prizes[i] != null) { _parkPos[i] = prizes[i].transform.localPosition; _parkRot[i] = prizes[i].transform.localRotation; }
            Refresh();
        }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player) || !player.isLocal) return;
            _restored = true;
            ReadSaved();
            Refresh();
        }

        public override void OnPlayerDataUpdated(VRCPlayerApi player, PlayerData.Info[] infos)
        {
            if (!_restored || !Utilities.IsValid(player) || !player.isLocal) return;
            ReadSaved();
            Refresh();
        }

        private void ReadSaved()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            if (!PlayerData.TryGetInt(me, collectionKey, out collection)) collection = 0;
            if (!PlayerData.TryGetInt(me, pityKey, out pity)) pity = 0;
            if (!PlayerData.TryGetInt(me, spinsKey, out mySpins)) mySpins = 0;
        }

        /// Wallet listener: the balance changed somewhere.
        public void _OnBalanceChanged()
        {
            Refresh();
        }

        // ---------------------------------------------------------------- spin

        public override void Interact()
        {
            _Spin();
        }

        public void _Spin()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            if (!Utilities.IsValid(me) || prizes == null || prizes.Length == 0) return;
            if (!_restored || wallet == null || !wallet.ready) { Say("Loading your BaaBucks..."); return; }
            int now = Networking.GetServerTimeInMilliseconds();
            if (lastSpinMs != 0 && now - lastSpinMs < spinCooldownMs) { Say("The machine is still turning..."); return; }
            ReadSaved();   // fresh, in case another script changed them
            // Roll first and pay after, so a machine set up with a tier that has no prizes never takes your money.
            int tier = GachaRules.Tier(Random.value, tierWeights, pity, pityAt, pityTier);
            int prize = GachaRules.Prize(Random.value, prizeTier, tier);
            if (prize < 0) { Say("This machine has no prizes set up yet. Your BaaBucks are safe."); return; }
            if (!wallet._Spend(spinCost)) { Say("You need " + wallet._Format(spinCost) + " to spin (you have " + wallet._Balance() + ")."); return; }
            tier = prizeTier[prize];
            bool duplicate = GachaRules.Has(collection, prize);
            pity = GachaRules.NextPity(pity, tier, pityTier);
            collection = GachaRules.With(collection, prize);
            mySpins++;
            PlayerData.SetInt(collectionKey, collection);
            PlayerData.SetInt(pityKey, pity);
            PlayerData.SetInt(spinsKey, mySpins);

            string line = TierName(tier) + ": " + PrizeName(prize);
            if (duplicate)
            {
                int back = GachaRules.DuplicateRefund(tier, duplicateRefund, spinCost);
                if (back > 0) { wallet._Add(back); line += " (duplicate: +" + wallet._Format(back) + ")"; }
            }
            else line += ". New!";
            CheckComplete();

            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(me, gameObject);
            spinCount++;
            lastPrize = prize;
            lastSpinMs = now;
            bool spawn = !GachaRules.Has(outMask, prize);
            if (spawn) { outMask = GachaRules.With(outMask, prize); Place(prize); }
            else line += " It's already out.";
            RequestSerialization();
            _seenSpin = spinCount;
            ApplyOut();
            Effects(prize);
            Say(line);
            Refresh();
            EDXEvents.Send(listeners, prizeEvent);
        }

        private void CheckComplete()
        {
            if (completionBonus <= 0 || !GachaRules.Complete(collection, prizes.Length)) return;
            bool done;
            if (PlayerData.TryGetBool(Networking.LocalPlayer, completeKey, out done) && done) return;
            PlayerData.SetBool(completeKey, true);
            wallet._Add(completionBonus);
            SendCustomEventDelayedSeconds(nameof(_SayComplete), 4.2f);
        }

        public void _SayComplete()
        {
            Say("Set complete! +" + (wallet != null ? wallet._Format(completionBonus) : completionBonus.ToString()));
        }

        /// Puts a prize in the tray (switched on first: networking on an inactive object is unreliable; TeleportTo needs the owner).
        private void Place(int i)
        {
            GameObject p = prizes[i];
            if (p == null || tray == null) return;
            p.transform.SetPositionAndRotation(tray.position, tray.rotation);
            p.SetActive(true);
            Networking.SetOwner(Networking.LocalPlayer, p);
            VRCObjectSync os = (VRCObjectSync)p.GetComponent(typeof(VRCObjectSync));
            if (os != null) { os.TeleportTo(tray); os.FlagDiscontinuity(); }
            Rigidbody rb = p.GetComponent<Rigidbody>();
            if (rb != null && !rb.isKinematic) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        }

        public override void OnDeserialization()
        {
            ApplyOut();
            if (!_syncedOnce) { _syncedOnce = true; _seenSpin = spinCount; }   // late joiner: adopt, don't replay
            else if (spinCount != _seenSpin) { _seenSpin = spinCount; if (lastPrize >= 0) Effects(lastPrize); }
            Refresh();
        }

        private void ApplyOut()
        {
            for (int i = 0; prizes != null && i < prizes.Length; i++)
            {
                if (prizes[i] == null) continue;
                bool isOut = GachaRules.Has(outMask, i);
                if (prizes[i].activeSelf == isOut) continue;
                if (isOut && tray != null) prizes[i].transform.SetPositionAndRotation(tray.position, tray.rotation);
                if (!isOut) ParkPose(i);
                prizes[i].SetActive(isOut);
            }
        }

        // ---------------------------------------------------------------- parking

        private void ParkPose(int i)
        {
            if (_parkPos == null || i >= _parkPos.Length || prizes[i] == null) return;
            Transform t = prizes[i].transform;
            t.localPosition = _parkPos[i];
            t.localRotation = _parkRot[i];
            Rigidbody rb = prizes[i].GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = t.position;
                rb.rotation = t.rotation;
                if (!rb.isKinematic) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            }
        }

        private void Park(int i)
        {
            outMask &= -1 ^ (1 << i);   // -1 ^ x is ~x (Udon has no ~)
            GameObject p = prizes[i];
            if (p == null) return;
            if (p.activeSelf)
            {
                Networking.SetOwner(Networking.LocalPlayer, p);
                ParkPose(i);
                VRCObjectSync os = (VRCObjectSync)p.GetComponent(typeof(VRCObjectSync));
                if (os != null) os.FlagDiscontinuity();
                p.SetActive(false);
            }
            else ParkPose(i);
        }

        private bool Held(int i)
        {
            if (prizes[i] == null) return false;
            VRC_Pickup p = (VRC_Pickup)prizes[i].GetComponent(typeof(VRC_Pickup));
            return p != null && p.IsHeld;
        }

        /// Sends every prize that's out and not held back into the machine.
        public void _ReturnIdlePrizes()
        {
            if (prizes == null) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            int n = 0;
            for (int i = 0; i < prizes.Length; i++)
            {
                if (!GachaRules.Has(outMask, i) || Held(i)) continue;
                Park(i);
                n++;
            }
            RequestSerialization();
            ApplyOut();
            Refresh();
            if (n > 0) Say(n + " prize" + (n == 1 ? "" : "s") + " returned to the machine.");
        }

        /// RBI Pickup Reset listener.
        public void _OnPickupReset()
        {
            _ReturnIdlePrizes();
        }

        /// RBI Void Catcher hook: if _parkTarget is a prize, it goes home and _parkHandled is set.
        public void _ParkIfPrize()
        {
            _parkHandled = false;
            if (prizes == null || _parkTarget == null) return;
            for (int i = 0; i < prizes.Length; i++)
            {
                if (prizes[i] != _parkTarget) continue;
                _parkHandled = true;
                if (Held(i)) return;
                if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
                Park(i);
                RequestSerialization();
                ApplyOut();
                Refresh();
                return;
            }
        }

        // ---------------------------------------------------------------- board spawn

        public void _Spawn0() { Spawn(0); }
        public void _Spawn1() { Spawn(1); }
        public void _Spawn2() { Spawn(2); }
        public void _Spawn3() { Spawn(3); }
        public void _Spawn4() { Spawn(4); }
        public void _Spawn5() { Spawn(5); }
        public void _Spawn6() { Spawn(6); }
        public void _Spawn7() { Spawn(7); }
        public void _Spawn8() { Spawn(8); }
        public void _Spawn9() { Spawn(9); }
        public void _Spawn10() { Spawn(10); }
        public void _Spawn11() { Spawn(11); }
        public void _Spawn12() { Spawn(12); }
        public void _Spawn13() { Spawn(13); }
        public void _Spawn14() { Spawn(14); }
        public void _Spawn15() { Spawn(15); }

        /// Spawns an unlocked prize from the board (other scripts can pass any index).
        public void _SpawnPrize(int i)
        {
            Spawn(i);
        }

        private void Spawn(int i)
        {
            if (prizes == null || i < 0 || i >= prizes.Length) return;
            if (!GachaRules.Has(collection, i)) { Say("Win it at the machine first!"); return; }
            if (GachaRules.Has(outMask, i)) { Say(PrizeName(i) + " is in use."); return; }
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            outMask = GachaRules.With(outMask, i);
            Place(i);
            RequestSerialization();
            ApplyOut();
            Refresh();
        }

        // ---------------------------------------------------------------- effects and board

        private void Effects(int prize)
        {
            if (spinSound != null) spinSound.Play();
            _crankT = 0f;
            if (!_crankBusy) { _crankBusy = true; SendCustomEventDelayedFrames(nameof(_CrankStep), 1); }
            int tier = prizeTier != null && prize >= 0 && prize < prizeTier.Length ? prizeTier[prize] : 0;
            if (tierBursts != null && tier < tierBursts.Length && tierBursts[tier] != null) tierBursts[tier].Play();
            if (tierSounds != null && tier < tierSounds.Length && tierSounds[tier] != null) tierSounds[tier].Play();
        }

        public void _CrankStep()
        {
            _crankT += Time.deltaTime;
            float t = Mathf.Clamp01(_crankT / Mathf.Max(0.1f, crankSeconds));
            if (crank != null) crank.localRotation = Quaternion.Euler(0f, 0f, -360f * (t * t * (3f - 2f * t)));
            if (t >= 1f) { _crankBusy = false; return; }
            SendCustomEventDelayedFrames(nameof(_CrankStep), 1);
        }

        private string TierName(int t) { return tierNames != null && t >= 0 && t < tierNames.Length ? tierNames[t] : ""; }
        private string PrizeName(int i) { return prizeNames != null && i >= 0 && i < prizeNames.Length ? prizeNames[i] : "Prize " + (i + 1); }

        private void Refresh()
        {
            int n = prizes == null ? 0 : prizes.Length;
            bool ready = _restored && wallet != null && wallet.ready;
            int balance = ready ? wallet._Balance() : 0;
            if (balanceText != null) balanceText.text = ready ? wallet._Format(balance) : "Loading...";
            if (collectedText != null) collectedText.text = "Collected " + GachaRules.Count(collection, n) + " / " + n;
            if (pityText != null) pityText.text = pityAt > 0 ? TierName(pityTier) + " guaranteed in " + Mathf.Max(1, pityAt - pity) + " spin" + (pityAt - pity == 1 ? "" : "s") : "";
            bool can = ready && balance >= spinCost;
            string cost = wallet != null ? wallet._Format(spinCost) : spinCost.ToString();
            if (machineLabel != null) machineLabel.text = can ? "SPIN: " + cost : "NEED " + cost;
            InteractionText = can ? "Spin (" + cost + ")" : "Need " + cost + " to spin";
            for (int i = 0; i < n; i++)
            {
                bool got = GachaRules.Has(collection, i), isOut = GachaRules.Has(outMask, i);
                int tier = prizeTier != null && i < prizeTier.Length ? prizeTier[i] : 0;
                if (cardIcons != null && i < cardIcons.Length && cardIcons[i] != null)
                {
                    if (prizeIcons != null && i < prizeIcons.Length && prizeIcons[i] != null) cardIcons[i].sprite = prizeIcons[i];
                    cardIcons[i].color = got ? Color.white : lockedTint;
                }
                if (cardNames != null && i < cardNames.Length && cardNames[i] != null) cardNames[i].text = got ? PrizeName(i) : "???";
                if (cardTags != null && i < cardTags.Length && cardTags[i] != null)
                {
                    cardTags[i].text = TierName(tier);
                    if (tierColours != null && tier < tierColours.Length) cardTags[i].color = tierColours[tier];
                }
                if (spawnButtons != null && i < spawnButtons.Length && spawnButtons[i] != null) spawnButtons[i].interactable = got && !isOut;
                if (spawnLabels != null && i < spawnLabels.Length && spawnLabels[i] != null) spawnLabels[i].text = !got ? "Locked" : isOut ? "In use" : "Spawn";
            }
        }

        private void Say(string s)
        {
            if (bannerText != null) bannerText.text = s;
            if (banner == null) return;
            banner.SetActive(true);
            _said++;
            SendCustomEventDelayedSeconds(nameof(_HideBanner), 4f);
        }

        private int _said, _hidden;

        public void _HideBanner()
        {
            // Each message asks to be hidden 4 s later; only the newest one's timer actually hides it.
            _hidden++;
            if (_hidden < _said) return;
            if (banner != null) banner.SetActive(false);
        }
    }
}
