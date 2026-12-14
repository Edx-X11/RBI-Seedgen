// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the RBIndustries company board in Maddie's cozy world (CozyRBICompanyBoard).
//
// A live supporters board for a VRChat group product (shareholders, members, patrons): every owner's name, paged when
// they don't fit, plus "on site" lamps for the founders (or anyone you list) while they're in the instance.
//   • Store.ListProductOwners on load and every few minutes (needs "Owner Names in Udon" ON for the product on vrchat.com).
//   • A new buyer appears at once, with a chime and a glow. An expired purchase re-fetches the list.
//   • Names typed in 'pinnedNames' always show first, merged with the live list without duplicates.
// Fully local: every client asks VRChat itself. Keep this the only UdonBehaviour on its object.
using TMPro;
using UdonSharp;
using UnityEngine;
using VRC.Economy;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common.Interfaces;
using RBI.Core;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIShareholderBoard : UdonSharpBehaviour
    {
        [Header("Product")]
        [Tooltip("The Udon product whose owners are listed (e.g. the one in your Shareholder subscription).")]
        public UdonProduct product;
        [Tooltip("Names always shown first (founders, friends), merged with the live list.")]
        public string[] pinnedNames = new string[0];
        public float refreshMinutes = 4f;

        [Header("Board")]
        public TextMeshPro[] columns;
        public int namesPerColumn = 10;
        public float pageSeconds = 12f;
        public TextMeshPro countLabel;
        public string countFormat = "{0} shareholders";
        public TextMeshPro emptyLabel;
        public TextMeshPro pageLabel;

        [Header("New supporter")]
        public AudioSource chime;
        public GameObject glow;
        public float glowSeconds = 2.5f;
        public TextMeshPro welcomeLine;

        [Header("On site (display names must match exactly)")]
        public string[] onSiteNames = new string[0];
        [Tooltip("Shown while the matching name is in the instance (same order as the names).")]
        public GameObject[] onSiteLamps = new GameObject[0];

        [Header("Events")]
        public UdonBehaviour[] listeners;
        public string newSupporterEvent = "_OnNewSupporter";

        [System.NonSerialized] public int shownCount;
        [System.NonSerialized] public string lastSupporter = "";

        private string[] _live = new string[0];
        private string[] _merged = new string[0];
        private int _page;
        private bool _paging;
        private int _leavingId = -1;

        private void Start()
        {
            Rebuild();
            _CheckOnSite();
            _RefreshOwners();
        }

        public void _RefreshOwners()
        {
            if (product != null) Store.ListProductOwners((IUdonEventReceiver)this, product);
            SendCustomEventDelayedSeconds(nameof(_RefreshOwners), Mathf.Max(60f, refreshMinutes * 60f));
        }

        public override void OnListProductOwners(IProduct p, string[] owners)
        {
            if (!Ours(p)) return;
            _live = owners != null ? owners : new string[0];
            Rebuild();
        }

        public override void OnPurchaseConfirmedMultiple(IProduct p, VRCPlayerApi player, bool purchasedNow, int quantity)
        {
            if (!Ours(p) || !Utilities.IsValid(player)) return;
            AddLive(player.displayName);
            Rebuild();
            if (!purchasedNow) return;
            lastSupporter = player.displayName;
            if (chime != null) chime.Play();
            if (glow != null) { glow.SetActive(true); SendCustomEventDelayedSeconds(nameof(_GlowOff), glowSeconds); }
            if (welcomeLine != null) { welcomeLine.text = "Welcome aboard, " + player.displayName + "!"; welcomeLine.gameObject.SetActive(true); SendCustomEventDelayedSeconds(nameof(_WelcomeOff), 8f); }
            EDXEvents.Send(listeners, newSupporterEvent);
        }

        public override void OnPurchaseExpired(IProduct p, VRCPlayerApi player)
        {
            if (Ours(p) && product != null) Store.ListProductOwners((IUdonEventReceiver)this, product);
        }

        public void _GlowOff() { if (glow != null) glow.SetActive(false); }
        public void _WelcomeOff() { if (welcomeLine != null) welcomeLine.gameObject.SetActive(false); }

        private bool Ours(IProduct p)
        {
            return p != null && product != null && p.ID == product.ID;
        }

        private void AddLive(string n)
        {
            if (string.IsNullOrEmpty(n)) return;
            for (int i = 0; i < _live.Length; i++) if (_live[i] == n) return;
            string[] a = new string[_live.Length + 1];
            for (int i = 0; i < _live.Length; i++) a[i] = _live[i];
            a[_live.Length] = n;
            _live = a;
        }

        private void Rebuild()
        {
            int total = (pinnedNames != null ? pinnedNames.Length : 0) + _live.Length;
            string[] tmp = new string[total];
            int c = 0;
            if (pinnedNames != null) for (int i = 0; i < pinnedNames.Length; i++) c = Put(tmp, c, pinnedNames[i]);
            for (int i = 0; i < _live.Length; i++) c = Put(tmp, c, _live[i]);
            _merged = new string[c];
            for (int i = 0; i < c; i++) _merged[i] = tmp[i];
            shownCount = c;
            if (countLabel != null) countLabel.text = string.Format(countFormat, c);
            int pages = Pages();
            if (_page >= pages) _page = 0;
            Show();
            if (pages > 1 && !_paging) { _paging = true; SendCustomEventDelayedSeconds(nameof(_NextPage), pageSeconds); }
        }

        private int Put(string[] a, int count, string n)
        {
            if (n == null) return count;
            string s = n.Trim();
            if (s.Length == 0) return count;
            for (int i = 0; i < count; i++) if (a[i] == s) return count;
            a[count] = s;
            return count + 1;
        }

        private int PerPage() { return Mathf.Max(1, (columns != null ? columns.Length : 0) * namesPerColumn); }
        private int Pages() { return (_merged.Length + PerPage() - 1) / PerPage(); }

        public void _NextPage()
        {
            int pages = Pages();
            if (pages <= 1) { _paging = false; _page = 0; Show(); return; }
            _page = (_page + 1) % pages;
            Show();
            SendCustomEventDelayedSeconds(nameof(_NextPage), pageSeconds);
        }

        private void Show()
        {
            if (columns == null) return;
            int start = _page * PerPage(), pages = Pages();
            for (int col = 0; col < columns.Length; col++)
            {
                if (columns[col] == null) continue;
                string s = "";
                for (int r = 0; r < namesPerColumn; r++)
                {
                    int i = start + col * namesPerColumn + r;
                    if (i >= _merged.Length) break;
                    s += (r > 0 ? "\n" : "") + _merged[i];
                }
                columns[col].text = s;
            }
            if (emptyLabel != null) emptyLabel.gameObject.SetActive(_merged.Length == 0);
            if (pageLabel != null) { pageLabel.gameObject.SetActive(pages > 1); if (pages > 1) pageLabel.text = (_page + 1) + " / " + pages; }
        }

        public override void OnPlayerJoined(VRCPlayerApi player) { _CheckOnSite(); }

        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            _leavingId = Utilities.IsValid(player) ? player.playerId : -1;
            _CheckOnSite();
            _leavingId = -1;
        }

        public void _CheckOnSite()
        {
            if (onSiteNames == null || onSiteLamps == null) return;
            bool[] here = new bool[onSiteNames.Length];
            int n = VRCPlayerApi.GetPlayerCount();
            if (n > 0)
            {
                VRCPlayerApi[] ps = VRCPlayerApi.GetPlayers(new VRCPlayerApi[n]);
                for (int i = 0; i < ps.Length; i++)
                {
                    if (!Utilities.IsValid(ps[i]) || ps[i].playerId == _leavingId) continue;
                    for (int k = 0; k < onSiteNames.Length; k++) if (ps[i].displayName == onSiteNames[k]) here[k] = true;
                }
            }
            for (int k = 0; k < onSiteLamps.Length && k < here.Length; k++) if (onSiteLamps[k] != null) onSiteLamps[k].SetActive(here[k]);
        }
    }
}
