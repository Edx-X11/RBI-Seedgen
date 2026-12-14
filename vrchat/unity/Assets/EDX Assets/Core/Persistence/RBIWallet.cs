// E_DX Udon Core, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// RBI Wallet: a per-player money balance kept in VRChat PlayerData, shared by every script in the world that uses the same
// key. Out of the box it's BaaBucks under "baabucks_balance", the same key Maddie's cozy world gacha uses, so drinks, shops
// and the gacha all spend from one balance.
//
// Sharing safely: the wallet never trusts a number it held earlier. Every add and spend reads the saved balance first, then
// writes the result straight away (the same rule the gacha follows), and OnPlayerDataUpdated refreshes the shown balance
// when another script changes it.
//
// It's a fun counter for cosmetic things, not a secure economy: each player's balance lives in their own PlayerData.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;
using VRC.Udon;

namespace RBI.Core
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIWallet : UdonSharpBehaviour
    {
        [Header("Currency")]
        [Tooltip("PlayerData key for the balance. Keep \"baabucks_balance\" to share with the cozy world gacha.")]
        public string balanceKey = "baabucks_balance";
        public string currencyName = "BaaBucks";
        public string singularName = "BaaBuck";
        [Tooltip("Coins a first-time player starts with. 0 leaves new players to whatever else grants the starter (like the gacha's).")]
        public int starterGrant = 0;
        [Tooltip("PlayerData key that marks the starter as given (only used when the starter grant is above 0).")]
        public string starterKey = "rbi_wallet_starter";
        [Tooltip("The most one player can hold.")]
        public int maximum = 999999;

        [Header("Shown on")]
        public Text balanceText;
        public string format = "{0} {1}";

        [Header("Events")]
        public UdonBehaviour[] listeners;
        public string changedEvent = "_OnBalanceChanged";

        [System.NonSerialized] public bool ready;
        [System.NonSerialized] public int balance;
        [System.NonSerialized] public int lastChange;

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player) || !player.isLocal) return;
            if (starterGrant > 0)
            {
                bool given;
                if (!PlayerData.TryGetBool(player, starterKey, out given) || !given)
                {
                    PlayerData.SetInt(balanceKey, Read() + starterGrant);
                    PlayerData.SetBool(starterKey, true);
                }
            }
            ready = true;
            Refresh();
        }

        public override void OnPlayerDataUpdated(VRCPlayerApi player, PlayerData.Info[] infos)
        {
            if (!ready || !Utilities.IsValid(player) || !player.isLocal) return;
            Refresh();
        }

        /// The saved balance right now (0 before PlayerData has loaded).
        public int _Balance()
        {
            return ready ? Read() : 0;
        }

        /// Adds coins (a negative amount takes them, never below 0). Returns false if PlayerData hasn't loaded yet.
        public bool _Add(int amount)
        {
            if (!ready) return false;
            int before = Read();
            int after = Mathf.Clamp(before + amount, 0, maximum);
            PlayerData.SetInt(balanceKey, after);
            lastChange = after - before;
            Refresh();
            return true;
        }

        /// Spends coins if the player has enough. Returns true when paid.
        public bool _Spend(int amount)
        {
            if (!ready || amount < 0) return false;
            int before = Read();
            if (before < amount) return false;
            PlayerData.SetInt(balanceKey, before - amount);
            lastChange = -amount;
            Refresh();
            return true;
        }

        public bool _CanAfford(int amount)
        {
            return ready && Read() >= amount;
        }

        /// "1 BaaBuck", "5 BaaBucks".
        public string _Format(int amount)
        {
            return string.Format(format, amount, amount == 1 ? singularName : currencyName);
        }

        private int Read()
        {
            int v;
            if (!PlayerData.TryGetInt(Networking.LocalPlayer, balanceKey, out v)) v = 0;
            return v;
        }

        private void Refresh()
        {
            int now = Read();
            bool changed = now != balance;
            balance = now;
            if (balanceText != null) balanceText.text = _Format(now);
            if (changed) EDXEvents.Send(listeners, changedEvent);
        }
    }
}
