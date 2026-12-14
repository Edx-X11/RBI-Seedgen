// RBI World Kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the cozy world's door teleporter (CozyRoomDoorTeleporter).
//
// A door that takes you somewhere: fade to black, teleport, fade back in. Optional door sound, a lock (only the
// instance owner, or players a key behaviour allows), a cooldown, and a "who's inside" count on the door when
// pointed at an RBI Room Presence zone. The fade uses one shared sphere round your head (RBI Screen Fade shader).
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;

namespace RBI.WorldKit
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class RBIDoorTeleporter : UdonSharpBehaviour
    {
        [Header("Where it goes")]
        public Transform destination;
        public string destinationName = "the next room";
        [Tooltip("Hover text. Empty = \"Enter \" + the destination's name.")]
        public string interactionLabel = "";

        [Header("Fade")]
        [Tooltip("A small inside-out sphere with the RBI/World Kit/Screen Fade material, shared by every door.")]
        public Renderer fadeSphere;
        public float fadeOut = 0.12f;
        public float fadeIn = 0.18f;
        public int holdBlackFrames = 3;

        [Header("Extras")]
        public AudioSource doorSound;
        public float cooldown = 1f;
        [Tooltip("Locked doors only open for the instance owner.")]
        public bool locked;
        public string lockedText = "Locked";
        [Tooltip("Optional: shows how many people are behind the door.")]
        public RBIRoomPresence presence;
        public Text sign;

        private bool _busy;
        private int _phase, _hold;
        private float _t, _last = -10f;
        private MaterialPropertyBlock _block;

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            Label();
            if (fadeSphere != null) { SetAlpha(0f); fadeSphere.enabled = false; }
            if (presence != null) SendCustomEventDelayedSeconds(nameof(_Presence), 2f);
        }

        private void Label()
        {
            InteractionText = locked && !Allowed() ? lockedText : (string.IsNullOrEmpty(interactionLabel) ? "Enter " + destinationName : interactionLabel);
        }

        private bool Allowed()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            return !locked || (Utilities.IsValid(me) && me.isInstanceOwner);
        }

        public void _Lock() { locked = true; Label(); }
        public void _Unlock() { locked = false; Label(); }

        public void _Presence()
        {
            if (presence != null && sign != null)
            {
                int n = presence.count;
                sign.text = destinationName + (n > 0 ? "\n" + n + (n == 1 ? " person inside" : " people inside") : "\nempty");
            }
            SendCustomEventDelayedSeconds(nameof(_Presence), 2f);
        }

        public override void Interact()
        {
            VRCPlayerApi me = Networking.LocalPlayer;
            if (!Utilities.IsValid(me) || destination == null || _busy || !Allowed()) return;
            if (Time.time - _last < cooldown) return;
            _last = Time.time;
            if (doorSound != null) doorSound.Play();
            if (fadeSphere == null) { Go(me); return; }
            _busy = true;
            _phase = 1;
            _t = 0f;
            fadeSphere.enabled = true;
            Follow(me);
            SetAlpha(0f);
            SendCustomEventDelayedFrames(nameof(_FadeStep), 1);
        }

        public void _FadeStep()
        {
            if (!_busy) return;
            VRCPlayerApi me = Networking.LocalPlayer;
            if (!Utilities.IsValid(me)) { Done(); return; }
            Follow(me);
            _t += Time.deltaTime;
            if (_phase == 1)
            {
                float k = fadeOut > 0.001f ? Mathf.Clamp01(_t / fadeOut) : 1f;
                SetAlpha(k * k * (3f - 2f * k));
                if (k >= 1f) { Go(me); _phase = 2; _hold = 0; _t = 0f; }
            }
            else if (_phase == 2)
            {
                SetAlpha(1f);
                if (++_hold >= holdBlackFrames) { _phase = 3; _t = 0f; }
            }
            else
            {
                float k = fadeIn > 0.001f ? Mathf.Clamp01(_t / fadeIn) : 1f;
                SetAlpha(1f - k * k * (3f - 2f * k));
                if (k >= 1f) { Done(); return; }
            }
            SendCustomEventDelayedFrames(nameof(_FadeStep), 1);
        }

        private void Go(VRCPlayerApi me)
        {
            me.TeleportTo(destination.position + Vector3.up * 0.05f, Quaternion.Euler(0f, destination.eulerAngles.y, 0f),
                VRC_SceneDescriptor.SpawnOrientation.AlignRoomWithSpawnPoint, false);
            me.SetVelocity(Vector3.zero);
        }

        private void Follow(VRCPlayerApi me)
        {
            if (fadeSphere != null) fadeSphere.transform.position = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        }

        private void SetAlpha(float a)
        {
            if (fadeSphere == null) return;
            fadeSphere.GetPropertyBlock(_block);
            _block.SetColor("_Color", new Color(0f, 0f, 0f, a));
            fadeSphere.SetPropertyBlock(_block);
        }

        private void Done()
        {
            SetAlpha(0f);
            if (fadeSphere != null) fadeSphere.enabled = false;
            _busy = false;
            _phase = 0;
        }
    }
}
