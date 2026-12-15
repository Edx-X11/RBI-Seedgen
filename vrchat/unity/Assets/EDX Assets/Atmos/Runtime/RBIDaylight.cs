// RBI Atmos: daylight and looks, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Moves the sun (and a moon) through the real sky for your latitude, colours the light and the ambient through dawn,
// day, golden hour and night, and lays a "look" (Rainy night, Golden hour, Neon noir...) on top. Works with
// RBI Weather: cloud still dims the sun and fog still thickens on top of the time of day.
//   Time      0 real time (each player's own clock), 1 a cycle on server time (everyone the same), 2 fixed hour,
//             3 real time the same for everyone: VRChat's network clock shown in the time zone you set, with summer time
//   Looks     _Look0 ... _Look7 (or _SetLook(i)), synced for everyone, fading over Look Fade seconds
// Shaders can read _Udon_RBISunDir (xyz towards the sun, w elevation), _Udon_RBISunColour, _Udon_RBISunlight (0..1
// after clouds), _Udon_RBIDaylight (0 night .. 1 day) and _Udon_RBIGolden (sunrise/sunset glow).
// Baked worlds (Unity or Bakery): bake a day and a night version and save both with EDX Assets > Atmos >
// Day & Night Bakes; RBI/Atmos/Day-Night Lit blends them as the sun moves. Window Light adds moving sun patches.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using RBI.Core;

