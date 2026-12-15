// RBI Weathered, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Ages the whole world at once: every Weathered material set to "Follow the world" moves older or newer together.
// Three ways to drive it:
//   Buttons      _Older / _Newer / _Reset (and a UI Slider calling _OnSlider), synced for everyone
//   Time-lapse   the world ages slowly on its own while the instance runs, the same for everyone (server time)
//   Fixed        just set Start Age and leave it
// The broker (optional) remembers where the world was left.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using RBI.Core;

namespace RBI.Weathered
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBIAgeController : RBIPersistentItem
    {
        [Tooltip("The age every following material shows, 0 new to 1 derelict.")]
        [Range(0, 1)] public float startAge = 0.45f;
        [Tooltip("Age most materials are set to; the controller shifts them by (world age - this).")]
        [Range(0, 1)] public float materialAge = 0.45f;
        public float stepSize = 0.1f;
        [Tooltip("Only the instance owner / keepers can change it (uses the broker's keeper rule when a broker is set).")]
        public bool keepersOnly = false;

        [Header("Time-lapse")]
        public bool timeLapse = false;
        [Tooltip("How far the world ages per real hour.")]
        public float perHour = 0.1f;
        public bool loop = false;

        [Header("Show it")]
        public Slider slider;
        public Text label;

        // The chosen age, set by whoever pressed a button last. Hidden: it's a play-time value.
        [UdonSynced] [HideInInspector] public float age = -1f;
        private int _idShift;
        private bool _ready;
        private bool _settingSlider;

        private void Start()
        {
            _JoinBroker();
            _idShift = VRCShader.PropertyToID("_Udon_RBIAgeShift");
            if (age < 0f) age = startAge;
            _ready = true;
            Apply();
            if (timeLapse) SendCustomEventDelayedSeconds(nameof(_Tick), 5f);
        }

        public void _Tick()
        {
            Apply();
            SendCustomEventDelayedSeconds(nameof(_Tick), 5f);
        }

        private bool MayChange()
        {
            if (!keepersOnly) return true;
            if (broker != null) return broker._IsKeeper();
            return Networking.IsInstanceOwner;
        }

        public void _Older() { Set(WeatheredRules.Step(age, 1, stepSize)); }
        public void _Newer() { Set(WeatheredRules.Step(age, -1, stepSize)); }
        public void _Reset() { Set(startAge); }
        public void _OnSlider()
        {
            if (_settingSlider || slider == null) return;
            Set(slider.value);
        }

        private void Set(float value)
        {
            if (!MayChange()) { Apply(); return; }
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            age = Mathf.Clamp01(value);
            Apply();
            RequestSerialization();
        }

        public override void OnDeserialization()
        {
            if (_ready) Apply();
        }

        private void Apply()
        {
            float shown = age;
            if (timeLapse)
            {
                double hours = Networking.GetServerTimeInMilliseconds() / 3600000.0;
                shown = WeatheredRules.TimeLapse(age, perHour, hours % 1000.0, loop);
            }
            VRCShader.SetGlobalFloat(_idShift, WeatheredRules.ShiftFor(materialAge, shown));
            if (label != null) label.text = WeatheredRules.Describe(shown);
            if (slider != null)
            {
                _settingSlider = true;
                slider.value = shown;
                _settingSlider = false;
            }
        }

        // Saved as thousandths, so it reads back the same in every language setting.
        public override string _Capture() { return RBIStateCodec.Ints(new int[] { Mathf.RoundToInt(age * 1000f) }); }

        public override void _Restore(string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            int[] v = RBIStateCodec.ParseInts(value, 1);
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            age = Mathf.Clamp01(v[0] / 1000f);
            Apply();
            RequestSerialization();
        }
    }
}
