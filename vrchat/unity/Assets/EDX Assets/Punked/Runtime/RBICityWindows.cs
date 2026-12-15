// RBI Punked, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Makes the city live by the clock: windows light up in the evening and go dark through the night, following each
// player's own time (or a fixed hour for a world that's always 2 am). Drives _LitAmount on every Lit Windows building.
using System;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace RBI.Punked
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBICityWindows : UdonSharpBehaviour
    {
        public Renderer[] buildings;
        [Range(0f, 1f)] public float eveningLit = 0.7f;
        [Tooltip("Use the player's own clock. Off: always the hour below.")]
        public bool followClock = true;
        [Range(0f, 24f)] public float fixedHour = 22f;
        public float updateSeconds = 30f;

        [NonSerialized] public float litShare;
        private MaterialPropertyBlock _block;
        private int _id, _idGlobal, _idOn;

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            _id = VRCShader.PropertyToID("_LitAmount");
            _idGlobal = VRCShader.PropertyToID("_Udon_RBILitShare");
            _idOn = VRCShader.PropertyToID("_Udon_RBILitClock");
            _Tick();
        }

        public void _Tick()
        {
            DateTime now = DateTime.Now;
            float hour = followClock ? now.Hour + now.Minute / 60f : fixedHour;
            litShare = PunkedRules.LitShare(hour, eveningLit);
            // Every Lit Windows material follows this too, listed or not (a global), so new buildings join in by themselves.
            VRCShader.SetGlobalFloat(_idGlobal, litShare);
            VRCShader.SetGlobalFloat(_idOn, 1f);
            for (int i = 0; buildings != null && i < buildings.Length; i++)
            {
                if (buildings[i] == null) continue;
                buildings[i].GetPropertyBlock(_block);
                _block.SetFloat(_id, litShare);
                buildings[i].SetPropertyBlock(_block);
            }
            SendCustomEventDelayedSeconds(nameof(_Tick), Mathf.Max(5f, updateSeconds));
        }
    }
}
