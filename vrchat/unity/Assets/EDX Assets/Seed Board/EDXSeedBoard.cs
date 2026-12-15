// RBI Seed Board, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// A Minecraft seed board for VRChat worlds: the seed of the day (the same one seeds.etworks.xyz and its API
// give), phrase seeds, random seeds and any text typed on the VRChat keyboard, plus random UUIDs and short codes. "Share" puts the seed on every
// player's board, late joiners included. Make one with EDX Assets > Seed Board > Create Seed Board.
//
// For your own scripts:
//   board.shownSeed / board.shownLabel      what this player's board shows now
//   board.sharedSeed / board.sharedLabel    what was last shared with the room (sharedBy: who)
//   board._ShowSeed(seed, label)            show a seed on this player's board
//   Listeners get _OnSeedShown (this player) and _OnSeedShared (anyone shared; runs for everyone).
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;
using RBI.Core;

namespace RBI.Seeds
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class EDXSeedBoard : UdonSharpBehaviour
    {
        [Header("Text")]
        public Text dailyDateText;
        public Text dailySeedText;
        public Text resultLabelText;
        public Text resultSeedText;
        public Text resultNoteText;
        public Text sharedText;
        public InputField textInput;
        [Tooltip("Optional: a read-only box that holds the result, so desktop players can select and copy it.")]
        public InputField idField;

        [Header("Events")]
        [Tooltip("UdonBehaviours to tell when a seed is shown or shared.")]
        public UdonBehaviour[] listeners;
        public string seedShownEvent = "_OnSeedShown";
        public string seedSharedEvent = "_OnSeedShared";

        // Synced, and public so other scripts can read them. Hidden in the Inspector: they're set in play, not by hand.
        [UdonSynced] [HideInInspector] public long sharedSeed;
        [UdonSynced] [HideInInspector] public string sharedLabel = "";
        [UdonSynced] [HideInInspector] public string sharedBy = "";

        [System.NonSerialized] public long shownSeed;
        [System.NonSerialized] public string shownLabel = "";
        [System.NonSerialized] public bool hasShown;

        private string[] _adjectives;
        private string[] _nouns;
        private long _random;
        private int _dayOffset;
        private int _shownDay = -1;

        private void Start()
        {
            _adjectives = SeedWords.Adjectives();
            _nouns = SeedWords.Nouns();
            _random = ((long)Random.Range(int.MinValue, int.MaxValue) << 32) ^ (long)Random.Range(int.MinValue, int.MaxValue) ^ System.DateTime.UtcNow.Ticks;
            _ShowDay();
            _Today();
            ShowShared();
            SendCustomEventDelayedSeconds(nameof(_Tick), 30f);
        }

        /// Keeps "today" right when the UTC day changes while the world is open.
        public void _Tick()
        {
            if (_dayOffset == 0 && EDXDaily.TodayKeyUtc() != _shownDay) _Today();
            SendCustomEventDelayedSeconds(nameof(_Tick), 30f);
        }

        // ---------------------------------------------------------------- buttons

        public void _Today() { _dayOffset = 0; _ShowDay(); ShowDailyAsResult(); }
        public void _PreviousDay() { _dayOffset--; _ShowDay(); ShowDailyAsResult(); }
        public void _NextDay() { _dayOffset++; _ShowDay(); ShowDailyAsResult(); }

        public void _Phrase()
        {
            string phrase = SeedRules.Phrase(ref _random, _adjectives, _nouns);
            bool has;
            long seed = SeedRules.FromText(phrase, out has);
            _ShowSeed(seed, phrase);
            if (resultNoteText != null) resultNoteText.text = "Type \"" + phrase + "\" in Minecraft's seed box, or the number.";
        }

        public void _Random()
        {
            long seed = EDXRandom.Next(ref _random);
            _ShowSeed(seed, "A random seed");
            if (resultNoteText != null) resultNoteText.text = "Any whole number from -9223372036854775808 to 9223372036854775807 is a seed.";
        }

        /// A random UUID (version 4), for anything that needs an ID. Shown, not shared as a seed.
        public void _Uuid()
        {
            ShowId(EDXId.NewUuid(ref _random), "A random UUID (version 4)", "Made with E_DX Udon Core's EDXId. Select the text to copy it on desktop.");
        }

        /// A short code people can read out and type: Crockford base32, no O/0 or I/1 mix-ups.
        public void _Code()
        {
            ShowId(EDXId.ShortCode(ref _random, 8), "A short code", "Crockford base32: when typed back, o counts as 0 and i or l as 1.");
        }

        /// The text box's End Edit (Enter on the VRChat keyboard).
        public void _FromText()
        {
            if (textInput == null) return;
            string text = textInput.text;
            bool has;
            long seed = SeedRules.FromText(text, out has);
            if (!has)
            {
                if (resultNoteText != null) resultNoteText.text = "Empty: Minecraft would pick a random seed.";
                return;
            }
            string stripped = SeedRules.JavaStrip(text);
            _ShowSeed(seed, "\"" + Shorten(stripped, 40) + "\"");
            if (resultNoteText != null)
                resultNoteText.text = SeedRules.IsNumeric(text) ? "A whole number: Minecraft uses it as it is." : "Text: Minecraft turns it into this number (Java's String.hashCode).";
        }

        /// Shows this player's result on every board in the instance.
        public void _Share()
        {
            if (!hasShown) return;
            VRCPlayerApi me = Networking.LocalPlayer;
            if (me == null) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(me, gameObject);
            sharedSeed = shownSeed;
            sharedLabel = Shorten(shownLabel, 60);
            sharedBy = Shorten(me.displayName, 32);
            RequestSerialization();
            ShowShared();
            EDXEvents.Send(listeners, seedSharedEvent);
        }

        /// Shows the shared seed as this player's result too.
        public void _UseShared()
        {
            if (string.IsNullOrEmpty(sharedBy)) return;
            _ShowSeed(sharedSeed, sharedLabel);
            if (resultNoteText != null) resultNoteText.text = "Shared by " + sharedBy + ".";
        }

        public override void OnDeserialization()
        {
            ShowShared();
            if (!string.IsNullOrEmpty(sharedBy)) EDXEvents.Send(listeners, seedSharedEvent);
        }

        // ---------------------------------------------------------------- for other scripts

        /// Shows a seed on this player's board.
        public void _ShowSeed(long seed, string label)
        {
            shownSeed = seed;
            shownLabel = label == null ? "" : label;
            hasShown = true;
            if (resultLabelText != null) resultLabelText.text = shownLabel;
            if (resultSeedText != null) resultSeedText.text = SeedRules.Grouped(seed);   // easier to read out; the box below has it plain
            if (idField != null) idField.text = seed.ToString();   // seeds can be selected and copied too
            EDXEvents.Send(listeners, seedShownEvent);
        }

        private void ShowId(string id, string label, string note)
        {
            hasShown = false;   // an ID isn't a seed: Share stays for seeds
            if (resultLabelText != null) resultLabelText.text = label;
            if (resultSeedText != null) resultSeedText.text = id;
            if (resultNoteText != null) resultNoteText.text = note;
            if (idField != null) idField.text = id;
        }

        public long _DailySeed(int year, int month, int day)
        {
            return SeedRules.Daily(year, month, day);
        }

        // ---------------------------------------------------------------- drawing

        public void _ShowDay()
        {
            System.DateTime day = System.DateTime.UtcNow.Date.AddDays(_dayOffset);
            _shownDay = EDXDaily.DateKey(day.Year, day.Month, day.Day);
            long seed = SeedRules.Daily(day.Year, day.Month, day.Day);
            string when = _dayOffset == 0 ? "Today" : (_dayOffset == -1 ? "Yesterday" : (_dayOffset == 1 ? "Tomorrow" : DayName((int)day.DayOfWeek)));
            if (dailyDateText != null) dailyDateText.text = when + ", " + day.Day + " " + MonthName(day.Month) + " " + day.Year + " (UTC)";
            if (dailySeedText != null) dailySeedText.text = seed.ToString();
        }

        private void ShowDailyAsResult()
        {
            System.DateTime day = System.DateTime.UtcNow.Date.AddDays(_dayOffset);
            _ShowSeed(SeedRules.Daily(day.Year, day.Month, day.Day), "Seed of the day, " + EDXDaily.IsoDate(day.Year, day.Month, day.Day));
            if (resultNoteText != null) resultNoteText.text = "The same seed as seeds.etworks.xyz and its API. It changes at 00:00 UTC.";
        }

        private void ShowShared()
        {
            if (sharedText == null) return;
            sharedText.text = string.IsNullOrEmpty(sharedBy) ? "Nothing shared yet. Show a seed, then press Share."
                : sharedBy + " shared: " + sharedLabel + "  " + sharedSeed;
        }

        private static string Shorten(string s, int max)
        {
            if (s == null) return "";
            return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
        }

        private static string DayName(int d)
        {
            string[] names = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
            return names[Mathf.Clamp(d, 0, 6)];
        }

        private static string MonthName(int m)
        {
            string[] names = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
            return names[Mathf.Clamp(m, 1, 12) - 1];
        }
    }
}
