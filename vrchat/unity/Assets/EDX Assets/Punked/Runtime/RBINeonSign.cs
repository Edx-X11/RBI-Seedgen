// RBI Punked, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// A neon sign everyone switches together: click it (or a switch calling _Toggle) and its tubes stutter on like real
// neon warming up, then hold; or go off. 'Spell out' lights the tubes one after another. Late joiners see it as it is,
// without the stutter. Tubes use the RBI/Punked/Neon material; each gets its own seed so they flicker apart.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace RBI.Punked
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class RBINeonSign : UdonSharpBehaviour
    {
        [Tooltip("The tubes (or letters), in the order they light when spelling out.")]
        public Renderer[] tubes;
        public bool startOn = true;
        public bool spellOut = false;
        public float spellSeconds = 0.25f;
        public AudioSource buzz;
        public AudioSource clunk;
        public Light glowLight;

        public const int Everyone = 0, JustMe = 1, Keepers = 2;
        [Tooltip("Everyone: a click switches it for the whole instance. Just me: only for whoever clicks. Keepers: only the names below (or the instance owner if empty) can switch it, for everyone.")]
        [Range(0, 2)] public int whoCanSwitch = JustMe;
        public string[] keepers;

        [UdonSynced] [HideInInspector] public bool isOn = true;   // synced sign state
        private MaterialPropertyBlock _block;
        private int _idOn, _idSeed;
        private long _since;
        private bool _ready, _warming;
        private float _lightBase;

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            _idOn = VRCShader.PropertyToID("_On");
            _idSeed = VRCShader.PropertyToID("_Seed");
            if (glowLight != null) _lightBase = glowLight.intensity;
            for (int i = 0; tubes != null && i < tubes.Length; i++)
            {
                if (tubes[i] == null) continue;
                tubes[i].GetPropertyBlock(_block);
                _block.SetFloat(_idSeed, i * 7.31f + transform.position.x);
                tubes[i].SetPropertyBlock(_block);
            }
            if (Networking.IsOwner(gameObject)) isOn = startOn;
            if (whoCanSwitch == Keepers && !MayShare()) DisableInteractive = true;   // nothing to click for everyone else
            Show(isOn ? 1f : 0f, -1);
            if (buzz != null) buzz.mute = !isOn;
        }

        public override void Interact() { _Toggle(); }
        public void _Toggle() { Set(!isOn); }
        public void _On() { Set(true); }
        public void _Off() { Set(false); }

        private bool MayShare()
        {
            if (whoCanSwitch == Everyone) return true;
            VRCPlayerApi me = Networking.LocalPlayer;
            if (!Utilities.IsValid(me)) return false;
            if (keepers == null || keepers.Length == 0) return me.isInstanceOwner || me.isMaster;
            for (int i = 0; i < keepers.Length; i++) if (keepers[i] == me.displayName) return true;
            return false;
        }

        private void Set(bool on)
        {
            if (on == isOn) return;
            if (whoCanSwitch == JustMe) { _localOnly = true; isOn = on; _ready = true; Begin(); return; }
            if (!MayShare()) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            isOn = on;
            RequestSerialization();
            _ready = true;
            Begin();
        }

        private bool _localOnly;

        public override void OnDeserialization()
        {
            if (whoCanSwitch == JustMe && _localOnly) return;   // you've switched your own copy: others' clicks don't change it
            if (!_ready) { _ready = true; Show(isOn ? 1f : 0f, -1); if (buzz != null) buzz.mute = !isOn; return; }   // late joiner
            Begin();
        }

        private void Begin()
        {
            if (clunk != null) clunk.Play();
            if (buzz != null) buzz.mute = !isOn;
            if (!isOn) { _warming = false; Show(0f, -1); return; }
            _since = Networking.GetServerTimeInMilliseconds();
            if (!_warming) { _warming = true; SendCustomEventDelayedFrames(nameof(_Warm), 1); }
        }

        public void _Warm()
        {
            if (!isOn || tubes == null) { _warming = false; return; }
            long ms = Networking.GetServerTimeInMilliseconds() - _since;
            int lit = spellOut ? Mathf.FloorToInt(ms / (spellSeconds * 1000f)) : -1;
            bool done = PunkedRules.WarmUp(ms, 3) >= 1f && ms >= 1200 && (!spellOut || lit >= tubes.Length + 4);
            Show(done ? 1f : PunkedRules.WarmUp(spellOut ? ms - (ms / 1200) * 1200 : ms, 3), lit);
            if (done) { _warming = false; Show(1f, -1); return; }
            SendCustomEventDelayedFrames(nameof(_Warm), 2);
        }

        /// level for every tube; when 'lit' >= 0 only the first 'lit' tubes are on (spelling out).
        private void Show(float level, int lit)
        {
            for (int i = 0; tubes != null && i < tubes.Length; i++)
            {
                if (tubes[i] == null) continue;
                float v = lit >= 0 ? (i < lit ? (i == lit - 1 ? level : 1f) : 0f) : level;
                tubes[i].GetPropertyBlock(_block);
                _block.SetFloat(_idOn, v);
                tubes[i].SetPropertyBlock(_block);
            }
            if (glowLight != null) glowLight.intensity = _lightBase * level;
        }
    }
}
