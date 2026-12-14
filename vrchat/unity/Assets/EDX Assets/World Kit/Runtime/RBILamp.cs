// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// A lamp everyone sees switched on or off (from the cozy world's CozyLamp), now with a dimmer: click to toggle, or call
// _Brighter / _Dimmer for steps. Late joiners see the current state without hearing the click.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBILamp : UdonSharpBehaviour
    {
        public GameObject[] litObjects;
        public GameObject[] unlitObjects;
        [Tooltip("Realtime lights (keep to one or two, no shadows).")]
        public Light[] lights;
        public Renderer shade;
        public Material shadeOn;
        public Material shadeOff;
        public AudioSource click;
        public bool startOn = true;
        [Tooltip("Brightness steps for _Brighter / _Dimmer, as fractions of each light's intensity.")]
        public float[] steps = { 0.25f, 0.5f, 0.75f, 1f };

        [UdonSynced] [HideInInspector] public bool isOn = true;    // synced lamp state
        [UdonSynced] [HideInInspector] public int step = -1;       // synced dimmer step (-1 = full)
        private float[] _base;
        private bool _ready;

        private void Start()
        {
            int n = lights == null ? 0 : lights.Length;
            _base = new float[n];
            for (int i = 0; i < n; i++) if (lights[i] != null) _base[i] = lights[i].intensity;
            if (Networking.IsOwner(gameObject)) isOn = startOn;
            Apply();
        }

        public override void Interact() { _Toggle(); }
        public void _Toggle() { Change(!isOn, step); }
        public void _On() { Change(true, step); }
        public void _Off() { Change(false, step); }
        public void _Brighter() { Change(true, Mathf.Min(StepCount() - 1, (step < 0 ? StepCount() - 1 : step) + 1)); }
        public void _Dimmer() { Change(true, Mathf.Max(0, (step < 0 ? StepCount() - 1 : step) - 1)); }

        private int StepCount() { return steps == null || steps.Length == 0 ? 1 : steps.Length; }

        private void Change(bool on, int s)
        {
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            isOn = on;
            step = s;
            RequestSerialization();
            _ready = true;
            if (click != null) click.Play();
            Apply();
        }

        public override void OnDeserialization()
        {
            if (_ready && click != null) click.Play();
            _ready = true;
            Apply();
        }

        private void Apply()
        {
            for (int i = 0; litObjects != null && i < litObjects.Length; i++) if (litObjects[i] != null) litObjects[i].SetActive(isOn);
            for (int i = 0; unlitObjects != null && i < unlitObjects.Length; i++) if (unlitObjects[i] != null) unlitObjects[i].SetActive(!isOn);
            float k = step >= 0 && steps != null && step < steps.Length ? steps[step] : 1f;
            for (int i = 0; lights != null && i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                lights[i].enabled = isOn;
                lights[i].intensity = _base[i] * k;
            }
            if (shade != null) { Material m = isOn ? shadeOn : shadeOff; if (m != null) shade.sharedMaterial = m; }
            InteractionText = isOn ? "Turn off" : "Turn on";
        }
    }
}
