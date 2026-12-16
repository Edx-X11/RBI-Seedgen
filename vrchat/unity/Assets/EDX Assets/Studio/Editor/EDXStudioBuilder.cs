// E_DX Studio: editor menus, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//   EDX Assets > Studio > Create Color Setter          the palette board and a paint brush, as one prefab
//   EDX Assets > Studio > Make Selected Paintable      adds the selected objects to the Color Setter in the scene
//   EDX Assets > Studio > Make Sample Materials        a material for each E_DX Studio shader, to start from
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.Udon;
using Object = UnityEngine.Object;
using RBI.Core;

namespace RBI.Studio
{
    public static class EDXStudioBuilder
    {
        private const string LayoutVersion = "1";
        private const string StudioFolder = "Assets/EDX Assets/Studio";
        private const float W = 900f, H = 780f;

        private static string PrefabPath()
        {
            string runtime = EDXUIKit.FolderOf(typeof(EDXColorSetter), StudioFolder + "/Runtime");
            return System.IO.Path.GetDirectoryName(runtime).Replace('\\', '/') + "/EDX Color Setter.prefab";
        }

        [MenuItem("EDX Assets/Studio/Create Color Setter", false, 20)]
        [MenuItem("GameObject/EDX Assets/Color Setter", false, 14)]
        public static void CreateColorSetter()
        {
            EDXUIKit.CreateTool("the Color Setter", new Type[] { typeof(EDXColorSetter), typeof(EDXPaintBrush), typeof(EDXPaintTarget) },
                PrefabPath(), LayoutVersion, Build, true);
        }

        [MenuItem("EDX Assets/Studio/Make Selected Paintable", false, 21)]
        public static void MakePaintable()
        {
            var setter = Object.FindObjectOfType<EDXColorSetter>();
            if (setter == null)
            {
                EditorUtility.DisplayDialog("EDX Assets: Studio", "Add a Color Setter to the scene first (EDX Assets > Studio > Create Color Setter).", "OK");
                return;
            }
            EDXUIKit.WhenReady("paint targets", new Type[] { typeof(EDXPaintTarget) }, () =>
            {
                var list = new List<Renderer>(setter.targets ?? new Renderer[0]);
                int added = 0;
                foreach (GameObject go in Selection.gameObjects)
                {
                    var r = go.GetComponent<Renderer>();
                    if (r == null || list.Contains(r) || go.GetComponent<EDXPaintTarget>() != null) continue;
                    Undo.RecordObject(setter, "Make paintable");
                    if (go.GetComponent<Collider>() == null)
                    {
                        var mf = go.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null) Undo.AddComponent<MeshCollider>(go).sharedMesh = mf.sharedMesh;
                        else Undo.AddComponent<BoxCollider>(go);
                    }
                    var target = go.AddUdonSharpComponent<EDXPaintTarget>();
                    Undo.RegisterCreatedObjectUndo(UdonSharpEditorUtility.GetBackingUdonBehaviour(target), "Make paintable");
                    target.setter = setter;
                    target.index = list.Count;
                    list.Add(r);
                    EditorUtility.SetDirty(target);
                    added++;
                }
                setter.targets = list.ToArray();
                EditorUtility.SetDirty(setter);
                Debug.Log("[EDX Assets] " + added + " object(s) made paintable (" + list.Count + " in all). Objects need a renderer; colliders were added where missing.");
            });
        }

