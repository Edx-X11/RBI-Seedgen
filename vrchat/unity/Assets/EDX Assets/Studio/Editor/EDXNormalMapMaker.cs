// E_DX Studio: EDX Normal Map Maker, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//   EDX Assets > Studio > Normal Map Maker   (or right-click a texture > EDX Assets > Make Normal Map)
// Turns any texture into a normal map: its brightness is read as height, smoothed if you like, and the slopes
// (Sobel filter) become an OpenGL-style normal map, which is what Unity uses. Saves "<name>_normal.png" next to
// the source, already set to Normal map. The source doesn't need Read/Write enabled.
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RBI.Studio
{
    public class EDXNormalMapMaker : EditorWindow
    {
        private Texture2D _source;
        private float _strength = 2f;
        private int _blur = 1;
        private bool _invert, _wrap = true;
        private int _maxSize = 2048;
        private Texture2D _preview;

        [MenuItem("EDX Assets/Studio/Normal Map Maker", false, 1)]
        public static void Open()
        {
            var w = GetWindow<EDXNormalMapMaker>("EDX Normal Map Maker");
            w.minSize = new Vector2(360, 520);
            if (Selection.activeObject is Texture2D t) w._source = t;
        }

        [MenuItem("Assets/EDX Assets/Make Normal Map", false, 2000)]
        private static void FromSelection()
        {
            Open();
        }

        [MenuItem("Assets/EDX Assets/Make Normal Map", true)]
        private static bool FromSelectionValid()
        {
            return Selection.activeObject is Texture2D;
        }

        private void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            _source = (Texture2D)EditorGUILayout.ObjectField("Source texture", _source, typeof(Texture2D), false);
            _strength = EditorGUILayout.Slider("Strength", _strength, 0.1f, 20f);
            _blur = EditorGUILayout.IntSlider(new GUIContent("Smoothing", "Blurs the height first: higher for softer, broader bumps"), _blur, 0, 8);
            _invert = EditorGUILayout.Toggle(new GUIContent("Dark is high", "Tick when the dark parts should stand out, like grout lines"), _invert);
            _wrap = EditorGUILayout.Toggle(new GUIContent("Tiling texture", "Edges wrap round, so a tiling texture stays seamless"), _wrap);
            _maxSize = EditorGUILayout.IntPopup("Largest size", _maxSize, new[] { "512", "1024", "2048", "4096" }, new[] { 512, 1024, 2048, 4096 });
            if (EditorGUI.EndChangeCheck()) _preview = null;

            if (_source == null)
            {
                EditorGUILayout.HelpBox("Pick a texture: a photo, a pattern or a height map.", MessageType.Info);
                return;
            }
            if (_preview == null) _preview = Make(256);
            Rect r = GUILayoutUtility.GetRect(200, 256, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(r, _preview, ScaleMode.ScaleToFit, false);
            if (GUILayout.Button("Save normal map", GUILayout.Height(30))) Save();
        }

        /// The source's pixels at up to maxSide, read through a RenderTexture so Read/Write isn't needed.
        private Color[] ReadPixels(int maxSide, out int w, out int h)
        {
            float scale = Mathf.Min(1f, maxSide / (float)Mathf.Max(_source.width, _source.height));
            w = Mathf.Max(1, Mathf.RoundToInt(_source.width * scale));
            h = Mathf.Max(1, Mathf.RoundToInt(_source.height * scale));
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(_source, rt);
            RenderTexture.active = rt;
            var readable = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            readable.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            readable.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Color[] pixels = readable.GetPixels();
            DestroyImmediate(readable);
            return pixels;
        }

        private Texture2D Make(int maxSide)
        {
            int w, h;
            Color[] src = ReadPixels(maxSide, out w, out h);
            float[] heights = new float[w * h];
            for (int i = 0; i < src.Length; i++)
            {
                float l = StudioMath.Luminance(src[i].r, src[i].g, src[i].b);
                heights[i] = _invert ? 1f - l : l;
            }
            // the smoothing radius follows the image size, so the preview looks like the saved file
            int blur = Mathf.RoundToInt(_blur * Mathf.Max(w, h) / 512f);
            if (_blur > 0) heights = StudioMath.Blur(heights, w, h, Mathf.Max(1, blur), _wrap);
            float[] rgb = StudioMath.NormalMap(heights, w, h, _strength * Mathf.Max(w, h) / 512f, _wrap);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false, true);
            var pixels = new Color[w * h];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]);
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private void Save()
        {
            string sourcePath = AssetDatabase.GetAssetPath(_source);
            string folder = string.IsNullOrEmpty(sourcePath) ? "Assets" : Path.GetDirectoryName(sourcePath).Replace('\\', '/');
            string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + _source.name + "_normal.png");
            EditorUtility.DisplayProgressBar("EDX Normal Map Maker", "Making the normal map...", 0.5f);
            try
            {
                Texture2D tex = Make(_maxSize);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                DestroyImmediate(tex);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            AssetDatabase.ImportAsset(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.wrapMode = _wrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            Debug.Log("[EDX Assets] Saved " + path + " as a normal map.");
        }
    }
}
#endif
