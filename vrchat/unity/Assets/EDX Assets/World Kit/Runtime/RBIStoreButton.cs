// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the RBIndustries board buttons in Maddie's cozy world (CozyRBIStoreButton).
// A button that opens VRChat's own menus for the clicking player: your group page, its store, a listing, or a product.
using UdonSharp;
using UnityEngine;
using VRC.Economy;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIStoreButton : UdonSharpBehaviour
    {
        public const int GroupPage = 0, GroupStore = 1, Listing = 2, ListingOrStore = 3;

        [Tooltip("0 group page (join), 1 group store, 2 a listing, 3 the listing if set, otherwise the group store")]
        [Range(0, 3)] public int action = GroupPage;
        [Tooltip("The FULL group ID from the group's page on vrchat.com (grp_…). Short codes don't work.")]
        public string groupId = "";
        [Tooltip("A listing ID (prod_…) from vrchat.com > Marketplace > Storefront.")]
        public string listingId = "";
        public string interactText = "Join the group";
        public GameObject pressGlow;

        private void Start()
        {
            InteractionText = interactText;
            if (!Valid()) Debug.LogWarning("[RBI Store Button] " + name + ": the group ID must start with grp_ and the listing ID with prod_.");
        }

        private bool Valid()
        {
            bool g = groupId != null && groupId.Trim().StartsWith("grp_");
            bool l = listingId != null && listingId.Trim().StartsWith("prod_");
            if (action == GroupPage || action == GroupStore) return g;
            if (action == Listing) return l;
            return l || g;
        }

        public override void Interact()
        {
            if (pressGlow != null) { pressGlow.SetActive(true); SendCustomEventDelayedSeconds(nameof(_GlowOff), 0.35f); }
            if (!Valid()) return;
            string g = groupId.Trim(), l = listingId != null ? listingId.Trim() : "";
            if (action == GroupPage) Store.OpenGroupPage(g);
            else if (action == GroupStore) Store.OpenGroupStorePage(g);
            else if (action == Listing || l.StartsWith("prod_")) Store.OpenListing(l);
            else Store.OpenGroupStorePage(g);
        }

        public void _GlowOff()
        {
            if (pressGlow != null) pressGlow.SetActive(false);
        }
    }
}
