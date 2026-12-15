// RBI Atmos: ticker, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// A scrolling news strip (shop front, station board, bedroom LED sign). Lines can show {weather}, {time}, {date} and
// {players}, filled in live. A headline typed by a keeper goes first, for everyone, and the broker can remember it.
// Pair with RBI/Atmos/LED Text for a dot-matrix look.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using RBI.Core;

namespace RBI.Atmos
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBITicker : RBIPersistentItem
    {
        [TextArea] public string[] lines = { "{time}  ·  {weather}", "Welcome in  ·  {players} here tonight" };
        public string separator = "     •     ";
        public Text strip;
        [Tooltip("The masked area the strip scrolls across.")]
        public RectTransform view;
        public float speed = 80f;
        public RBIWeather weather;
        public RBIDaylight daylight;

        [Header("Headline")]
        public InputField headlineInput;
        [Tooltip("Only keepers (broker) or the instance owner can set the headline.")]
        public bool keepersOnly = true;
        public int maxLength = 120;

        [UdonSynced] [HideInInspector] public string headline = "";
        private string[] _filled;
        private float _rebuild;
        private float _width;

        private void Start()
        {
            _JoinBroker();
            _filled = new string[lines.Length + 1];
            Build();
        }

        private bool MayPost()
        {
            if (!keepersOnly) return true;
            if (broker != null) return broker._IsKeeper();
            return Networking.IsInstanceOwner;
        }

        public void _PostHeadline()
        {
            if (headlineInput == null || !MayPost()) return;
            string t = headlineInput.text;
            if (t == null) t = "";
            if (t.Length > maxLength) t = t.Substring(0, maxLength);
            SetHeadline(t);
            headlineInput.text = "";
        }

        public void _ClearHeadline() { if (MayPost()) SetHeadline(""); }

        private void SetHeadline(string t)
        {
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            headline = t;
            RequestSerialization();
            Build();
        }

        public override void OnDeserialization() { Build(); }

        private void Build()
        {
            if (strip == null) return;
            System.DateTime now = System.DateTime.Now;
            int hour = now.Hour, minute = now.Minute;
            if (daylight != null && daylight.mode != DaylightRules.RealTime)
            {
                float h = daylight._Hour();
                hour = Mathf.FloorToInt(h) % 24; minute = Mathf.FloorToInt((h - Mathf.Floor(h)) * 60f);
            }
            string w = weather != null ? weather._Name() : "";
            string date = FeedRules.Date((int)now.DayOfWeek, now.Day, now.Month);
            int players = VRCPlayerApi.GetPlayerCount();
            if (_filled == null || _filled.Length != lines.Length + 1) _filled = new string[lines.Length + 1];
            _filled[0] = headline;
            for (int i = 0; i < lines.Length; i++) _filled[i + 1] = FeedRules.Fill(lines[i], w, hour, minute, players, date);
            strip.text = FeedRules.Join(_filled, _filled.Length, separator);
            _width = strip.preferredWidth;
            RectTransform rt = strip.rectTransform;
            rt.sizeDelta = new Vector2(_width, rt.sizeDelta.y);
        }

        private void Update()
        {
            _rebuild -= Time.deltaTime;
            if (_rebuild <= 0f) { _rebuild = 20f; Build(); }   // keeps {time} and {players} fresh
            if (strip == null || view == null) return;
            float x = FeedRules.Scroll(Time.time, speed, view.rect.width, _width);
            RectTransform rt = strip.rectTransform;
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        }

        public override string _Capture() { return headline; }
        public override void _Restore(string value) { SetHeadline(value == null ? "" : value); }
    }
}
