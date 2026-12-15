// RBI BaaBucks, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Ways to earn BaaBucks, all optional:
//   Daily visit: once a day (UTC), a bonus that grows with a streak of days in a row (base + step per day, up to a cap).
//   Hanging out: +N every few minutes in the world. Off by default: the cozy world's gacha already gives +1 every 15
//                minutes, so turn this on only in worlds without that.
// Everything is saved in the player's PlayerData, so a streak carries over between visits to this world.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;
using RBI.Core;

namespace RBI.BaaBucks
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIBaaEarner : UdonSharpBehaviour
    {
        public RBIWallet wallet;

        [Header("Daily visit")]
        public bool dailyBonus = true;
        public int dailyBase = 3;
        public int dailyStep = 1;
        [Tooltip("The streak stops growing the bonus after this many days.")]
        public int dailyCapDays = 7;
        public string lastDayKey = "rbi_baa_daily_last";
        public string streakKey = "rbi_baa_daily_streak";

        [Header("Hanging out")]
        public bool playtimeReward = false;
        public int playtimeAmount = 1;
        public float playtimeSeconds = 900f;

        [Header("Shown on")]
        public Text messageText;
        public Text streakText;

        [System.NonSerialized] public int streak;
        private bool _ready;

        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player) || !player.isLocal || _ready) return;
            _ready = true;
            // the wallet may restore after us: wait a moment so it's ready
            SendCustomEventDelayedSeconds(nameof(_Daily), 1f);
            if (playtimeReward) { SendCustomEventDelayedSeconds(nameof(_Playtime), playtimeSeconds); _watching = true; SendCustomEventDelayedSeconds(nameof(_Watch), 2f); }
        }

        public void _Daily()
        {
            if (wallet == null) { Debug.LogWarning("[RBI BaaBucks] The earner has no Wallet set, so there's no daily bonus. Set Wallet in its Inspector."); return; }
            if (!wallet.ready)
            {
                if (++_waits > 60) { Debug.LogWarning("[RBI BaaBucks] The wallet never got ready; no daily bonus this visit."); return; }
                SendCustomEventDelayedSeconds(nameof(_Daily), 1f);
                return;
            }
            System.DateTime now = System.DateTime.UtcNow;
            int today = EDXDaily.DateKey(now.Year, now.Month, now.Day);
            int last, saved;
            if (!PlayerData.TryGetInt(Networking.LocalPlayer, lastDayKey, out last)) last = 0;
            if (!PlayerData.TryGetInt(Networking.LocalPlayer, streakKey, out saved)) saved = 0;
            streak = BaaBucksRules.NextStreak(last, saved, today);
            if (dailyBonus && BaaBucksRules.BonusDue(last, today))
            {
                int bonus = BaaBucksRules.DailyBonus(streak, dailyBase, dailyStep, dailyCapDays);
                wallet._Add(bonus);
                PlayerData.SetInt(lastDayKey, today);
                PlayerData.SetInt(streakKey, streak);
                Say("Daily visit: +" + wallet._Format(bonus) + (streak > 1 ? " (" + streak + " days in a row)" : ""));
            }
            if (streakText != null) streakText.text = streak == 1 ? "1 day streak" : streak + " day streak";
        }

        public void _Playtime()
        {
            if (!playtimeReward || wallet == null) return;
            // Only pays if you've been around: moved or looked about since last time (not standing AFK).
            if (_active && wallet._Add(playtimeAmount)) Say("+" + wallet._Format(playtimeAmount) + " for hanging out");
            _active = false;
            if (!_watching) { _watching = true; SendCustomEventDelayedSeconds(nameof(_Watch), 2f); }
            SendCustomEventDelayedSeconds(nameof(_Playtime), playtimeSeconds);
        }

        private int _waits;
        private bool _active, _watching, _primed;
        private Vector3 _lastPos;
        private Quaternion _lastLook;

        /// Every 2 s while the playtime reward is waiting: has the player moved or looked around? (Not Update(): it
        /// stops once they have, until the next reward.)
        public void _Watch()
        {
            _watching = false;
            if (_active || !playtimeReward) return;
            VRCPlayerApi me = Networking.LocalPlayer;
            if (Utilities.IsValid(me))
            {
                Vector3 pos = me.GetPosition();
                Quaternion look = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).rotation;
                if (_primed && (Vector3.Distance(pos, _lastPos) > 0.5f || Quaternion.Angle(look, _lastLook) > 15f)) _active = true;
                _primed = true;
                _lastPos = pos;
                _lastLook = look;
            }
            if (!_active) { _watching = true; SendCustomEventDelayedSeconds(nameof(_Watch), 2f); }
        }

        private void Say(string s)
        {
            if (messageText != null) messageText.text = s;
        }
    }
}