        [MenuItem("EDX Assets/Studio/Make Sample Materials", false, 22)]
        public static void SampleMaterials()
        {
            string folder = StudioFolder + "/Materials";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(StudioFolder, "Materials");
            string[,] list = { { "E_DX/Studio/Toon", "EDX Toon Rose" }, { "E_DX/Studio/Glass", "EDX Glass" }, { "E_DX/Studio/Water", "EDX Water" }, { "E_DX/Studio/Vape", "EDX Vape" } };
            Object last = null;
            for (int i = 0; i < list.GetLength(0); i++)
            {
                string path = folder + "/" + list[i, 1] + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) continue;
                var shader = Shader.Find(list[i, 0]);
                if (shader == null) { Debug.LogWarning("[EDX Assets] " + list[i, 0] + " didn't compile: check the Console for shader errors."); continue; }
                var m = new Material(shader);
                if (i == 0) m.SetColor("_Color", EDXUIKit.Rose);
                AssetDatabase.CreateAsset(m, path);
                last = m;
            }
            AssetDatabase.SaveAssets();
            if (last != null) EditorGUIUtility.PingObject(last);
        }

        private static GameObject Build(UnityEngine.SceneManagement.Scene scene)
        {
            var root = new GameObject("EDX Color Setter");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            EDXUIKit.MarkLayout(root, LayoutVersion);

            GameObject board = EDXUIKit.Canvas(scene, "Palette Board", W, H, 0.0012f);
            board.transform.SetParent(root.transform, false);
            EDXUIKit.Img(board, "Background", 0, 0, W, H, EDXUIKit.Night, true, EDXUIKit.PanelMaterial("Board", 0.05f, 0.004f, 0.5f));
            EDXUIKit.Txt(board, "Title", 40, 26, 500, 50, "EDX COLOR SETTER", 34, EDXUIKit.Rose, TextAnchor.MiddleLeft, FontStyle.Bold);

            var setter = board.AddUdonSharpComponent<EDXColorSetter>();
            UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(setter);
            if (ub == null || ub.programSource == null) { Object.DestroyImmediate(root); return null; }

            // 16 swatches: the E_DX palette, with a frame that shows the chosen one
            string[] hex = ColorRules.Palette();
            setter.palette = new Color[hex.Length];
            setter.swatchFrames = new Image[hex.Length];
            Material swatchMat = EDXUIKit.PanelMaterial("Swatch", 0.2f);
            for (int i = 0; i < hex.Length; i++)
            {
                float[] rgb = ColorRules.ParseHex(hex[i]);
                setter.palette[i] = new Color(rgb[0], rgb[1], rgb[2], 1f);
                float x = 40 + (i % 8) * 104, y = 96 + (i / 8) * 104;
                var frame = EDXUIKit.Img(board, "Chosen " + i, x - 6, y - 6, 104, 104, EDXUIKit.Ink, false, EDXUIKit.PanelMaterial("Swatch Frame", 0.2f));
                frame.enabled = i == 0;
                setter.swatchFrames[i] = frame;
                Text t; Image img;
                EDXUIKit.Btn(board, "Swatch " + i, x, y, 92, 92, "", 10, ub, "_P" + i, out t, out img, swatchMat);
                img.color = setter.palette[i];
            }

            // A custom colour from hue, saturation and value
            EDXUIKit.Txt(board, "Custom Heading", 40, 316, 400, 34, "Your own colour", 24, EDXUIKit.Dim, TextAnchor.MiddleLeft);
            setter.hueSlider = MakeSlider(board, "Hue", 40, 356, 0f, ub);
            setter.saturationSlider = MakeSlider(board, "Saturation", 40, 406, 0.35f, ub);
            setter.valueSlider = MakeSlider(board, "Value", 40, 456, 0.9f, ub);
            Text ct; Image ci;
            EDXUIKit.Btn(board, "Custom", 700, 356, 160, 140, "Use", 26, ub, "_Custom", out ct, out ci, swatchMat);
            ci.color = new Color(0.906f, 0.639f, 0.678f);
            setter.customSwatch = ci;

            // What's chosen, and the room's buttons
            setter.currentPreview = EDXUIKit.Img(board, "Current", 40, 530, 90, 90, EDXUIKit.Rose, false, swatchMat);
            setter.currentText = EDXUIKit.Txt(board, "Current Text", 150, 530, 700, 90, "", 28, EDXUIKit.Ink, TextAnchor.MiddleLeft);
            Text bt; Image bi;
            EDXUIKit.Btn(board, "Undo", 40, 650, 240, 86, "Undo", 30, ub, "_Undo", out bt, out bi);
            EDXUIKit.Btn(board, "Reset All", 300, 650, 240, 86, "Reset all", 30, ub, "_ResetAll", out bt, out bi);
            EDXUIKit.Txt(board, "Help", 560, 650, 300, 86, "Click a paintable object, or grab the brush", 20, EDXUIKit.Dim, TextAnchor.MiddleLeft);

            // The brush: a handle with a rose tip, to pick up
            var brush = GameObject.CreatePrimitive(PrimitiveType.Cube);
            brush.name = "EDX Paint Brush";
            brush.transform.SetParent(root.transform, false);
            brush.transform.localPosition = new Vector3(0.75f, -0.35f, -0.15f);
            brush.transform.localScale = new Vector3(0.03f, 0.03f, 0.24f);
            var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tip.name = "Tip";
            Object.DestroyImmediate(tip.GetComponent<Collider>());
            tip.transform.SetParent(brush.transform, false);
            tip.transform.localPosition = new Vector3(0f, 0f, 0.55f);
            tip.transform.localScale = new Vector3(1.6f, 1.6f, 0.2f);
            // What you see is a turned brush, as in Harborlight Loft: a lacquered handle swelling towards the ferrule, a
            // chrome ferrule, and the rose tip as the bristles. The box keeps the collider and the pickup but isn't drawn.
            brush.GetComponent<Renderer>().enabled = false;
            var model = new GameObject("Brush Model");
            model.transform.SetParent(brush.transform, false);
            model.transform.localScale = new Vector3(1f / 0.03f, 1f / 0.24f, 1f / 0.03f);       // back to metres inside the box (the mesh's y becomes the box's z)
            model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);                      // the turned profile runs along +y; point it down +z
            model.AddComponent<MeshFilter>().sharedMesh = BrushMesh();
            model.AddComponent<MeshRenderer>().sharedMaterials = new[] { BrushMat("EDX Brush Handle", new Color(0.12f, 0.08f, 0.1f), 0.8f, 0f), BrushMat("EDX Brush Ferrule", new Color(0.8f, 0.78f, 0.76f), 0.8f, 0.9f) };
            var body = brush.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var pickup = brush.AddComponent<VRCPickup>();
            pickup.AutoHold = VRC.SDKBase.VRC_Pickup.AutoHoldMode.Yes;
            pickup.UseText = "Paint";
            pickup.InteractionText = "Paint brush";
            var brushScript = brush.AddUdonSharpComponent<EDXPaintBrush>();
            brushScript.tip = tip.transform;
            EditorUtility.SetDirty(brushScript);

            EditorUtility.SetDirty(setter);
            return root;
        }

        /// The brush's turned handle (sub-mesh 0) and ferrule (sub-mesh 1), along +y from -0.12 m to 0.125 m. Each profile is
        /// traced with the outside on the right, so the faces point out.
        private static Mesh BrushMesh()
        {
            string folder = StudioFolder + "/Generated";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(StudioFolder, "Generated");
            string path = folder + "/EDX Paint Brush.asset";
            var have = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (have != null) return have;
            Vector2[][] parts =
            {
                new[] { new Vector2(0.001f, -0.12f), new Vector2(0.007f, -0.119f), new Vector2(0.009f, -0.11f), new Vector2(0.008f, -0.04f), new Vector2(0.011f, 0.06f), new Vector2(0.012f, 0.088f), new Vector2(0.001f, 0.09f) },
                new[] { new Vector2(0.012f, 0.086f), new Vector2(0.013f, 0.09f), new Vector2(0.013f, 0.12f), new Vector2(0.011f, 0.125f), new Vector2(0.001f, 0.125f) },
            };
            var v = new List<Vector3>(); var t = new List<int>[] { new List<int>(), new List<int>() };
            const int sides = 16;
            for (int k = 0; k < 2; k++)
            {
                int start = v.Count;
                foreach (Vector2 p in parts[k])
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = s / (float)sides * Mathf.PI * 2f;
                        v.Add(new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x));
                    }
                for (int i = 0; i + 1 < parts[k].Length; i++)
                    for (int s = 0; s < sides; s++)
                    {
                        int a0 = start + i * (sides + 1) + s, b0 = a0 + sides + 1;
                        t[k].AddRange(new[] { a0, b0, a0 + 1, a0 + 1, b0, b0 + 1 });
                    }
            }
            var m = new Mesh { name = "EDX Paint Brush" };
            m.SetVertices(v); m.subMeshCount = 2; m.SetTriangles(t[0], 0); m.SetTriangles(t[1], 1);
            m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material BrushMat(string name, Color c, float gloss, float metal)
        {
            string folder = StudioFolder + "/Generated";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(StudioFolder, "Generated");
            string path = folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Standard")) { color = c };
            m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", metal);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Slider MakeSlider(GameObject parent, string name, float x, float y, float value, UdonBehaviour target)
        {
            var go = DefaultControls.CreateSlider(new DefaultControls.Resources());
            go.name = name;
            go.layer = parent.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x + 140, -y);
            rt.sizeDelta = new Vector2(500, 36);
            EDXUIKit.Txt(parent, name + " Label", x, y, 130, 36, name, 22, EDXUIKit.Ink, TextAnchor.MiddleLeft);
            var slider = go.GetComponent<Slider>();
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.value = value;
            foreach (var img in go.GetComponentsInChildren<Image>()) img.color = img.name == "Fill" ? EDXUIKit.Rose : (img.name == "Handle" ? EDXUIKit.Ink : EDXUIKit.Raised);
            UnityEventTools.AddStringPersistentListener(slider.onValueChanged, new UnityAction<string>(target.SendCustomEvent), "_Custom");
            return slider;
        }
    }
}
#endif
