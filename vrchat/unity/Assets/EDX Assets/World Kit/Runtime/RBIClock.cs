// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// One clock script for both kinds (from the cozy world's CozyDigitalClock and CozyWallClock): digital text (12 or 24
// hour, blinking colon, date) and/or analogue hands. Shows each player's own local time, or a fixed time zone.
using System;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIClock : UdonSharpBehaviour
    {
        [Header("Digital")]
        public Text timeText;
        public Text amPmText;
        public Text dateText;
        public bool use24Hour = false;
        public bool showSeconds = false;
        public bool blinkColon = true;
        [Header("Analogue hands (rotate round 'axis')")]
        public Transform hourHand;
        public Transform minuteHand;
        public Transform secondHand;
        public bool smoothSeconds = true;
        public Vector3 axis = Vector3.forward;
        [Header("Time zone")]
        [Tooltip("Use each player's own time (on), or UTC plus the offset below (off).")]
        public bool localTime = true;
        public float utcOffsetHours = 0f;

        private void Start() { _Tick(); }

        public override void Interact() { use24Hour = !use24Hour; Show(); }

        public void _Tick()
        {
            Show();
            bool fast = secondHand != null && smoothSeconds;
            SendCustomEventDelayedSeconds(nameof(_Tick), fast ? 0.1f : 0.5f);
        }

        private void Show()
        {
            DateTime now = localTime ? DateTime.Now : DateTime.UtcNow.AddHours(utcOffsetHours);
            int hour = now.Hour;
            string suffix = "";
            if (!use24Hour) { suffix = hour >= 12 ? "PM" : "AM"; hour %= 12; if (hour == 0) hour = 12; }
            string sep = !blinkColon || now.Second % 2 == 0 ? ":" : " ";
            if (timeText != null)
            {
                string h = use24Hour ? (hour < 10 ? "0" : "") + hour : hour.ToString();
                string m = (now.Minute < 10 ? "0" : "") + now.Minute;
                timeText.text = h + sep + m + (showSeconds ? sep + (now.Second < 10 ? "0" : "") + now.Second : "");
            }
            if (amPmText != null) amPmText.text = use24Hour ? "24H" : suffix;
            if (dateText != null)
            {
                string[] days = { "SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT" };
                string[] months = { "JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC" };
                dateText.text = days[(int)now.DayOfWeek] + ", " + now.Day + " " + months[now.Month - 1];
            }
            float s = now.Second + (smoothSeconds ? now.Millisecond / 1000f : 0f);
            float mins = now.Minute + s / 60f;
            float hrs = now.Hour % 12 + mins / 60f;
            if (secondHand != null) secondHand.localRotation = Quaternion.AngleAxis(s * 6f, axis);
            if (minuteHand != null) minuteHand.localRotation = Quaternion.AngleAxis(mins * 6f, axis);
            if (hourHand != null) hourHand.localRotation = Quaternion.AngleAxis(hrs * 30f, axis);
        }
    }
}
