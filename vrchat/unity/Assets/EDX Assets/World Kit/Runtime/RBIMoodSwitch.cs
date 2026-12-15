// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Room moods everyone shares (from the cozy world's CozyMoodController): one object per mood (its lights, fog, music),
// stepped with a click or picked directly. Mood colours can also tint the fog and ambient light as they change.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBIMoodSwitch : UdonSharpBehaviour
    {
        public GameObject[] moods;
        public string[] moodNames;
        public Text label;
        public AudioSource switchSound;
        public float cooldown = 0.3f;
        [Header("Optional scene tint per mood")]
        public bool tintFog;
        public Color[] fogColours;
        public bool tintAmbient;
        public Color[] ambientColours;

        [UdonSynced] [HideInInspector] public int mood;   // synced: the current mood
        private bool _ready;
        private float _last = -10f;

        private void Start() { Apply(); }

        public override void Interact() { _Next(); }
        public void _Next() { Set(mood + 1); }
        public void _Previous() { Set(mood - 1); }
        public void _Mood0() { Set(0); }
        public void _Mood1() { Set(1); }
        public void _Mood2() { Set(2); }
        public void _Mood3() { Set(3); }
        public void _Mood4() { Set(4); }
        public void _Mood5() { Set(5); }

        private void Set(int m)
        {
            int n = moods == null ? 0 : moods.Length;
            if (n == 0 || Time.time - _last < cooldown) return;
            _last = Time.time;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            mood = (m % n + n) % n;
            RequestSerialization();
            _ready = true;
            if (switchSound != null) switchSound.Play();
            Apply();
        }

        public override void OnDeserialization()
        {
            if (_ready && switchSound != null) switchSound.Play();
            _ready = true;
            Apply();
        }

        private void Apply()
        {
            int n = moods == null ? 0 : moods.Length;
            for (int i = 0; i < n; i++) if (moods[i] != null) moods[i].SetActive(i == mood);
            string name = moodNames != null && mood < moodNames.Length ? moodNames[mood] : "Mood " + (mood + 1);
            if (label != null) label.text = name;
            InteractionText = "Mood: " + name;
            if (tintFog && fogColours != null && mood < fogColours.Length) RenderSettings.fogColor = fogColours[mood];
            if (tintAmbient && ambientColours != null && mood < ambientColours.Length)
            {
                // A skybox-lit scene ignores the ambient colour: use a plain colour so the mood shows.
                if (RenderSettings.ambientMode == UnityEngine.Rendering.AmbientMode.Skybox) RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = ambientColours[mood];
            }
        }
    }
}
