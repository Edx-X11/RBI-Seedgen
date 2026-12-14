// E_DX Studio: EDX Color Setter, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// A paint tool for VRChat worlds, in the spirit of the classic 2010 building-game paint tool: pick a colour (or a
// texture swatch) on the palette board, then click any paintable object (or aim the paint brush and pull the
// trigger) to paint it. Everyone sees the same colours, late joiners included. Undo takes back the last paint,
// Reset all puts everything back.
//
// Set up: EDX Assets > Studio > Create Color Setter makes the palette board and a brush. Select objects and use
// EDX Assets > Studio > Make Selected Paintable to add them (each gets an EDX Paint Target and a collider).
// Colours are set with a MaterialPropertyBlock on colorProperty ("_Color" for Standard, EDX Toon and most shaders),
// so materials are never copied or changed on disk; texture swatches swap the object's material.
//
// For your own scripts: setter._PaintTarget(index) paints with the current choice; setter.colors[index] is a
// target's colour (alpha 0: not painted). Listeners get _OnPainted. To keep the paint between visits, add
// RBIPersistentPaint (saved by E_DX Udon Core's Persistence Data Broker). With CommonRBI installed, an AccessControl
// can decide who may paint.
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;
using RBI.Core;

namespace RBI.Studio
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class EDXColorSetter : UdonSharpBehaviour
    {
        [Header("What can be painted")]
        public Renderer[] targets;
        [Tooltip("The colour property the targets' shader uses: _Color (Standard, EDX Toon) or _BaseColor, for example.")]
        public string colorProperty = "_Color";

        [Header("Palette")]
        public Color[] palette;
        [Tooltip("Optional: materials to paint with (textures, glass, toon...). Swatch buttons call _M0, _M1 ...")]
        public Material[] materialSwatches;
        public Image[] swatchFrames;          // the palette buttons' frames, to show which is chosen
        public Image currentPreview;
        public Text currentText;
        public Slider hueSlider, saturationSlider, valueSlider;
        public Image customSwatch;

        [Header("Rules")]
        [Tooltip("Only the instance owner can paint (everyone still sees it).")]
        public bool onlyInstanceOwner;
#if COMMON_RBI
        [Tooltip("Optional, with CommonRBI installed: only players this AccessControl lets in can paint.")]
        public RBI.AccessControl accessControl;
#endif

        [Header("Events")]
        public UdonBehaviour[] listeners;
        public string paintedEvent = "_OnPainted";

        // Synced paint: hidden in the Inspector because it's set in play. Public so other scripts can read it.
        [UdonSynced] [HideInInspector] public Color[] colors = new Color[0];
        [UdonSynced] [HideInInspector] public int[] materials = new int[0];   // -1: the object's own material
        [UdonSynced] [HideInInspector] public int undoIndex = -1;
        [UdonSynced] [HideInInspector] public Color undoColor;
        [UdonSynced] [HideInInspector] public int undoMaterial = -1;

        private Material[] _originals;
        private MaterialPropertyBlock _block;
        private int _chosenColor = 0;        // palette index, or -1 for the custom colour
        private int _chosenMaterial = -1;    // material swatch, or -1 to paint a colour
        private Color _custom = new Color(0.906f, 0.639f, 0.678f, 1f);

        private void Start()
        {
            int n = targets == null ? 0 : targets.Length;
            _block = new MaterialPropertyBlock();
            _originals = new Material[n];
            for (int i = 0; i < n; i++) if (targets[i] != null) _originals[i] = targets[i].sharedMaterial;
            if (colors == null || colors.Length != n) colors = new Color[n];
            if (materials == null || materials.Length != n)
            {
                materials = new int[n];
                for (int i = 0; i < n; i++) materials[i] = -1;
            }
            if (palette == null || palette.Length == 0) palette = DefaultPalette();
            ApplyAll();
            ShowChoice();
        }

        // ---------------------------------------------------------------- choosing (local to each player)

        public void _P0() { ChooseColor(0); }  public void _P1() { ChooseColor(1); }  public void _P2() { ChooseColor(2); }
        public void _P3() { ChooseColor(3); }  public void _P4() { ChooseColor(4); }  public void _P5() { ChooseColor(5); }
        public void _P6() { ChooseColor(6); }  public void _P7() { ChooseColor(7); }  public void _P8() { ChooseColor(8); }
        public void _P9() { ChooseColor(9); }  public void _P10() { ChooseColor(10); } public void _P11() { ChooseColor(11); }
        public void _P12() { ChooseColor(12); } public void _P13() { ChooseColor(13); } public void _P14() { ChooseColor(14); }
        public void _P15() { ChooseColor(15); }
        public void _M0() { ChooseMaterial(0); } public void _M1() { ChooseMaterial(1); } public void _M2() { ChooseMaterial(2); }
        public void _M3() { ChooseMaterial(3); } public void _M4() { ChooseMaterial(4); } public void _M5() { ChooseMaterial(5); }
        public void _M6() { ChooseMaterial(6); } public void _M7() { ChooseMaterial(7); }

        /// The custom colour: chooses it, and follows the hue, saturation and value sliders.
        public void _Custom()
        {
            float h = hueSlider != null ? hueSlider.value : 0f, s = saturationSlider != null ? saturationSlider.value : 0.3f, v = valueSlider != null ? valueSlider.value : 0.9f;
            float[] rgb = ColorRules.HsvToRgb(h, s, v);
            _custom = new Color(rgb[0], rgb[1], rgb[2], 1f);
            if (customSwatch != null) customSwatch.color = _custom;
            _chosenColor = -1;
            _chosenMaterial = -1;
            ShowChoice();
        }

        private void ChooseColor(int i)
        {
            if (palette == null || i >= palette.Length) return;
            _chosenColor = i;
            _chosenMaterial = -1;
            ShowChoice();
        }

        private void ChooseMaterial(int i)
        {
            if (materialSwatches == null || i >= materialSwatches.Length || materialSwatches[i] == null) return;
            _chosenMaterial = i;
            ShowChoice();
        }

        private Color ChosenColor()
        {
            return _chosenColor < 0 ? _custom : palette[_chosenColor];
        }

        // ---------------------------------------------------------------- painting (synced)

        /// Paints target number index with this player's current choice. Called by paint targets and the brush.
        public void _PaintTarget(int index)
        {
            if (targets == null || index < 0 || index >= targets.Length) return;
            if (!MayPaint()) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            undoIndex = index;
            undoColor = colors[index];
            undoMaterial = materials[index];
            if (_chosenMaterial >= 0) { materials[index] = _chosenMaterial; colors[index] = new Color(0f, 0f, 0f, 0f); }
            else { materials[index] = -1; colors[index] = ChosenColor(); }
            Apply(index);
            RequestSerialization();
            EDXEvents.Send(listeners, paintedEvent);
        }

        public void _Undo()
        {
            if (undoIndex < 0 || targets == null || undoIndex >= targets.Length) return;
            if (!MayPaint()) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            colors[undoIndex] = undoColor;
            materials[undoIndex] = undoMaterial;
            Apply(undoIndex);
            undoIndex = -1;
            RequestSerialization();
        }

        public void _ResetAll()
        {
            if (!MayPaint()) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            for (int i = 0; i < colors.Length; i++) { colors[i] = new Color(0f, 0f, 0f, 0f); materials[i] = -1; }
            undoIndex = -1;
            ApplyAll();
            RequestSerialization();
        }

        public override void OnDeserialization()
        {
            ApplyAll();
        }

        /// Puts saved paint back (RBIPersistentPaint calls this on the keeper's machine) and syncs it.
        public void _RestorePaint(Color[] savedColors, int[] savedMaterials)
        {
            if (savedColors == null || savedMaterials == null) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
            for (int i = 0; i < colors.Length && i < savedColors.Length; i++) colors[i] = savedColors[i];
            for (int i = 0; i < materials.Length && i < savedMaterials.Length; i++) materials[i] = savedMaterials[i];
            undoIndex = -1;
            ApplyAll();
            RequestSerialization();
        }

        private bool MayPaint()
        {
            if (onlyInstanceOwner && !Networking.IsInstanceOwner) return false;
#if COMMON_RBI
            if (accessControl != null && !accessControl._LocalHasAccess()) return false;
#endif
            return true;
        }

        // ---------------------------------------------------------------- showing

        private void ApplyAll()
        {
            if (targets == null) return;
            for (int i = 0; i < targets.Length; i++) Apply(i);
        }

        private void Apply(int i)
        {
            Renderer r = targets[i];
            if (r == null || i >= colors.Length || i >= materials.Length) return;
            int m = materials[i];
            r.sharedMaterial = (m >= 0 && materialSwatches != null && m < materialSwatches.Length && materialSwatches[m] != null) ? materialSwatches[m] : _originals[i];
            _block.Clear();
            if (colors[i].a > 0f) _block.SetColor(colorProperty, colors[i]);
            r.SetPropertyBlock(_block);
        }

        private void ShowChoice()
        {
            if (swatchFrames != null)
                for (int i = 0; i < swatchFrames.Length; i++)
                    if (swatchFrames[i] != null) swatchFrames[i].enabled = i == _chosenColor && _chosenMaterial < 0;
            if (currentPreview != null) currentPreview.color = _chosenMaterial >= 0 ? Color.white : ChosenColor();
            if (currentText != null)
            {
                if (_chosenMaterial >= 0) currentText.text = "Painting with " + materialSwatches[_chosenMaterial].name;
                else
                {
                    Color c = ChosenColor();
                    currentText.text = "Painting with " + ColorRules.ToHex(c.r, c.g, c.b);
                }
            }
        }

        private Color[] DefaultPalette()
        {
            string[] hex = ColorRules.Palette();
            Color[] p = new Color[hex.Length];
            for (int i = 0; i < hex.Length; i++)
            {
                float[] rgb = ColorRules.ParseHex(hex[i]);
                p[i] = new Color(rgb[0], rgb[1], rgb[2], 1f);
            }
            return p;
        }
    }
}