namespace RBI.Atmos
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBIDaylight : UdonSharpBehaviour
    {
        [Header("Time")]
        [Tooltip("0 each player's own clock, 1 a day cycle on server time, 2 fixed hour, 3 real time in one zone for everyone")]
        [Range(0, 3)] public int mode = DaylightRules.Cycle;
        [Tooltip("Cycle: real minutes for a whole day.")]
        public float minutesPerDay = 48f;
        [Range(0, 24)] public float fixedHour = 21f;
        [Tooltip("Mode 3: the zone's winter offset from UTC in hours (UK 0, Central Europe 1, US Eastern -5).")]
        public float zoneOffset = 0f;
        [Tooltip("Mode 3: summer time rule. 0 none, 1 UK/Europe, 2 US.")]
        [Range(0, 2)] public int summerTime = DaylightRules.EuropeSummerTime;
        [Tooltip("Hours added to the time shown (e.g. to start the cycle at dusk).")]
        public float offsetHours = 0f;
        [Tooltip("Degrees north of the equator. Glasgow is 55.9.")]
        public float latitude = 55.9f;
        [Tooltip("Turn the compass: which way is north in your world (degrees round from +z).")]
        public float northOffset = 0f;
        [Tooltip("Cycle and fixed: day of the year (1-365). Real time uses today's date.")]
        [Range(1, 365)] public int dayOfYear = 300;

        [Header("Lights")]
        public Light sun;
        public Light moon;
        public float sunIntensity = 1.2f;
        public float moonIntensity = 0.35f;
        [Tooltip("Move the sun Light (turn off if the sun is baked).")]
        public bool moveSun = true;
        public bool driveAmbient = true;
        public bool driveFog = true;
        public float fogDensity = 0.004f;
        [Tooltip("Optional: a skybox material with _Exposure (Unity's procedural or 6-sided skybox).")]
        public bool driveSkybox = true;

        [Header("Weather")]
        public RBIWeather weather;

        [Header("Looks")]
        [Range(0, 7)] public int startLook = LookRules.Natural;
        public float lookFade = 4f;
        public UnityEngine.UI.Text lookLabel;

        [UdonSynced] [HideInInspector] public int look = -1;
        private int _fromLook, _shownLook;
        private float _lookT = 1f;
        private int _idDir, _idColour, _idLight, _idDay, _idGolden;
        private float _hour;

        private void Start()
        {
            _idDir = VRCShader.PropertyToID("_Udon_RBISunDir");
            _idColour = VRCShader.PropertyToID("_Udon_RBISunColour");
            _idLight = VRCShader.PropertyToID("_Udon_RBISunlight");
            _idDay = VRCShader.PropertyToID("_Udon_RBIDaylight");
            _idGolden = VRCShader.PropertyToID("_Udon_RBIGolden");
            if (look < 0) look = startLook;
            _fromLook = look; _shownLook = look;
            ShowLookName();
        }

        // ---------------------------------------------------------------- looks

        public void _Look0() { _SetLook(0); } public void _Look1() { _SetLook(1); } public void _Look2() { _SetLook(2); } public void _Look3() { _SetLook(3); }
        public void _Look4() { _SetLook(4); } public void _Look5() { _SetLook(5); } public void _Look6() { _SetLook(6); } public void _Look7() { _SetLook(7); }

        public void _SetLook(int i)
        {
            if (i < 0 || i >= LookRules.Count) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            look = i;
            Begin();
            RequestSerialization();
        }

        public override void OnDeserialization()
        {
            if (look != _shownLook) Begin();
        }

        private void Begin()
        {
            _fromLook = _shownLook;
            _shownLook = look;
            _lookT = 0f;
            ShowLookName();
        }

        private void ShowLookName()
        {
            if (lookLabel != null) lookLabel.text = LookRules.Name(look < 0 ? startLook : look);
        }

        private float _daylight = 1f;

        private float Mix(float dayValue, int channel)
        {
            float a = LookRules.ApplyLit(dayValue, _fromLook, channel, 1f, _daylight);
            float b = LookRules.ApplyLit(dayValue, _shownLook, channel, 1f, _daylight);
            return Mathf.Lerp(a, b, _lookT);
        }

        // ---------------------------------------------------------------- the day

        /// The hour the sky shows (0-24). Clocks in your world can show this so they agree with the sky.
        public float _Hour() { return _hour; }

        private void Update()
        {
            if (_lookT < 1f) _lookT = Mathf.Min(1f, _lookT + Time.deltaTime / Mathf.Max(lookFade, 0.01f));

            System.DateTime now = System.DateTime.Now;
            int doy = mode == DaylightRules.RealTime ? now.DayOfYear : dayOfYear;
            if (mode == DaylightRules.SharedRealTime)
            {
                System.DateTime utc = Networking.GetNetworkDateTime();
                float uh = utc.Hour + utc.Minute / 60f + utc.Second / 3600f;
                _hour = DaylightRules.ZoneHour(utc.Year, utc.Month, utc.Day, uh, zoneOffset, summerTime) + offsetHours;
                _hour = _hour % 24f; if (_hour < 0f) _hour += 24f;
                doy = utc.DayOfYear;
            }
            else
                _hour = DaylightRules.Hour(mode, now.Hour + now.Minute / 60f + now.Second / 3600f,
                    Networking.GetServerTimeInMilliseconds(), minutesPerDay, fixedHour, offsetHours);
            float el, az;
            DaylightRules.Sun(_hour, latitude, doy, out el, out az);
            float dx, dy, dz;
            DaylightRules.Direction(el, az, northOffset, out dx, out dy, out dz);
            Vector3 toSun = new Vector3(dx, dy, dz);

            _daylight = DaylightRules.Daylight(el);
            float sr, sg, sb;
            DaylightRules.SunColour(el, out sr, out sg, out sb);
            Color sunCol = new Color(Mix(sr, LookRules.SunR), Mix(sg, LookRules.SunG), Mix(sb, LookRules.SunB));
            float clouds = weather != null ? weather._Amount(WeatherRules.Clouds) : 0f;
            float strength = DaylightRules.SunStrength(el) * Mix(1f, LookRules.SunScale);
            float sunlight = strength * (1f - 0.8f * clouds);

            if (sun != null)
            {
                if (moveSun && el > -8f) sun.transform.rotation = Quaternion.LookRotation(-toSun);
                sun.color = sunCol;
                if (weather == null) sun.intensity = sunIntensity * strength;
                sun.enabled = strength > 0.001f;
            }
            if (moon != null)
            {
                float m = DaylightRules.MoonStrength(el);
                if (moveSun) moon.transform.rotation = Quaternion.LookRotation(toSun);
                moon.intensity = moonIntensity * m / 0.25f;
                moon.enabled = m > 0.01f;
            }

            float ar, ag, ab;
            DaylightRules.Ambient(el, out ar, out ag, out ab);
            Color amb = new Color(Mix(ar, LookRules.AmbR), Mix(ag, LookRules.AmbG), Mix(ab, LookRules.AmbB));
            if (driveAmbient)
            {
                // A scene lit by its skybox ignores the ambient colour, so the looks would change nothing: switch it
                // to sky / horizon / ground colours, which also shades the undersides of things.
                if (RenderSettings.ambientMode == UnityEngine.Rendering.AmbientMode.Skybox)
                    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientLight = amb;
                RenderSettings.ambientSkyColor = amb;
                RenderSettings.ambientEquatorColor = amb * 0.8f;
                RenderSettings.ambientGroundColor = amb * 0.45f;
            }

            Color fogCol = new Color(Mix(ar * 0.9f, LookRules.FogR), Mix(ag * 0.9f, LookRules.FogG), Mix(ab * 0.95f, LookRules.FogB));
            float fogD = Mix(fogDensity, LookRules.FogDensity);
            if (weather != null) weather._SetBase(sunIntensity * strength, fogCol, fogD);
            else if (driveFog)
            {
                RenderSettings.fog = true;
                if (RenderSettings.fogMode == FogMode.Linear) RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = fogCol; RenderSettings.fogDensity = fogD;
            }

            if (driveSkybox && RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure"))
                RenderSettings.skybox.SetFloat("_Exposure", Mathf.Lerp(0.08f, 1.2f, DaylightRules.Daylight(el)) * Mix(1f, LookRules.SunScale));

            VRCShader.SetGlobalVector(_idDir, new Vector4(dx, dy, dz, el));
            VRCShader.SetGlobalVector(_idColour, sunCol);
            VRCShader.SetGlobalFloat(_idLight, sunlight);
            VRCShader.SetGlobalFloat(_idDay, DaylightRules.Daylight(el));
            VRCShader.SetGlobalFloat(_idGolden, DaylightRules.Golden(el));
        }
    }
}
