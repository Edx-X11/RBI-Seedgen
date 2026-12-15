// E_DX Udon Core: editor UI kit, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Build world-space boards for VRChat from code, in the E_DX Rose style, the way every E_DX tool does:
//
//   GameObject root = EDXUIKit.Canvas(scene, "My Board", 1200, 800, 0.0015f);
//   EDXUIKit.Img(root, "Background", 0, 0, 1200, 800, EDXUIKit.Night, true, EDXUIKit.PanelMaterial("Panel"));
//   Text title = EDXUIKit.Txt(root, "Title", 40, 30, 600, 60, "Hello", 44, EDXUIKit.Rose, TextAnchor.MiddleLeft, FontStyle.Bold);
//   var script = root.AddUdonSharpComponent<MyBoard>();
//   EDXUIKit.Btn(root, "Go", 40, 700, 200, 70, "Go", 30, UdonSharpEditorUtility.GetBackingUdonBehaviour(script), "_Go", out _, out _);
//
// Positions are in canvas pixels from the top-left corner, y growing downwards. The canvas is set up the way
// VRChat needs it (Default layer so it can be clicked, VRC UI Shape, no keyboard navigation on buttons).
// Program assets and prefabs: EDXUIKit.WhenReady waits for UdonSharp to register new scripts, then runs your build.
#if UNITY_EDITOR
using System;
using System.IO;
using UdonSharp;
using UdonSharp.Compiler;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.Udon;
using Object = UnityEngine.Object;

namespace RBI.Core
{
    public static class EDXUIKit
    {
        // ---------------------------------------------------------------- E_DX Rose
        public static readonly Color Night = new Color32(0x16, 0x0C, 0x12, 0xFF);
        public static readonly Color Panel = new Color32(0x24, 0x13, 0x1B, 0xFF);
        public static readonly Color Raised = new Color32(0x33, 0x1A, 0x26, 0xFF);
        public static readonly Color Line = new Color32(0x4A, 0x27, 0x35, 0xFF);
        public static readonly Color Rose = new Color32(0xE7, 0xA3, 0xAD, 0xFF);
        public static readonly Color Blush = new Color32(0xF3, 0xC1, 0xC9, 0xFF);
        public static readonly Color Ink = new Color32(0xF1, 0xDF, 0xE3, 0xFF);
        public static readonly Color Dim = new Color32(0xB9, 0xA0, 0xA7, 0xFF);
        public static readonly Color Green = new Color32(0x8F, 0xD6, 0xA5, 0xFF);
        public static readonly Color Gold = new Color32(0xF0, 0xA3, 0x59, 0xFF);
        public static readonly Color Red = new Color32(0xEC, 0x7A, 0x98, 0xFF);
        public static readonly Color Lilac = new Color32(0xB9, 0xA0, 0xF0, 0xFF);

        public const string CoreFolder = "Assets/EDX Assets/Core";
        public const string MaterialFolder = CoreFolder + "/Materials";
        public const string ShaderName = "E_DX/Rose UI";

        private static Font _font;

