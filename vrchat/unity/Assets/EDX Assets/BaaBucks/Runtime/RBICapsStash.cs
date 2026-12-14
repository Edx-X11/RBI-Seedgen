// RBI BaaBucks, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// The caps stash: a tin that shows your BaaBucks as a pile of bottle caps (one cap per 'each' BaaBucks, up to the
// caps you give it) and the balance on its lid. Local to each player: everyone sees their own stash.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using RBI.Core;

namespace RBI.BaaBucks
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBICapsStash : UdonSharpBehaviour
    {
        public RBIWallet wallet;
        [Tooltip("The cap models in the tin, in the order they fill up.")]
        public GameObject[] caps;
        public int each = 5;
        public Text lid;

        private void Start()
        {
            _OnBalanceChanged();
        }

        /// Wallet listener: refreshes the pile and the lid.
        public void _OnBalanceChanged()
        {
            int balance = wallet != null ? wallet.balance : 0;
            int shown = BaaBucksRules.CapsShown(balance, each, caps == null ? 0 : caps.Length);
            for (int i = 0; caps != null && i < caps.Length; i++) if (caps[i] != null) caps[i].SetActive(i < shown);
            if (lid != null) lid.text = wallet != null ? wallet._Format(balance) : "";
        }
    }
}
