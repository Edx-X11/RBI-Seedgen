// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Weather for a VRChat world: clear, cloudy, drizzle, rain, storm (with lightning and thunder), fog, snow and neon
// rain, fading smoothly from one to the next. Rain and snow fall around each player (Minecraft style: a ring of
// falling streaks that follows you), the ground gets wet, fog thickens, the sun dims, and sounds fade in and out.
//
//   Mode 0, chosen: someone picks the weather on the panel, and everyone sees it (synced, late joiners too).
//   Mode 1, daily: the weather follows a schedule for the day, one weather per hour, the same in every instance
//                  (from E_DX Udon Core's daily seed). Nothing is synced; everyone works it out the same.
//
// Shaders read the weather through global values (EDX Wet Ground, foliage, your own): _Udon_RBIWetness,
// _Udon_RBIRain, _Udon_RBISnow, _Udon_RBIWind, _Udon_RBIFog, _Udon_RBIFlash and _Udon_RBIClouds, each 0 to 1.
// Listeners get _OnWeatherChanged and _OnLightning. Indoors (RBI Indoor Zone) the rain stops falling on you and sounds
// are muffled.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
using RBI.Core;

namespace RBI.Atmos
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBIWeather : UdonSharpBehaviour
    {
        [Header("How the weather is chosen")]
        [Tooltip("0: chosen on the panel (synced). 1: the day's schedule, the same in every instance.")]
        [Range(0, 1)] public int mode = 0;
        [Tooltip("Your own name for the schedule, e.g. 'my-world:weather'. Two worlds with the same name share weather.")]
        public string scheduleName = "my-world:weather";
        [Tooltip("Weather when the world opens, in mode 0.")]
        [Range(0, 7)] public int startWeather = WeatherRules.Cloudy;
        [Tooltip("Seconds to fade from one weather to the next.")]
        public float blendSeconds = 20f;

        [Header("What it changes")]
        [Tooltip("The rain and snow ring (made by the builder). It follows the local player's head.")]
        public Renderer precipitation;
        public Light sun;
        public AudioSource rainSound;
        public AudioSource windSound;
        public AudioSource thunderSound;
        public AudioClip[] thunderClips;
        [Tooltip("Change the scene's fog with the weather.")]
        public bool driveFog = true;
        public Color fogColour = new Color(0.55f, 0.58f, 0.62f);
        public Color neonFogColour = new Color(0.12f, 0.2f, 0.26f);
        public float maxFogDensity = 0.022f;

        [Header("Events")]
        public UdonBehaviour[] listeners;
        public string changedEvent = "_OnWeatherChanged";
        public string lightningEvent = "_OnLightning";

        // Synced: the weather fading out, the one fading in, and when the fade started (server time, ms).
        [UdonSynced] [HideInInspector] public int previous = WeatherRules.Cloudy;
        [UdonSynced] [HideInInspector] public int weather = WeatherRules.Cloudy;
        [UdonSynced] [HideInInspector] public int changedAt;

        [System.NonSerialized] public bool indoors;
        [System.NonSerialized] public float[] amounts = new float[WeatherRules.Channels];

        private float _sunIntensity, _fogBase;
        private bool _fogWas;
        private Color _fogColourBase;
        private MaterialPropertyBlock _block;
        private int _idWet, _idRain, _idSnow, _idWind, _idFog, _idFlash, _idClouds;
        private float _flash, _nextBolt = 8f, _thunderAt = -1f;
        private int _shownWeather = -1;
        private int[] _day;
        private int _dayKey;

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            _idWet = VRCShader.PropertyToID("_Udon_RBIWetness");
            _idRain = VRCShader.PropertyToID("_Udon_RBIRain");
            _idSnow = VRCShader.PropertyToID("_Udon_RBISnow");
            _idWind = VRCShader.PropertyToID("_Udon_RBIWind");
            _idFog = VRCShader.PropertyToID("_Udon_RBIFog");
            _idFlash = VRCShader.PropertyToID("_Udon_RBIFlash");
            _idClouds = VRCShader.PropertyToID("_Udon_RBIClouds");
            if (sun != null) _sunIntensity = sun.intensity;
            _fogWas = RenderSettings.fog;
            _fogBase = RenderSettings.fogDensity;
            _fogColourBase = RenderSettings.fogColor;
            if (mode == 0 && Networking.IsOwner(gameObject) && changedAt == 0)
            {
                previous = startWeather;
                weather = startWeather;
                changedAt = Networking.GetServerTimeInMilliseconds();
                RequestSerialization();
            }
        }

        // ---------------------------------------------------------------- choosing

        public void _SetClear() { Choose(WeatherRules.Clear); }
        public void _SetCloudy() { Choose(WeatherRules.Cloudy); }
        public void _SetDrizzle() { Choose(WeatherRules.Drizzle); }
        public void _SetRain() { Choose(WeatherRules.Rain); }
        public void _SetStorm() { Choose(WeatherRules.Storm); }
        public void _SetFog() { Choose(WeatherRules.Fog); }
        public void _SetSnow() { Choose(WeatherRules.Snow); }
        public void _SetNeonRain() { Choose(WeatherRules.NeonRain); }

        /// Changes the weather for everyone (mode 0). Other scripts can call it with any weather number.
        public void _Choose(int next)
        {
            Choose(next);
        }

        private void Choose(int next)
        {
            if (mode != 0 || next < 0 || next >= WeatherRules.Count || next == weather) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            previous = CurrentNearest();
            weather = next;
            changedAt = Networking.GetServerTimeInMilliseconds();
            RequestSerialization();
        }

        /// The weather most of the way in right now (what a fade starts from).
        private int CurrentNearest()
        {
            return Progress() >= 0.5f ? weather : previous;
        }

        private float Progress()
        {
            int elapsed = Networking.GetServerTimeInMilliseconds() - changedAt;   // wraps safely: both are server ints
            return blendSeconds <= 0f ? 1f : Mathf.Clamp01(elapsed / (blendSeconds * 1000f));
        }

        // ---------------------------------------------------------------- every frame

        private void Update()
        {
            int from, to;
            float t;
            if (mode == 1) ScheduleNow(out from, out to, out t);
            else { from = previous; to = weather; t = Progress(); }

            for (int c = 0; c < WeatherRules.Channels; c++) amounts[c] = WeatherRules.Blend(from, to, c, t);
            if (to != _shownWeather && t > 0.5f) { _shownWeather = to; EDXEvents.Send(listeners, changedEvent); }

            Lightning();
            Apply();
        }

        private void ScheduleNow(out int from, out int to, out float t)
        {
            System.DateTime now = System.DateTime.UtcNow;
            int key = EDXDaily.DateKey(now.Year, now.Month, now.Day);
            if (_day == null || key != _dayKey) { _day = WeatherRules.Day(scheduleName, now.Year, now.Month, now.Day); _dayKey = key; }
            int hour = now.Hour;
            float minutes = now.Minute + now.Second / 60f;
            to = _day[hour];
            from = hour > 0 ? _day[hour - 1] : to;
            t = Mathf.Clamp01(minutes / Mathf.Max(0.1f, blendSeconds / 60f + 0.01f));   // fades in at the top of the hour
        }

        private void Lightning()
        {
            float dt = Time.deltaTime;
            if (_flash > 0f) _flash = Mathf.Max(0f, _flash - dt * 4f);
            if (_thunderAt > 0f)
            {
                _thunderAt -= dt;
                if (_thunderAt <= 0f && thunderSound != null && thunderClips != null && thunderClips.Length > 0)
                {
                    thunderSound.PlayOneShot(thunderClips[Random.Range(0, thunderClips.Length)], indoors ? 0.5f : 1f);
                    _thunderAt = -1f;
                }
            }
            if (amounts[WeatherRules.Lightning] < 0.5f) return;
            _nextBolt -= dt;
            if (_nextBolt > 0f) return;
            _nextBolt = WeatherRules.NextLightning(Random.value);
            _flash = 1f;
            _thunderAt = Random.Range(0.4f, 3f);   // the sound comes after the light: further strikes, longer gaps
            EDXEvents.Send(listeners, lightningEvent);
        }

        private void Apply()
        {
            float rain = amounts[WeatherRules.Precipitation], snow = amounts[WeatherRules.Snowfall];
            float fog = amounts[WeatherRules.FogAmount], wind = amounts[WeatherRules.Wind];
            float flash = _flash * amounts[WeatherRules.Lightning];

            VRCShader.SetGlobalFloat(_idWet, amounts[WeatherRules.Wetness]);
            VRCShader.SetGlobalFloat(_idRain, rain);
            VRCShader.SetGlobalFloat(_idSnow, snow);
            VRCShader.SetGlobalFloat(_idWind, wind);
            VRCShader.SetGlobalFloat(_idFog, fog);
            VRCShader.SetGlobalFloat(_idFlash, flash);
            VRCShader.SetGlobalFloat(_idClouds, amounts[WeatherRules.Clouds]);

            if (precipitation != null)
            {
                VRCPlayerApi me = Networking.LocalPlayer;
                if (me != null) precipitation.transform.position = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
                bool show = !indoors && (rain > 0.01f || snow > 0.01f);
                precipitation.enabled = show;
                if (show)
                {
                    precipitation.GetPropertyBlock(_block);
                    _block.SetFloat("_Rain", rain);
                    _block.SetFloat("_Snow", snow);
                    _block.SetFloat("_Wind", wind);
                    _block.SetFloat("_Neon", amounts[WeatherRules.Neon]);
                    _block.SetFloat("_Flash", flash);
                    precipitation.SetPropertyBlock(_block);
                }
            }
            if (sun != null) sun.intensity = _sunIntensity * (1f - 0.6f * amounts[WeatherRules.Clouds]) + flash * 2.5f;
            float muffle = indoors ? 0.3f : 1f;
            if (rainSound != null) rainSound.volume = Mathf.Max(rain, snow * 0.15f) * muffle;
            if (windSound != null) windSound.volume = wind * 0.6f * muffle;
            if (driveFog)
            {
                RenderSettings.fog = _fogWas || fog > 0.01f;
                // Density only means something in the exponential modes; a scene set to Linear fog would ignore it.
                if (RenderSettings.fogMode == FogMode.Linear) RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogDensity = Mathf.Lerp(_fogBase, maxFogDensity, fog);
                Color tint = Color.Lerp(fogColour, neonFogColour, amounts[WeatherRules.Neon]);
                // Fog is lit by the sky: at night a pale fog colour would glow like a white wall, so it dims with the
                // base fog the time of day gives (bright by day, dark at night).
                float lit = Mathf.Clamp01(0.12f + 1.6f * Mathf.Max(_fogColourBase.r, Mathf.Max(_fogColourBase.g, _fogColourBase.b)));
                tint = new Color(tint.r * lit, tint.g * lit, tint.b * lit, 1f);
                RenderSettings.fogColor = Color.Lerp(_fogColourBase, tint, Mathf.Clamp01(fog * 1.5f)) + Color.white * flash * 0.25f;
            }
        }

        /// The sun strength, fog colour and fog density the weather works from. RBI Daylight sets these as the day
        /// moves, and the weather still dims the sun under cloud and thickens the fog on top.
        public void _SetBase(float sunIntensity, Color fogColour, float fogDensity)
        {
            _sunIntensity = sunIntensity;
            _fogColourBase = fogColour;
            _fogBase = fogDensity;
        }

        /// How cloudy, wet and so on it is now (see WeatherRules channels).
        public float _Amount(int channel)
        {
            return channel >= 0 && channel < amounts.Length ? amounts[channel] : 0f;
        }

        /// The name of the weather now (or fading in).
        public string _Name()
        {
            return WeatherRules.Name(_shownWeather < 0 ? weather : _shownWeather);
        }
    }
}
