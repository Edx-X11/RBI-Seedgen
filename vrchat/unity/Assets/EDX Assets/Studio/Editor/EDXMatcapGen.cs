// E_DX Studio: EDX Matcap Gen, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//   EDX Assets > Studio > Matcap Gen
// Makes matcap textures (a lit sphere: drop it in EDX Toon's Matcap slot, or any matcap shader) from a few colours
// and a light. Presets to start from; a live preview; saves a PNG set up as a clamped, sRGB texture.
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RBI.Studio
{
    public class EDXMatcapGen : EditorWindow
    {
        private Color _shade = new Color32(0x24, 0x13, 0x1B, 0xFF);
        private Color _base = new Color32(0xE7, 0xA3, 0xAD, 0xFF);
        private Color _highlight = new Color(1f, 0.92f, 0.95f, 1f);
        private Color _rim = new Color32(0xB9, 0xA0, 0xF0, 0xFF);
        private float _azimuth = -35f, _elevation = 40f, _shininess = 40f, _rimWidth = 3f, _rimStrength = 0.5f;
        private int _bands, _sizeIndex = 1;
        private readonly int[] _sizes = { 128, 256, 512, 1024 };
        private Texture2D _preview;

        [MenuItem("EDX Assets/Studio/Matcap Gen", false, 0)]
        public static void Open()
        {
            var w = GetWindow<EDXMatcapGen>("EDX Matcap Gen");
            w.minSize = new Vector2(360, 560);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Presets", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("E_DX Rose")) Preset(new Color32(0x24, 0x13, 0x1B, 255), new Color32(0xE7, 0xA3, 0xAD, 255), new Color(1f, 0.92f, 0.95f), new Color32(0xB9, 0xA0, 0xF0, 255), 40, 3, 0.5f, 0);
                if (GUILayout.Button("Rose Dawn")) Preset(new Color32(0xB8, 0x8A, 0x96, 255), new Color32(0xF6, 0xE7, 0xEA, 255), Color.white, new Color32(0xE7, 0xA3, 0xAD, 255), 25, 2.5f, 0.4f, 0);
                if (GUILayout.Button("Chrome")) Preset(new Color(0.05f, 0.05f, 0.07f), new Color(0.75f, 0.77f, 0.8f), Color.white, new Color(0.6f, 0.7f, 0.9f), 120, 2, 0.8f, 0);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Clay")) Preset(new Color(0.32f, 0.2f, 0.16f), new Color(0.85f, 0.62f, 0.5f), new Color(0.2f, 0.15f, 0.12f), new Color(0.3f, 0.2f, 0.18f), 8, 4, 0.2f, 0);
                if (GUILayout.Button("Toon")) Preset(new Color32(0x55, 0x30, 0x45, 255), new Color32(0xF3, 0xC1, 0xC9, 255), Color.white, new Color32(0xE7, 0xA3, 0xAD, 255), 60, 5, 0.6f, 2);
                if (GUILayout.Button("Neon")) Preset(new Color(0.02f, 0.01f, 0.05f), new Color(0.2f, 0.9f, 0.85f), new Color(1f, 0.6f, 1f), new Color(1f, 0.2f, 0.7f), 200, 1.5f, 1f, 0);
            }
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.Space();
            _base = EditorGUILayout.ColorField("Lit colour", _base);
            _shade = EditorGUILayout.ColorField("Shade colour", _shade);
            _highlight = EditorGUILayout.ColorField("Highlight", _highlight);
            _rim = EditorGUILayout.ColorField("Rim", _rim);
            _azimuth = EditorGUILayout.Slider("Light: round (°)", _azimuth, -180f, 180f);
            _elevation = EditorGUILayout.Slider("Light: up (°)", _elevation, -80f, 89f);
            _shininess = EditorGUILayout.Slider("Highlight sharpness", _shininess, 1f, 400f);
            _rimWidth = EditorGUILayout.Slider("Rim width (smaller is wider)", _rimWidth, 0.5f, 10f);
            _rimStrength = EditorGUILayout.Slider("Rim strength", _rimStrength, 0f, 1f);
            _bands = EditorGUILayout.IntSlider(new GUIContent("Toon bands", "0 for smooth"), _bands, 0, 4);
            _sizeIndex = EditorGUILayout.Popup("Size", _sizeIndex, new[] { "128", "256", "512", "1024" });
            if (EditorGUI.EndChangeCheck() || _preview == null) _preview = Make(128);

            Rect r = GUILayoutUtility.GetRect(200, 200, GUILayout.ExpandWidth(true));
            float side = Mathf.Min(r.width, r.height);
            EditorGUI.DrawRect(new Rect(r.x + (r.width - side) / 2f, r.y, side, side), new Color(0.09f, 0.05f, 0.07f));
            GUI.DrawTexture(new Rect(r.x + (r.width - side) / 2f, r.y, side, side), _preview, ScaleMode.ScaleToFit, true);
            if (GUILayout.Button("Save PNG...", GUILayout.Height(30))) Save();
        }

        private void Preset(Color shade, Color lit, Color hi, Color rim, float shine, float rimW, float rimS, int bands)
        {
            _shade = shade; _base = lit; _highlight = hi; _rim = rim; _shininess = shine; _rimWidth = rimW; _rimStrength = rimS; _bands = bands;
            _preview = null;
            Repaint();
        }

        private Texture2D Make(int size)
        {
            float az = _azimuth * Mathf.Deg2Rad, el = _elevation * Mathf.Deg2Rad;
            float[] light = { Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el) };
            float[] shade = { _shade.r, _shade.g, _shade.b }, lit = { _base.r, _base.g, _base.b }, hi = { _highlight.r, _highlight.g, _highlight.b };
            float[] rim = { _rim.r * _rimStrength, _rim.g * _rimStrength, _rim.b * _rimStrength };
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float[] p = StudioMath.MatcapPixel(x, y, size, shade, lit, hi, rim, light, _shininess, _rimWidth, _bands);
                    pixels[y * size + x] = new Color(p[0], p[1], p[2], p[3]);
                }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private void Save()
        {
            string path = EditorUtility.SaveFilePanelInProject("Save matcap", "EDX Matcap", "png", "Where to save the matcap?");
            if (string.IsNullOrEmpty(path)) return;
            Texture2D tex = Make(_sizes[_sizeIndex]);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.sRGBTexture = true;
                importer.SaveAndReimport();
            }
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
    }
}
#endif
