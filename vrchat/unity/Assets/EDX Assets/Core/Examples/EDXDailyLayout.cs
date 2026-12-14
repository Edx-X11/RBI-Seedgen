// E_DX Udon Core example, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// A daily layout with no networking. Put this on an empty GameObject, list some "spots" (empty Transforms
// where things may go) and some "items". Each day, by the UTC date, the items move to a seeded choice of
// spots and the rest of the spots' children are left alone. Every player in every instance sees the same
// layout, and it changes for everyone at 00:00 UTC.
//
// Use it as it is (daily treasure spots, a rotating gallery, a daily obstacle course) or copy it as a start.
using UdonSharp;
using UnityEngine;
using VRC.Udon;

namespace RBI.Core
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class EDXDailyLayout : UdonSharpBehaviour
    {
        [Tooltip("Your own name for this layout. Two layouts with the same topic pick the same way, so make it yours, e.g. 'my-world:treasure'.")]
        public string topic = "my-world:layout";

        [Tooltip("Where items may be placed. Needs at least as many spots as items.")]
        public Transform[] spots;

        [Tooltip("The things to place. Each goes to a different spot.")]
        public Transform[] items;

        [Tooltip("Turn items randomly around their up axis too.")]
        public bool randomTurn = true;

        [Tooltip("Optional: told when the layout changes, with the event below.")]
        public UdonBehaviour[] listeners;
        public string layoutChangedEvent = "_OnDailyLayout";

        [System.NonSerialized] public int dayKey;   // the UTC day the current layout is for, as yyyymmdd

        private void Start()
        {
            _Apply();
            SendCustomEventDelayedSeconds(nameof(_Check), 60f);
        }

        /// Checks once a minute whether the UTC day has changed.
        public void _Check()
        {
            if (EDXDaily.TodayKeyUtc() != dayKey) _Apply();
            SendCustomEventDelayedSeconds(nameof(_Check), 60f);
        }

        /// Places the items for today. Safe to call again.
        public void _Apply()
        {
            dayKey = EDXDaily.TodayKeyUtc();
            if (spots == null || items == null || spots.Length == 0) return;
            long state = EDXDaily.SeedForKey(topic, dayKey);
            int[] order = EDXRandom.Order(ref state, spots.Length);
            int count = Mathf.Min(items.Length, spots.Length);
            for (int i = 0; i < count; i++)
            {
                Transform item = items[i];
                Transform spot = spots[order[i]];
                if (item == null || spot == null) continue;
                Quaternion turn = randomTurn ? Quaternion.Euler(0f, EDXRandom.RangeFloat(ref state, 0f, 360f), 0f) : Quaternion.identity;
                item.SetPositionAndRotation(spot.position, spot.rotation * turn);
            }
            EDXEvents.Send(listeners, layoutChangedEvent);
        }
    }
}
