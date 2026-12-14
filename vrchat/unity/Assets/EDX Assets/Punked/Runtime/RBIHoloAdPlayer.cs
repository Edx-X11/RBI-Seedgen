// RBI Punked, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Keeps holo ads in step for everyone. The Holo Pillar shader can cycle ads on its own, but each player's shader clock
// starts when they join, so two players would see different ads. This picks the frame from the server time instead
// (the same for all, nothing synced) and sets it on every pillar. Pillars can be staggered so they change in turn.
// Listeners get _OnAdChanged; 'currentFrame' says which ad is up (for a matching sound, or a sign elsewhere).
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
using RBI.Core;

namespace RBI.Punked
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIHoloAdPlayer : UdonSharpBehaviour
    {
        public Renderer[] pillars;
        [Tooltip("Frames in the ad atlas.")]
        public int frames = 4;
        public float secondsPerAd = 6f;
        [Tooltip("Each pillar shows the ad this many frames after the one before it (0 = all the same).")]
        public int stagger = 1;
        public AudioSource changeSound;
        public UdonBehaviour[] listeners;
        public string changedEvent = "_OnAdChanged";

        [System.NonSerialized] public int currentFrame = -1;
        private MaterialPropertyBlock _block;
        private int _id;

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            _id = VRCShader.PropertyToID("_Frame");
            _Tick();
        }

        public void _Tick()
        {
            long now = Networking.GetServerTimeInMilliseconds();
            int f = PunkedRules.AdFrame(now, secondsPerAd, frames, 0);
            if (f != currentFrame)
            {
                bool first = currentFrame < 0;
                currentFrame = f;
                for (int i = 0; pillars != null && i < pillars.Length; i++)
                {
                    if (pillars[i] == null) continue;
                    pillars[i].GetPropertyBlock(_block);
                    _block.SetFloat(_id, PunkedRules.AdFrame(now, secondsPerAd, frames, i * stagger));
                    pillars[i].SetPropertyBlock(_block);
                }
                if (!first && changeSound != null) changeSound.Play();
                EDXEvents.Send(listeners, changedEvent);
            }
            // wake just after the next change
            long left = (long)(secondsPerAd * 1000f) - PunkedRules.IntoAd(now, secondsPerAd);
            SendCustomEventDelayedSeconds(nameof(_Tick), Mathf.Clamp(left / 1000f + 0.05f, 0.1f, 30f));
        }
    }
}
