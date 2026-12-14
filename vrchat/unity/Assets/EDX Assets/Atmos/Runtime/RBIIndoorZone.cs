// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Marks a space as indoors: while the local player is inside this trigger, rain and snow stop falling on them and
// the weather sounds are muffled. Give the GameObject a trigger collider covering the room (on the Default layer or
// another layer players' capsules touch).
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace RBI.Atmos
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIIndoorZone : UdonSharpBehaviour
    {
        public RBIWeather weather;
        private int _inside;

        public override void OnPlayerTriggerEnter(VRCPlayerApi player)
        {
            if (player == null || !player.isLocal || weather == null) return;
            _inside++;
            weather.indoors = true;
        }

        public override void OnPlayerTriggerExit(VRCPlayerApi player)
        {
            if (player == null || !player.isLocal || weather == null) return;
            _inside = Mathf.Max(0, _inside - 1);
            if (_inside == 0) weather.indoors = false;
        }
    }
}
