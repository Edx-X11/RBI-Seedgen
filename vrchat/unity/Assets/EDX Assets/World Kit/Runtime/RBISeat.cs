// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// A seat you click to sit in (from the cozy world's CozyStationSeat), with an optional "occupied" sign and a mount sound.
// Put it on the same object as the VRC Station so it hears when people sit and stand.
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDKBase;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBISeat : UdonSharpBehaviour
    {
        public VRC.SDK3.Components.VRCStation station;
        public string sitText = "Sit";
        public GameObject occupiedSign;
        public AudioSource sitSound;

        private void Start() { InteractionText = sitText; if (occupiedSign != null) occupiedSign.SetActive(false); }

        public override void Interact() { _Sit(); }

        public void _Sit()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            if (station != null && Utilities.IsValid(me)) station.UseStation(me);
        }

        public void _Exit()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            if (station != null && Utilities.IsValid(me)) station.ExitStation(me);
        }

        public override void OnStationEntered(VRCPlayerApi player)
        {
            if (occupiedSign != null) occupiedSign.SetActive(true);
            if (sitSound != null && Utilities.IsValid(player) && player.isLocal) sitSound.Play();
        }

        public override void OnStationExited(VRCPlayerApi player)
        {
            if (occupiedSign != null) occupiedSign.SetActive(false);
        }
    }
}
