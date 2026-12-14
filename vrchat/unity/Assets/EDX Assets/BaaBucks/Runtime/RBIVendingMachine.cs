// RBI BaaBucks, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// A drinks machine: up to 8 slots, each with a price and a pool of drinks (VRCObjectPool). Press a slot's button, pay
// from your wallet, and a drink drops into the tray for everyone. Empties return to the pool by themselves (RBI Baa Drink).
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Components;
using VRC.Udon;
using RBI.Core;

namespace RBI.BaaBucks
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIVendingMachine : UdonSharpBehaviour
    {
        public RBIWallet wallet;
        public string[] slotNames;
        public int[] prices;
        public VRCObjectPool[] pools;
        [Tooltip("Where drinks come out.")]
        public Transform tray;
        public float cooldownSeconds = 2f;

        [Header("Looks and sounds")]
        public Text screen;
        public Text[] priceLabels;
        public AudioSource vendSound;
        public AudioSource deniedSound;

        [Header("Events")]
        public UdonBehaviour[] listeners;
        public string vendEvent = "_OnVend";

        [System.NonSerialized] public int lastSlot = -1;
        private float _nextAllowed;

        private void Start()
        {
            if (priceLabels != null && wallet != null)
                for (int i = 0; i < priceLabels.Length && i < prices.Length; i++)
                    if (priceLabels[i] != null) priceLabels[i].text = wallet._Format(prices[i]);
            Say("Pick a drink");
        }

        public void _Slot0() { Vend(0); }
        public void _Slot1() { Vend(1); }
        public void _Slot2() { Vend(2); }
        public void _Slot3() { Vend(3); }
        public void _Slot4() { Vend(4); }
        public void _Slot5() { Vend(5); }
        public void _Slot6() { Vend(6); }
        public void _Slot7() { Vend(7); }

        /// Buys from a slot (other scripts can call it with any slot number).
        public void _Vend(int slot)
        {
            Vend(slot);
        }

        private void Vend(int slot)
        {
            if (pools == null || slot < 0 || slot >= pools.Length || pools[slot] == null || wallet == null) return;
            if (Time.time < _nextAllowed) return;
            if (!wallet.ready) { Say("Loading your wallet..."); return; }
            string name = slotNames != null && slot < slotNames.Length ? slotNames[slot] : "Drink";
            int price = prices != null && slot < prices.Length ? prices[slot] : 0;
            VRCObjectPool pool = pools[slot];
            if (!Networking.IsOwner(pool.gameObject)) Networking.SetOwner(Networking.LocalPlayer, pool.gameObject);
            if (!wallet._CanAfford(price)) { Denied("You need " + wallet._Format(price) + " for " + name); return; }
            GameObject drink = pool.TryToSpawn();
            if (drink == null) { Denied(name + " is sold out: finish one and it comes back"); return; }
            if (!wallet._Spend(price)) { pool.Return(drink); Denied("You need " + wallet._Format(price)); return; }
            _nextAllowed = Time.time + cooldownSeconds;
            Networking.SetOwner(Networking.LocalPlayer, drink);
            if (tray != null)
            {
                VRCObjectSync sync = (VRCObjectSync)drink.GetComponent(typeof(VRCObjectSync));
                if (sync != null) sync.TeleportTo(tray);
                else drink.transform.SetPositionAndRotation(tray.position, tray.rotation);
            }
            lastSlot = slot;
            if (vendSound != null) vendSound.Play();
            Say(name + "! -" + wallet._Format(price));
            EDXEvents.Send(listeners, vendEvent);
        }

        private void Denied(string why)
        {
            if (deniedSound != null) deniedSound.Play();
            Say(why);
        }

        private void Say(string s)
        {
            if (screen != null) screen.text = s;
        }
    }
}
