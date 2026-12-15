// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the guestbook and instance log in Maddie's cozy world (CozyInstanceBoard).
//
// A guestbook and live instance log:
//   • The log shows joins, leaves, signatures and VRC+ gifts, newest first. Each line carries the real time it happened, and
//     every player sees it in their own time zone. Synced, so late joiners see the history; one line per event (the
//     object's owner writes joins and leaves, the signer writes their own signature).
//   • Signing is remembered per player (PlayerData): how many times you've signed, how many visits, and your first visit.
//   • The header shows who's here, the instance master and how long you've stayed.
//   • When someone gifts VRC+ in the world, everyone sees a thank-you banner and the gifter gets a BaaBucks bonus.
//   • Any number of display-only copies of the board (linked texts and buttons).
using System;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;
using RBI.Core;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBIGuestbook : UdonSharpBehaviour
    {
        [Header("Guestbook")]
        public string worldName = "the world";
        [Tooltip("Used in the saved keys, so two guestbooks in one world keep separate signatures.")]
        public string bookId = "guestbook";
        public int maxLines = 14;
        public bool logJoinsAndLeaves = true;

        [Header("Board")]
        public Text headerText;
        public Text logText;
        public Text personalText;
        public Button signButton;
        public Text signLabel;

        [Header("Linked copies (display only)")]
        public Text[] linkedHeaders;
        public Text[] linkedLogs;
        public Text[] linkedPersonal;
        public Button[] linkedButtons;
        public Text[] linkedSignLabels;

        [Header("VRC+ gifts")]
        public GameObject giftBanner;
        public Text giftBannerText;
        public RBIWallet wallet;
        public int giftBonusBaaBucks = 10;

        [UdonSynced] [HideInInspector] public string log = "";   // synced: lines "minutes|kind|name|number", newest first

        [System.NonSerialized] public int visits;
        [System.NonSerialized] public int timesSigned;
        [System.NonSerialized] public bool signedHere;

        private bool _restored;
        private int _firstDay;
        private float _arrived;

        private void Start()
        {
            _arrived = Time.time;
            Refresh();
            SendCustomEventDelayedSeconds(nameof(_Tick), 5f);
        }

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player) || !player.isLocal) return;
            _restored = true;
            string k = "rbi_" + bookId;
            if (!PlayerData.TryGetInt(player, k + "_visits", out visits)) visits = 0;
            if (!PlayerData.TryGetInt(player, k + "_signed", out timesSigned)) timesSigned = 0;
            if (!PlayerData.TryGetInt(player, k + "_first", out _firstDay)) _firstDay = 0;
            visits++;
            PlayerData.SetInt(k + "_visits", visits);
            if (_firstDay == 0)
            {
                DateTime now = DateTime.UtcNow;
                _firstDay = now.Year * 10000 + now.Month * 100 + now.Day;
                PlayerData.SetInt(k + "_first", _firstDay);
            }
            Refresh();
        }

        public void _Tick()
        {
            Header();
            SendCustomEventDelayedSeconds(nameof(_Tick), 5f);
        }

        // ---------------------------------------------------------------- log

        public override void OnPlayerJoined(VRCPlayerApi player)
        {
            if (logJoinsAndLeaves && Utilities.IsValid(player) && Networking.IsOwner(gameObject) && !player.isLocal) Append("J", player.displayName, 0);
            Header();
        }

        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            // the master writes leaves: the owner may be the one leaving
            if (logJoinsAndLeaves && Utilities.IsValid(player) && Networking.IsMaster) Append("L", player.displayName, 0);
            Header();
        }

        /// Signs the guestbook (once per visit).
        public void _Sign()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            if (signedHere || !Utilities.IsValid(me)) return;
            signedHere = true;
            timesSigned++;
            if (_restored) PlayerData.SetInt("rbi_" + bookId + "_signed", timesSigned);
            Append("S", me.displayName, timesSigned);
            Refresh();
        }

        /// Wipes this instance's book for everyone. Only the instance owner (or the master, in group and public instances
        /// with no owner here) can: wire a button to it for a keepers' corner. The book holds display names only, no typed text.
        public void _ClearBook()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            if (!Utilities.IsValid(me) || !(me.isInstanceOwner || me.isMaster)) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(me, gameObject);
            log = "";
            RequestSerialization();
            Refresh();
        }

        public override void OnVRCPlusMassGift(VRCPlayerApi gifter, int numGifts)
        {
            string giver = Utilities.IsValid(gifter) ? gifter.displayName : "Someone";
            if (Networking.IsMaster) Append("G", giver, numGifts);
            if (giftBanner != null)
            {
                if (giftBannerText != null) giftBannerText.text = "Thank you, " + giver + "!\nVRC+ gifted to " + numGifts + (numGifts == 1 ? " friend" : " friends") + " in " + worldName;
                giftBanner.SetActive(true);
                SendCustomEventDelayedSeconds(nameof(_HideGift), 8f);
            }
            if (Utilities.IsValid(gifter) && gifter.isLocal && wallet != null && giftBonusBaaBucks > 0) wallet._Add(giftBonusBaaBucks);
        }

        public void _HideGift()
        {
            if (giftBanner != null) giftBanner.SetActive(false);
        }

        private void Append(string kind, string who, int number)
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            if (!Utilities.IsValid(me)) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(me, gameObject);
            int minutes = (int)(DateTime.UtcNow - Epoch()).TotalMinutes;
            string clean = who == null ? "Someone" : who.Replace("|", "/").Replace("\n", " ");
            string line = minutes + "|" + kind + "|" + clean + "|" + number;
            string[] old = string.IsNullOrEmpty(log) ? new string[0] : log.Split('\n');
            string next = line;
            for (int i = 0; i < old.Length && i < maxLines - 1; i++) next += "\n" + old[i];
            log = next;
            RequestSerialization();
            Refresh();
        }

        public override void OnDeserialization()
        {
            Refresh();
        }

        // ---------------------------------------------------------------- display

        private string Pretty(string raw)
        {
            string[] p = raw.Split('|');
            if (p.Length < 4) return raw;
            int minutes, n;
            if (!int.TryParse(p[0], out minutes)) minutes = 0;
            if (!int.TryParse(p[3], out n)) n = 0;
            string time = Epoch().AddMinutes(minutes).ToLocalTime().ToString("HH:mm");
            string who = p[2];
            if (p[1] == "J") return time + "  + " + who + " arrived";
            if (p[1] == "L") return time + "  - " + who + " left";
            if (p[1] == "S") return time + "  * " + who + " signed the guestbook" + (n > 1 ? " (" + n + " times now)" : "");
            if (p[1] == "G") return time + "  <3 " + who + " gifted VRC+ to " + n + (n == 1 ? " player" : " players");
            return time + "  " + who;
        }

        private void Refresh()
        {
            string body;
            if (string.IsNullOrEmpty(log)) body = "Waiting for visitors...";
            else
            {
                string[] lines = log.Split('\n');
                body = "";
                for (int i = 0; i < lines.Length; i++) body += (i > 0 ? "\n" : "") + Pretty(lines[i]);
            }
            Set(logText, linkedLogs, body);

            string mine = !_restored ? "" : "Visit #" + visits + (_firstDay > 0 ? "  |  first came " + Day(_firstDay) : "") + (timesSigned > 0 ? "  |  signed " + timesSigned + (timesSigned == 1 ? " time" : " times") : "");
            Set(personalText, linkedPersonal, mine);

            string label = signedHere ? "Signed. Thank you!" : (timesSigned > 0 ? "Sign again" : "Sign the guestbook");
            Set(signLabel, linkedSignLabels, label);
            if (signButton != null) signButton.interactable = !signedHere;
            for (int i = 0; linkedButtons != null && i < linkedButtons.Length; i++) if (linkedButtons[i] != null) linkedButtons[i].interactable = !signedHere;
            Header();
        }

        private DateTime Epoch()
        {
            return new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        }

        private string Day(int key)
        {
            string[] months = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
            int m = key / 100 % 100;
            return (key % 100) + " " + (m >= 1 && m <= 12 ? months[m - 1] : "?") + " " + (key / 10000);
        }

        private void Header()
        {
            int count = Mathf.Max(1, VRCPlayerApi.GetPlayerCount());
            string master = "";
            VRCPlayerApi[] ps = VRCPlayerApi.GetPlayers(new VRCPlayerApi[count]);
            for (int i = 0; i < ps.Length; i++) if (Utilities.IsValid(ps[i]) && ps[i].isMaster) { master = ps[i].displayName; break; }
            int mins = Mathf.FloorToInt((Time.time - _arrived) / 60f);
            string s = count + (count == 1 ? " visitor" : " visitors") + " here" + (master.Length > 0 ? "  |  master: " + master : "") + "  |  you've stayed " + (mins < 60 ? mins + "m" : (mins / 60) + "h " + (mins % 60) + "m");
            Set(headerText, linkedHeaders, s);
        }

        private void Set(Text main, Text[] linked, string s)
        {
            if (main != null) main.text = s;
            for (int i = 0; linked != null && i < linked.Length; i++) if (linked[i] != null) linked[i].text = s;
        }
    }
}