        public static Font DefaultFont()
        {
            if (_font != null) return _font;
            try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (_font == null) { try { _font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
            return _font;
        }

        // ---------------------------------------------------------------- canvas and elements

        /// A world-space canvas set up for VRChat, w x h canvas pixels, metresPerPixel big.
        public static GameObject Canvas(UnityEngine.SceneManagement.Scene scene, string name, float w, float h, float metresPerPixel)
        {
            var root = new GameObject(name, typeof(RectTransform));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            root.layer = 0;   // Default: VRChat can't click the UI layer
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(w, h);
            rect.localScale = Vector3.one * metresPerPixel;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            // Glyphs are drawn at font size x this. 2 is sharp in VR; 10 drew a 44 pt letter at 440 px in every size
            // Best Fit tried, which overflowed Unity's font texture and dropped letters ("Welcoma n").
            root.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = TextPixelsPerUnit;
            root.AddComponent<GraphicRaycaster>();
            root.AddComponent<VRCUiShape>();
            return root;
        }

        /// A hidden EditorOnly child that records the layout version (VRChat strips EditorOnly objects from uploads).
        public static void MarkLayout(GameObject root, string version)
        {
            var marker = new GameObject("_EDX Layout " + version);
            marker.tag = "EditorOnly";
            marker.SetActive(false);
            marker.transform.SetParent(root.transform, false);
        }

        public static RectTransform Rect(GameObject parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static Image Img(GameObject parent, string name, float x, float y, float w, float h, Color color, bool raycast, Material material = null)
        {
            var img = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            if (material != null) img.material = material;
            return img;
        }

        public const float TextPixelsPerUnit = 2f;

        /// Fixes boards made before Udon Core 1.1.5, whose canvases drew text at 10x and lost letters: every world-space
        /// canvas in the open scenes drawing at more than 3x is set to 2x. Nothing else changes.
        [MenuItem("EDX Assets/Fix Missing Letters in World UI", false, 2)]
        public static void FixText()
        {
            int fixedCount = 0;
            foreach (var scaler in Object.FindObjectsOfType<CanvasScaler>(true))
            {
                var c = scaler.GetComponent<Canvas>();
                if (c == null || c.renderMode != RenderMode.WorldSpace || scaler.dynamicPixelsPerUnit <= 3f) continue;
                Undo.RecordObject(scaler, "Fix world UI text");
                scaler.dynamicPixelsPerUnit = TextPixelsPerUnit;
                EditorUtility.SetDirty(scaler);
                fixedCount++;
            }
            foreach (var t in Object.FindObjectsOfType<Text>(true))
            {
                if (!t.resizeTextForBestFit || t.resizeTextMinSize >= t.resizeTextMaxSize * 0.6f) continue;
                Undo.RecordObject(t, "Fix world UI text");
                t.resizeTextMinSize = Mathf.Max(10, Mathf.RoundToInt(t.resizeTextMaxSize * 0.6f));   // fewer sizes to draw
                EditorUtility.SetDirty(t);
            }
            if (fixedCount > 0) EditorSceneManager.MarkAllScenesDirty();
            Debug.Log(fixedCount > 0
                ? "[E_DX] Fixed " + fixedCount + " world UI canvas(es): text is drawn at " + TextPixelsPerUnit + "x now, so no more missing letters. Save the scene."
                : "[E_DX] No world UI needed fixing.");
        }

        public static Text Txt(GameObject parent, string name, float x, float y, float w, float h, string text, int size,
            Color color, TextAnchor align, FontStyle style = FontStyle.Normal, bool bestFit = true)
        {
            var t = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
            t.font = DefaultFont();
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = bestFit;
            t.resizeTextMinSize = Mathf.Max(10, Mathf.RoundToInt(size * 0.6f));   // fewer sizes for Best Fit to draw
            t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            t.supportRichText = false;   // player-typed text can't restyle the board
            return t;
        }

        /// A button whose OnClick calls eventName on target (Udon has no AddListener: this is a saved persistent call).
        public static Button Btn(GameObject parent, string name, float x, float y, float w, float h, string label, int size,
            UdonBehaviour target, string eventName, out Text labelText, out Image image, Material material = null)
        {
            image = Img(parent, name, x, y, w, h, Raised, true, material ?? PanelMaterial("Button"));
            var button = image.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };   // movement keys must not drive the UI
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.15f, 1.2f);
            colors.pressedColor = new Color(0.8f, 0.7f, 0.75f);
            colors.disabledColor = new Color(0.6f, 0.55f, 0.58f, 0.6f);
            button.colors = colors;
            if (target != null) UnityEventTools.AddStringPersistentListener(button.onClick, new UnityAction<string>(target.SendCustomEvent), eventName);
            labelText = Txt(image.gameObject, "Label", 0, 0, w, h, label, size, Ink, TextAnchor.MiddleCenter);
            return button;
        }

        /// A text box. In VRChat, clicking it opens the keyboard. endEditEvent runs when the player presses Enter.
        public static InputField Input(GameObject parent, string name, float x, float y, float w, float h, string placeholder, int size,
            UdonBehaviour target, string endEditEvent, int characterLimit = 120)
        {
            var bg = Img(parent, name, x, y, w, h, Panel, true, PanelMaterial("Field", 0.18f, 0.03f));
            var field = bg.gameObject.AddComponent<InputField>();
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            field.characterLimit = characterLimit;
            field.lineType = InputField.LineType.SingleLine;
            var text = Txt(bg.gameObject, "Text", 22, 0, w - 44, h, "", size, Ink, TextAnchor.MiddleLeft, FontStyle.Normal, false);
            text.supportRichText = false;
            var hint = Txt(bg.gameObject, "Placeholder", 22, 0, w - 44, h, placeholder, size, Dim, TextAnchor.MiddleLeft, FontStyle.Italic, false);
            field.textComponent = text;
            field.placeholder = hint;
            field.caretColor = Rose;
            field.selectionColor = new Color(Rose.r, Rose.g, Rose.b, 0.35f);
            if (target != null) UnityEventTools.AddStringPersistentListener(field.onEndEdit, new UnityAction<string>(target.SendCustomEvent), endEditEvent);
            HoldWhileTyping(field);
            return field;
        }

        /// Keeps the player still while they type in this box (desktop WASD would otherwise walk them off): an RBI
        /// Typing Hold on the box, held when it's selected and let go on Enter or when it's deselected.
        public static void HoldWhileTyping(InputField field)
        {
            var hold = field.gameObject.GetComponent<RBI.Core.RBITypingHold>();
            if (hold == null) hold = field.gameObject.AddUdonSharpComponent<RBI.Core.RBITypingHold>();
            UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(hold);
            if (ub == null) return;
            UnityEventTools.AddStringPersistentListener(field.onEndEdit, new UnityAction<string>(ub.SendCustomEvent), "_Release");
            var trigger = field.gameObject.GetComponent<EventTrigger>();
            if (trigger == null) trigger = field.gameObject.AddComponent<EventTrigger>();
            foreach (var pair in new[] { (EventTriggerType.Select, "_Hold"), (EventTriggerType.PointerClick, "_Hold"), (EventTriggerType.Deselect, "_Release") })
            {
                var entry = new EventTrigger.Entry { eventID = pair.Item1 };
                UnityEventTools.AddStringPersistentListener(entry.callback, new UnityAction<string>(ub.SendCustomEvent), pair.Item2);
                trigger.triggers.Add(entry);
            }
            EditorUtility.SetDirty(field.gameObject);
        }

        // ---------------------------------------------------------------- materials (E_DX/Rose UI)

        /// A rounded panel material, made once and reused by name (Assets/EDX Assets/Core/Materials/Panel <name>.mat).
        public static Material PanelMaterial(string name, float radius = 0.22f, float border = 0f, float glow = 0f, float scanlines = 0f, float vignette = 0f)
        {
            return MakeMaterial("Panel " + name, m =>
            {
                m.SetFloat("_Mode", 0f);
                m.SetFloat("_Radius", radius);
                m.SetFloat("_Border", border);
                m.SetColor("_BorderColor", Line);
                m.SetFloat("_Glow", glow);
                m.SetColor("_GlowColor", Rose);
                m.SetFloat("_Scanlines", scanlines);
                m.SetFloat("_Vignette", vignette);
            });
        }

        /// A ring material. Each ring needs its own (the fill is a material value), so give each a unique name.
        public static Material RingMaterial(string name, float thickness = 0.16f, float fill = 0f)
        {
            return MakeMaterial("Ring " + name, m =>
            {
                m.SetFloat("_Mode", 1f);
                m.SetFloat("_Thickness", thickness);
                m.SetColor("_TrackColor", Raised);
                m.SetFloat("_Fill", fill);
            });
        }

        private static Material MakeMaterial(string fileName, Action<Material> setUp)
        {
            string path = MaterialFolder + "/" + fileName + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogWarning("[EDX Assets] The " + ShaderName + " shader wasn't found; using Unity's default UI look.");
                return null;
            }
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
            {
                if (!AssetDatabase.IsValidFolder(CoreFolder)) return null;
                AssetDatabase.CreateFolder(CoreFolder, "Materials");
            }
            var material = new Material(shader) { name = fileName };
            setUp(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ---------------------------------------------------------------- UdonSharp program assets

        /// The script's program asset, made next to the .cs file if it's missing. Null until UdonSharp has registered it.
        public static UdonSharpProgramAsset EnsureProgramAsset(Type type)
        {
            var existing = UdonSharpEditorUtility.GetUdonSharpProgramAsset(type);
            if (existing != null) return existing;
            string scriptPath = ScriptPath(type);
            if (scriptPath == null) return null;
            string assetPath = Path.ChangeExtension(scriptPath, ".asset").Replace('\\', '/');
            if (AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(assetPath) == null)
            {
                var asset = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
                asset.sourceCsScript = AssetDatabase.LoadAssetAtPath<MonoScript>(scriptPath);
                AssetDatabase.CreateAsset(asset, assetPath);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("[EDX Assets] Made the UdonSharp program asset " + assetPath);
            }
            UdonSharpCompilerV1.CompileSync();
            return UdonSharpEditorUtility.GetUdonSharpProgramAsset(type);
        }

        public static string ScriptPath(Type type)
        {
            foreach (string guid in AssetDatabase.FindAssets(type.Name + " t:MonoScript"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                if (script != null && script.GetClass() == type) return path;
            }
            return null;
        }

        public static string FolderOf(Type type, string fallback)
        {
            string path = ScriptPath(type);
            return path == null ? fallback : Path.GetDirectoryName(path).Replace('\\', '/');
        }

        // ---------------------------------------------------------------- waiting for UdonSharp, then building

        private class Job { public Type[] types; public Action then; public double deadline; public double nudged; public int nudges; public string what; }
        private static Job _job;

        /// Runs then() once every type has a registered program asset (UdonSharp notices new ones a moment later).
        /// Gives up after 90 seconds with a message saying what to do.
        public static void WhenReady(string what, Type[] types, Action then)
        {
            if (AllReady(types)) { then(); return; }
            bool start = _job == null;
            _job = new Job { types = types, then = then, deadline = EditorApplication.timeSinceStartup + 90, what = what };
            if (start) EditorApplication.update += Tick;
            Debug.Log("[EDX Assets] Setting up " + what + " while UdonSharp gets ready; it finishes by itself.");
        }

        private static bool AllReady(Type[] types)
        {
            bool ok = true;
            foreach (Type t in types) ok &= EnsureProgramAsset(t) != null;
            return ok;
        }

        private static double _nextCheck;

        private static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (_job == null) { EditorApplication.update -= Tick; return; }
            if (now < _nextCheck || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            _nextCheck = now + 1;
            bool ready = true;
            foreach (Type t in _job.types) ready &= UdonSharpEditorUtility.GetUdonSharpProgramAsset(t) != null;
            if (ready)
            {
                Job done = _job;
                _job = null;
                EditorApplication.update -= Tick;
                done.then();
                return;
            }
            if (now > _job.deadline)
            {
                Debug.LogWarning("[EDX Assets] UdonSharp hasn't picked up " + _job.what + " yet. Select any UdonSharp program asset, click " +
                                 "'Compile All UdonSharp Programs' in the Inspector, then use the EDX Assets menu again.");
                _job = null;
                EditorApplication.update -= Tick;
                return;
            }
            if (_job.nudges < 3 && (_job.nudged == 0 || now - _job.nudged > 15))
            {
                _job.nudged = now;
                _job.nudges++;
                foreach (Type t in _job.types) EnsureProgramAsset(t);
            }
        }

        // ---------------------------------------------------------------- prefabs

        public static bool PrefabIsCurrent(string path, string layoutVersion)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return prefab != null && prefab.transform.Find("_EDX Layout " + layoutVersion) != null;
        }

        /// Builds in a hidden preview scene and saves it as a prefab. Saving over an existing prefab keeps its GUID,
        /// so copies already in scenes update too.
        public static bool BuildPrefab(string path, Func<UnityEngine.SceneManagement.Scene, GameObject> build)
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = build(preview);
                if (root == null) return false;
                bool saved;
                PrefabUtility.SaveAsPrefabAsset(root, path, out saved);
                if (!saved) { Debug.LogError("[EDX Assets] Couldn't save the prefab at " + path); return false; }
                Debug.Log("[EDX Assets] Saved the prefab " + path);
                return true;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        /// Places a linked copy of the prefab in front of the Scene view camera and selects it.
        public static GameObject PlacePrefab(string path, string undoName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(go, undoName);
            var view = SceneView.lastActiveSceneView;
            if (view != null)
            {
                Vector3 pos = view.pivot;
                pos.y = Mathf.Max(pos.y, 1.6f);
                go.transform.position = pos;
                Vector3 forward = view.camera != null ? view.camera.transform.forward : Vector3.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude > 0.001f) go.transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            }
            else
            {
                go.transform.position = new Vector3(0f, 1.6f, 2f);
            }
            if (Object.FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
            }
            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
            return go;
        }

        /// The usual "build the prefab if it's out of date, then place it" flow for an E_DX tool's menu item.
        public static void CreateTool(string what, Type[] types, string prefabPath, string layoutVersion,
            Func<UnityEngine.SceneManagement.Scene, GameObject> build, bool place)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("EDX Assets", "Leave Play Mode first.", "OK");
                return;
            }
            WhenReady(what, types, () =>
            {
                if (!PrefabIsCurrent(prefabPath, layoutVersion) && !BuildPrefab(prefabPath, build)) return;
                if (place) PlacePrefab(prefabPath, "Create " + what);
            });
        }

        // ---------------------------------------------------------------- menu

        [MenuItem("EDX Assets/Udon Core/Make Rose UI Materials", false, 50)]
        private static void MakeMaterials()
        {
            PanelMaterial("Button");
            PanelMaterial("Card", 0.1f, 0.006f);
            PanelMaterial("Glow", 0.1f, 0.006f, 0.6f);
            PanelMaterial("Screen", 0.04f, 0f, 0f, 0.6f, 0.7f);
            RingMaterial("Example", 0.16f, 0.42f);
            AssetDatabase.SaveAssets();
            var folder = AssetDatabase.LoadAssetAtPath<Object>(MaterialFolder);
            if (folder != null) { Selection.activeObject = folder; EditorGUIUtility.PingObject(folder); }
        }

        [MenuItem("EDX Assets/Udon Core/Help and Source (GitHub)", false, 51)]
        private static void Help()
        {
            Application.OpenURL("https://github.com/Edx-X11/RBI-Seedgen/wiki/Udon-Core");
        }
    }
}
#endif
