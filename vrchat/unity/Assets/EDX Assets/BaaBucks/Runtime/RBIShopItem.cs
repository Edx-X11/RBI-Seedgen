// RBI BaaBucks, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Something to buy with BaaBucks. Click it (or a button calling _Buy) to pay 'price' and then:
//   unlock:  turn on 'unlocks' for this player (a hat rack, a secret room's door, a colour), saved so it stays bought.
//   repeat:  send '_OnBought' to listeners each time (spawn a snack, play a show), no saving.
// Unlocks are per player and local: other players see their own unlocks. Use 'everyoneSees' objects for shared things
// your own script syncs.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;
using VRC.Udon;
using RBI.Core;

namespace RBI.BaaBucks
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIShopItem : UdonSharpBehaviour
    {
        public RBIWallet wallet;
        public string itemName = "Something nice";
        public int price = 10;
        [Tooltip("Bought once and kept (saved), rather than bought again each time.")]
        public bool unlock = true;
        [Tooltip("PlayerData key for the unlock, e.g. 'shop_red_scarf'. Must be different for every item.")]
        public string saveKey = "rbi_shop_item";
        public GameObject[] unlocks;
        public GameObject[] hideWhenOwned;

        [Header("Shown on")]
        public Text label;

        [Header("Events")]
        public UdonBehaviour[] listeners;
        public string boughtEvent = "_OnBought";

        [System.NonSerialized] public bool owned;

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player) || !player.isLocal) return;
            bool has;
            owned = unlock && PlayerData.TryGetBool(player, saveKey, out has) && has;
            Show();
        }

        public override void Interact()
        {
            _Buy();
        }

        public void _Buy()
        {
            if (wallet == null) return;
            if (unlock && owned) return;
            if (!wallet._Spend(price))
            {
                if (label != null) label.text = itemName + "\nneeds " + wallet._Format(price);
                return;
            }
            if (unlock)
            {
                owned = true;
                PlayerData.SetBool(saveKey, true);
            }
            Show();
            EDXEvents.Send(listeners, boughtEvent);
        }

        private void Show()
        {
            for (int i = 0; unlocks != null && i < unlocks.Length; i++) if (unlocks[i] != null) unlocks[i].SetActive(owned || !unlock);
            for (int i = 0; hideWhenOwned != null && i < hideWhenOwned.Length; i++) if (hideWhenOwned[i] != null) hideWhenOwned[i].SetActive(!owned);
            if (label != null) label.text = unlock && owned ? itemName + "\nyours" : itemName + "\n" + (wallet != null ? wallet._Format(price) : price.ToString());
            if (unlock) DisableInteractive = owned;
        }
    }
}
