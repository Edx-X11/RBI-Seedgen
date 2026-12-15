// RBI BaaBucks, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// A drink you can pick up and sip. Use (trigger) takes a sip: the liquid goes down for everyone, a sip sound plays and
// fizz puffs out. The liquid stays level and sloshes as the bottle moves (RBI Liquid shader). Finish it and the cap is
// yours: the drinker gets 'capsReward' BaaBucks, once per drink. An empty bottle goes back to its machine after a while.
//
// Put it on a pickup (VRCPickup + VRCObjectSync) whose child renderer uses the RBI/BaaBucks/Liquid material.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.Components;
using VRC.Udon;
using RBI.Core;

namespace RBI.BaaBucks
{
    // Continuous, not Manual: this sits on the pickup with VRCObjectSync, which VRChat expects to share its object only
    // with continuous-sync behaviours (manual sync beside it may not deliver). One float is cheap to send.
    [UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
    public class RBIBaaDrink : UdonSharpBehaviour
    {
        [Header("Drink")]
        public string drinkName = "Baa-Cola";
        [Tooltip("Sips in a full bottle.")]
        public int sips = 5;
        [Tooltip("BaaBucks for finishing it (the cap).")]
        public int capsReward = 1;
        [Tooltip("Can style: sips, fizz, a sip sound and the cap reward when finished. Off for bottles (the cosy-world rule: only cans fizz): the drink still sloshes when you carry it.")]
        public bool canStyle = false;
        public RBIWallet wallet;

        [Header("Looks and sounds")]
        public Renderer liquid;
        public AudioSource sipSound;
        public ParticleSystem fizz;
        [Tooltip("How much it sloshes when moved.")]
        public float slosh = 1f;
        [Tooltip("How quickly the slosh settles (higher settles faster).")]
        public float settle = 3f;

        [Header("When empty")]
        [Tooltip("The machine's pool it came from: the empty goes back there. Leave empty for a drink that stays.")]
        public VRCObjectPool returnTo;
        public float returnAfterSeconds = 20f;
        public bool refillWhenReturned = true;

        [UdonSynced] [HideInInspector] public float fill = 1f;   // synced so everyone sees the level

        private MaterialPropertyBlock _block;
        private int _idFill, _idWx, _idWz;
        private Vector3 _lastPos, _lastVel, _lastFwd;
        private float _wx, _wz, _vx, _vz;
        private bool _asleep;
        private bool _rewarded;
        private float _shownFill = -1f;

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            _idFill = VRCShader.PropertyToID("_Fill");
            _idWx = VRCShader.PropertyToID("_WobbleX");
            _idWz = VRCShader.PropertyToID("_WobbleZ");
            _lastPos = transform.position;
            _lastFwd = transform.forward;
            Show();
        }

        public override void OnPickupUseDown()
        {
            if (canStyle) _Sip();
        }

        /// Takes a sip (whoever holds it owns it, so they can change the level).
        public void _Sip()
        {
            if (!canStyle || fill <= 0f) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            fill = BaaBucksRules.AfterSip(fill, sips);
            RequestSerialization();
            if (sipSound != null) sipSound.Play();
            if (fizz != null) fizz.Play();
            Kick(0.25f);
            Show();
            if (fill <= 0f) Finished();
        }

        private void Finished()
        {
            if (!_rewarded && wallet != null && capsReward > 0)
            {
                _rewarded = true;
                wallet._Add(capsReward);
            }
            if (returnTo != null) SendCustomEventDelayedSeconds(nameof(_ReturnEmpty), returnAfterSeconds);
        }

        /// Puts an empty bottle back in its machine (only if nobody is holding it).
        public void _ReturnEmpty()
        {
            if (returnTo == null || fill > 0f || !Networking.IsOwner(gameObject)) return;
            VRC_Pickup p = (VRC_Pickup)GetComponent(typeof(VRC_Pickup));
            if (p != null && p.IsHeld) { SendCustomEventDelayedSeconds(nameof(_ReturnEmpty), 5f); return; }
            if (!Networking.IsOwner(returnTo.gameObject)) Networking.SetOwner(Networking.LocalPlayer, returnTo.gameObject);
            returnTo.Return(gameObject);
        }

        private void OnEnable()
        {
            // back out of the machine: full again, and a new cap to earn
            if (refillWhenReturned && Utilities.IsValid(Networking.LocalPlayer) && Networking.IsOwner(gameObject) && fill <= 0f) { fill = 1f; RequestSerialization(); }
            _rewarded = false;
            _asleep = false;
            Show();
        }

        private float _shownFill = -1f;

        public override void OnDeserialization()
        {
            if (Mathf.Approximately(fill, _shownFill)) return;   // continuous sync calls this often: only redraw on change
            if (fill > 0f) _rewarded = false;
            Show();
        }

        private void Kick(float amount)
        {
            _vx += amount * slosh;
            _asleep = false;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 pos = transform.position;
            Vector3 vel = (pos - _lastPos) / dt;
            Vector3 acc = (vel - _lastVel) / dt;
            Vector3 fwd = transform.forward;
            float turn = Vector3.Angle(fwd, _lastFwd) / dt;
            _lastPos = pos;
            _lastVel = vel;
            _lastFwd = fwd;

            bool moving = acc.sqrMagnitude > 0.5f || turn > 20f;
            if (_asleep && !moving) return;
            _asleep = false;

            // the liquid lags behind the bottle: a push one way tips the surface the other way, then springs back
            float push = Mathf.Clamp(slosh * 0.02f, 0f, 0.1f);
            _vx += -acc.x * push * dt + Mathf.Clamp(turn, 0f, 720f) * 0.00002f * slosh;
            _vz += -acc.z * push * dt;
            float k = 60f, d = settle;
            _vx += (-k * _wx - d * _vx) * dt;
            _vz += (-k * _wz - d * _vz) * dt;
            _wx = Mathf.Clamp(_wx + _vx * dt, -1f, 1f);
            _wz = Mathf.Clamp(_wz + _vz * dt, -1f, 1f);

            if (!moving && Mathf.Abs(_wx) + Mathf.Abs(_wz) + Mathf.Abs(_vx) + Mathf.Abs(_vz) < 0.002f)
            {
                _wx = _wz = _vx = _vz = 0f;
                _asleep = true;
            }
            Show();
        }

        private void Show()
        {
            if (liquid == null || _block == null) return;
            _shownFill = fill;
            liquid.GetPropertyBlock(_block);
            _block.SetFloat(_idFill, fill);
            _block.SetFloat(_idWx, _wx);
            _block.SetFloat(_idWz, _wz);
            liquid.SetPropertyBlock(_block);
            if (fill != _shownFill)
            {
                _shownFill = fill;
                VRC_Pickup p = (VRC_Pickup)GetComponent(typeof(VRC_Pickup));
                if (p != null) p.UseText = fill > 0f ? "Sip (" + BaaBucksRules.SipsLeft(fill, sips) + " left)" : "Empty";
            }
        }
    }
}
