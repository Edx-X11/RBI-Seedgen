// RBI Atmos 1.1: editor menus for daylight, sky, day & night bakes, window light, foliage, lens rain, ticker, toasts.
// By Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;
using Object = UnityEngine.Object;
using RBI.Core;

namespace RBI.Atmos
{
    public static class RBIAtmosExtrasBuilder
    {
        private const string Folder = "Assets/EDX Assets/Atmos";
        private const string Gen = Folder + "/Generated";
        private const string Menu = "EDX Assets/Atmos/";

        private static void Folders() { AtmosFolders.Ensure(Gen); }

        private static Vector3 Here() { return SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero; }

        private static Material Mat(string name, string shader)
        {
            Folders();
            string path = Gen + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            Shader s = Shader.Find(shader);
            if (s == null) { Debug.LogWarning("[RBI Atmos] " + shader + " didn't compile: check the Console."); s = Shader.Find("Standard"); }
            m = new Material(s) { enableInstancing = true };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static void Done(GameObject go, string message)
        {
            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
            Debug.Log("[RBI Atmos] " + message);
        }

        private static void AddListener(RBIWeather weather, UdonSharpBehaviour who)
        {
            if (weather == null || who == null) return;
            UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(who);
            var list = new List<UdonBehaviour>(weather.listeners ?? new UdonBehaviour[0]);
            if (!list.Contains(ub)) list.Add(ub);
            Undo.RecordObject(weather, "Weather listener");
            weather.listeners = list.ToArray();
            EditorUtility.SetDirty(weather);
        }

        // ---------------------------------------------------------------- daylight, sky and looks

        [MenuItem(Menu + "Create Daylight, Sky and Looks", false, 30)]
        public static void Daylight()
        {
            EDXUIKit.WhenReady("daylight", new Type[] { typeof(RBIDaylight) }, () =>
            {
                Light sun = null;
                foreach (Light l in Object.FindObjectsOfType<Light>()) if (l.type == LightType.Directional) { sun = l; break; }
                var root = new GameObject("RBI Daylight");
                Undo.RegisterCreatedObjectUndo(root, "Daylight");
                if (sun == null)
                {
                    sun = new GameObject("Sun").AddComponent<Light>();
                    sun.type = LightType.Directional; sun.shadows = LightShadows.Soft;
                    sun.transform.SetParent(root.transform, false);
                }
                var moon = new GameObject("Moon").AddComponent<Light>();
                moon.type = LightType.Directional; moon.shadows = LightShadows.None; moon.color = new Color(0.62f, 0.72f, 0.95f); moon.intensity = 0.3f;
                moon.transform.SetParent(root.transform, false);

                Material sky = Mat("RBI Sky", "RBI/Atmos/Sky");
                RenderSettings.skybox = sky;
                RenderSettings.sun = sun;

                var dl = root.AddUdonSharpComponent<RBIDaylight>();
                dl.sun = sun; dl.moon = moon;
                dl.sunIntensity = sun.intensity > 0f ? sun.intensity : 1.2f;
                dl.weather = Object.FindObjectOfType<RBIWeather>();
                dl.moveSun = sun.lightmapBakeType != LightmapBakeType.Baked;

                // The looks panel: eight moods, synced.
                var canvas = EDXUIKit.Canvas(root.scene, "Looks Panel", 760, 330, 0.001f);
                canvas.transform.SetParent(root.transform, false);
                canvas.transform.position = Here() + Vector3.up * 1.4f;
                EDXUIKit.Img(canvas, "Back", 0, 0, 760, 330, EDXUIKit.Panel, false, EDXUIKit.PanelMaterial("Looks Panel", 0.08f, 0.01f));
                EDXUIKit.Txt(canvas, "Title", 28, 16, 400, 50, "The look", 34, EDXUIKit.Blush, TextAnchor.MiddleLeft, FontStyle.Bold);
                dl.lookLabel = EDXUIKit.Txt(canvas, "Now", 400, 16, 330, 50, "Natural", 28, EDXUIKit.Ink, TextAnchor.MiddleRight);
                UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(dl);
                for (int i = 0; i < LookRules.Count; i++)
                {
                    Text t; Image im;
                    EDXUIKit.Btn(canvas, "Look " + i, 28 + (i % 4) * 180, 90 + (i / 4) * 110, 165, 95, LookRules.Name(i), 26, ub, "_Look" + i, out t, out im);
                }
                EditorUtility.SetDirty(dl);
                Done(root, "Daylight made: the sun follows the real sky over Glasgow (change Latitude), a 48-minute day cycle (change Mode for real time, "
                    + "real time shared by everyone, or a fixed hour), the RBI Sky with clouds, and a looks panel."
                    + (dl.weather != null ? " Linked to your RBI Weather." : "")
                    + (!dl.moveSun ? " Your sun is baked, so it isn't moved: use Day & Night Bakes and Window Light for a moving day." : ""));
            });
        }

        // ---------------------------------------------------------------- day & night bakes

        public class BakesWindow : EditorWindow
        {
            [SerializeField] private GameObject[] dayLights = new GameObject[0], duskLights = new GameObject[0], nightLights = new GameObject[0];
            private Vector2 scroll;
            private const string BakeFolder = Gen + "/Bakes";

            [MenuItem(Menu + "Day & Night Bakes...", false, 31)]
            public static void Open() { GetWindow<BakesWindow>(true, "RBI Day & Night Bakes", true).minSize = new Vector2(420, 520); }

            private static bool Bakery() { return Type.GetType("ftRenderLightmap, Assembly-CSharp-Editor") != null || Type.GetType("ftRenderLightmap, BakeryEditorAssembly") != null; }

            private void OnGUI()
            {
                scroll = EditorGUILayout.BeginScrollView(scroll);
                EditorGUILayout.LabelField("Baked light that changes with the time of day", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("1. Put your night lights (lamps, neon, screens) under one object and your daylight (the sun, sky light) under another, and list them below.\n"
                    + "2. Switch to Night, bake (Unity or Bakery), then Save as Night.\n3. Optional: switch to Dusk, bake, Save as Dusk.\n"
                    + "4. Switch to Day and bake last: the day bake stays in the scene.\n5. Make Day-Night Materials.\n\n"
                    + "Don't move static objects or change lightmap settings between the bakes, so every bake lines up.", MessageType.Info);
                EditorGUILayout.LabelField(Bakery() ? "Bakery found: bake with Bakery as usual." : "Bakery not found: Unity's lightmapper works too.", EditorStyles.miniLabel);
                var so = new SerializedObject(this);
                EditorGUILayout.PropertyField(so.FindProperty("dayLights"), true);
                EditorGUILayout.PropertyField(so.FindProperty("duskLights"), true);
                EditorGUILayout.PropertyField(so.FindProperty("nightLights"), true);
                so.ApplyModifiedProperties();
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Switch to Night")) Switch(nightLights);
                if (GUILayout.Button("Switch to Dusk")) Switch(duskLights);
                if (GUILayout.Button("Switch to Day")) Switch(dayLights);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.Space();
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Save as Night", GUILayout.Height(28))) Save("Night");
                if (GUILayout.Button("Save as Dusk", GUILayout.Height(28))) Save("Dusk");
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.LabelField("Saved: night " + Count("Night") + ", dusk " + Count("Dusk") + " lightmap(s). In the scene now: " + LightmapSettings.lightmaps.Length + ".");
                EditorGUILayout.Space();
                if (GUILayout.Button("Make Day-Night Materials", GUILayout.Height(34))) Apply();
                EditorGUILayout.EndScrollView();
            }

            private void Switch(GameObject[] on)
            {
                foreach (var g in dayLights) if (g != null) { Undo.RecordObject(g, "Switch lights"); g.SetActive(on == dayLights); }
                foreach (var g in duskLights) if (g != null) { Undo.RecordObject(g, "Switch lights"); g.SetActive(on == duskLights); }
                foreach (var g in nightLights) if (g != null) { Undo.RecordObject(g, "Switch lights"); g.SetActive(on == nightLights); }
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            }

            private static int Count(string slot)
            {
                string f = BakeFolder + "/" + slot;
                if (!AssetDatabase.IsValidFolder(f)) return 0;
                return AssetDatabase.FindAssets("t:Texture2D", new[] { f }).Length;
            }

            private static string Slot(string slot, int i) { return BakeFolder + "/" + slot + "/Lightmap-" + i; }

            private static void Save(string slot)
            {
                Folders();
                AtmosFolders.Ensure(BakeFolder + "/" + slot);
                foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { BakeFolder + "/" + slot })) AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(g));
                var maps = LightmapSettings.lightmaps;
                if (maps.Length == 0) { EditorUtility.DisplayDialog("RBI Day & Night", "There's no bake in the scene yet: bake first, then save.", "OK"); return; }
                int saved = 0;
                for (int i = 0; i < maps.Length; i++)
                {
                    Texture2D tex = maps[i].lightmapColor;
                    if (tex == null) continue;
                    string from = AssetDatabase.GetAssetPath(tex);
                    string to = Slot(slot, i) + Path.GetExtension(from);
                    if (AssetDatabase.CopyAsset(from, to)) saved++;
                }
                // Remember where every object sat in the bake, to warn if the next bake moves things.
                var sb = new System.Text.StringBuilder();
                foreach (Renderer r in Object.FindObjectsOfType<Renderer>())
                    if (r.lightmapIndex >= 0 && r.lightmapIndex < 65534) sb.AppendLine(GlobalObjectId.GetGlobalObjectIdSlow(r) + "|" + r.lightmapIndex + "|" + r.lightmapScaleOffset.ToString("F5"));
                File.WriteAllText(BakeFolder + "/" + slot + "/layout.txt", sb.ToString());
                AssetDatabase.Refresh();
                Debug.Log("[RBI Atmos] Saved " + saved + " lightmap(s) as " + slot + ".");
            }

            private static Dictionary<string, string> Layout(string slot)
            {
                var d = new Dictionary<string, string>();
                string p = BakeFolder + "/" + slot + "/layout.txt";
                if (!File.Exists(p)) return d;
                foreach (string line in File.ReadAllLines(p)) { int k = line.IndexOf('|'); if (k > 0) d[line.Substring(0, k)] = line.Substring(k + 1); }
                return d;
            }

            private static Texture2D Load(string slot, int i)
            {
                foreach (string ext in new[] { ".exr", ".png", ".hdr", ".tga" })
                {
                    var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Slot(slot, i) + ext);
                    if (t != null) return t;
                }
                return null;
            }

            private static void Apply()
            {
                if (Count("Night") == 0) { EditorUtility.DisplayDialog("RBI Day & Night", "Save a night bake first.", "OK"); return; }
                var night = Layout("Night");
                int moved = 0, made = 0, changed = 0;
                var variants = new Dictionary<string, Material>();
                foreach (Renderer r in Object.FindObjectsOfType<Renderer>())
                {
                    if (r.lightmapIndex < 0 || r.lightmapIndex >= 65534) continue;
                    string mine;
                    if (night.TryGetValue(GlobalObjectId.GetGlobalObjectIdSlow(r).ToString(), out mine) && mine != r.lightmapIndex + "|" + r.lightmapScaleOffset.ToString("F5")) moved++;
                    Texture2D n = Load("Night", r.lightmapIndex), d = Load("Dusk", r.lightmapIndex);
                    if (n == null) continue;
                    var mats = r.sharedMaterials;
                    bool any = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        Material src = mats[i];
                        if (src == null) continue;
                        string key = src.name + "#" + r.lightmapIndex;
                        Material v;
                        if (!variants.TryGetValue(key, out v))
                        {
                            string path = Gen + "/Bakes/" + src.name + " (day-night " + r.lightmapIndex + ").mat";
                            v = AssetDatabase.LoadAssetAtPath<Material>(path);
                            if (v == null)
                            {
                                v = new Material(Shader.Find("RBI/Atmos/Day-Night Lit")) { enableInstancing = true };
                                foreach (string tp in new[] { "_MainTex", "_BumpMap", "_EmissionMap" })
                                    if (src.HasProperty(tp)) { v.SetTexture(tp, src.GetTexture(tp)); v.SetTextureScale(tp, src.GetTextureScale(tp)); v.SetTextureOffset(tp, src.GetTextureOffset(tp)); }
                                foreach (string cp in new[] { "_Color", "_EmissionColor" }) if (src.HasProperty(cp)) v.SetColor(cp, src.GetColor(cp));
                                foreach (string fp in new[] { "_Glossiness", "_Metallic" }) if (src.HasProperty(fp)) v.SetFloat(fp, src.GetFloat(fp));
                                AssetDatabase.CreateAsset(v, path);
                                made++;
                            }
                            v.SetTexture("_NightLightmap", n);
                            v.SetTexture("_DuskLightmap", d);
                            v.SetFloat("_HasDusk", d != null ? 1f : 0f);
                            EditorUtility.SetDirty(v);
                            variants[key] = v;
                        }
                        if (src.shader.name != "RBI/Atmos/Day-Night Lit") { mats[i] = v; any = true; }
                    }
                    if (any) { Undo.RecordObject(r, "Day-night materials"); r.sharedMaterials = mats; changed++; }
                }
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                string msg = changed + " renderer(s) now blend day and night (" + made + " new material(s), one per material and lightmap).";
                if (moved > 0) msg += "\n\n" + moved + " object(s) sit differently in this bake than in the night bake, so their light won't line up. Re-bake night and day without moving things.";
                EditorUtility.DisplayDialog("RBI Day & Night", msg, "OK");
            }
        }

        // ---------------------------------------------------------------- window light

        public class WindowLightWindow : EditorWindow
        {
            private Transform window;
            [SerializeField] private Renderer[] receivers = new Renderer[0];
            private int panesX = 2, panesY = 2;

            [MenuItem(Menu + "Window Light...", false, 32)]
            public static void Open() { GetWindow<WindowLightWindow>(true, "RBI Window Light", true).minSize = new Vector2(380, 300); }

            private void OnGUI()
            {
                EditorGUILayout.HelpBox("Pick the window (a quad or flat box: its scale is its size) and the floor, walls and furniture the sunlight should fall on. "
                    + "Each gets a lit overlay that moves with RBI Daylight.", MessageType.Info);
                window = (Transform)EditorGUILayout.ObjectField("Window", window, typeof(Transform), true);
                var so = new SerializedObject(this);
                EditorGUILayout.PropertyField(so.FindProperty("receivers"), true);
                so.ApplyModifiedProperties();
                panesX = EditorGUILayout.IntSlider("Panes across", panesX, 1, 8);
                panesY = EditorGUILayout.IntSlider("Panes up", panesY, 1, 8);
                GUI.enabled = window != null && receivers.Length > 0;
                if (GUILayout.Button("Make Window Light", GUILayout.Height(30))) Make();
                GUI.enabled = true;
            }

            private void Make()
            {
                Folders();
                var m = new Material(Shader.Find("RBI/Atmos/Window Light")) { enableInstancing = true };
                Vector3 s = window.lossyScale;
                m.SetVector("_WinCentre", window.position);
                m.SetVector("_WinRight", window.right * Mathf.Abs(s.x) * 0.5f);
                m.SetVector("_WinUp", window.up * Mathf.Abs(s.y) * 0.5f);
                m.SetFloat("_PanesX", panesX); m.SetFloat("_PanesY", panesY);
                AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath(Gen + "/RBI Window Light (" + window.name + ").mat"));
                int n = 0;
                foreach (Renderer r in receivers)
                {
                    var mf = r != null ? r.GetComponent<MeshFilter>() : null;
                    if (mf == null || mf.sharedMesh == null) continue;
                    var go = new GameObject("Window Light (" + window.name + ")");
                    Undo.RegisterCreatedObjectUndo(go, "Window light");
                    go.transform.SetParent(r.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = m;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                    n++;
                }
                EditorSceneManager.MarkSceneDirty(window.gameObject.scene);
                Debug.Log("[RBI Atmos] Window light from " + window.name + " on " + n + " surface(s). Move the window? Run this again.");
            }
        }

        // ---------------------------------------------------------------- foliage

        [MenuItem(Menu + "Make Selected Foliage", false, 33)]
        private static void Foliage()
        {
            Folders();
            int n = 0;
            foreach (GameObject go in Selection.gameObjects)
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        Material src = mats[i];
                        if (src == null || src.shader.name == "RBI/Atmos/Foliage") continue;
                        string path = Gen + "/" + src.name + " (foliage).mat";
                        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (m == null)
                        {
                            m = new Material(Shader.Find("RBI/Atmos/Foliage")) { enableInstancing = true };
                            if (src.HasProperty("_MainTex")) m.SetTexture("_MainTex", src.GetTexture("_MainTex"));
                            if (src.HasProperty("_Color")) m.SetColor("_Color", src.GetColor("_Color"));
                            m.SetFloat("_Height", Mathf.Max(0.2f, r.bounds.size.y));
                            AssetDatabase.CreateAsset(m, path);
                        }
                        mats[i] = m;
                    }
                    Undo.RecordObject(r, "Foliage");
                    r.sharedMaterials = mats;
                    n++;
                }
            if (Object.FindObjectOfType<RBIFoliagePush>() == null) CreatePush();
            Debug.Log("[RBI Atmos] " + n + " renderer(s) now sway and bend. Plant height is set from each one's size; tweak it on the material.");
        }

        [MenuItem(Menu + "Create Foliage Push", false, 34)]
        private static void CreatePush()
        {
            EDXUIKit.WhenReady("foliage push", new Type[] { typeof(RBIFoliagePush) }, () =>
            {
                var go = new GameObject("RBI Foliage Push");
                Undo.RegisterCreatedObjectUndo(go, "Foliage push");
                go.AddUdonSharpComponent<RBIFoliagePush>();
                Done(go, "Foliage push made: plants bend away from you and the three nearest players.");
            });
        }

        // ---------------------------------------------------------------- lens rain

        [MenuItem(Menu + "Create Lens Rain", false, 35)]
        private static void LensRain()
        {
            EDXUIKit.WhenReady("lens rain", new Type[] { typeof(RBILensRain) }, () =>
            {
                var go = new GameObject("RBI Lens Rain");
                Undo.RegisterCreatedObjectUndo(go, "Lens rain");
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = "Lens";
                q.transform.SetParent(go.transform, false);
                q.transform.localScale = new Vector3(0.36f, 0.24f, 1f);
                var r = q.GetComponent<Renderer>();
                r.sharedMaterial = Mat("RBI Lens Rain", "RBI/Atmos/Lens Rain");
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                var lr = go.AddUdonSharpComponent<RBILensRain>();
                lr.lens = r;
                lr.weather = Object.FindObjectOfType<RBIWeather>();
                EditorUtility.SetDirty(lr);
                Done(go, "Lens rain made" + (lr.weather == null ? ": set its Weather." : ".") + " Off in VR by default (tick In VR to change that).");
            });
        }

        // ---------------------------------------------------------------- ticker

        [MenuItem(Menu + "Create Ticker", false, 36)]
        private static void Ticker()
        {
            EDXUIKit.WhenReady("the ticker", new Type[] { typeof(RBITicker) }, () =>
            {
                var scene = EditorSceneManager.GetActiveScene();
                var root = EDXUIKit.Canvas(scene, "RBI Ticker", 1400, 260, 0.001f);
                Undo.RegisterCreatedObjectUndo(root, "Ticker");
                root.transform.position = Here() + Vector3.up * 2f;
                EDXUIKit.Img(root, "Board", 0, 0, 1400, 140, EDXUIKit.Night, false);
                var view = EDXUIKit.Rect(root, "View", 20, 20, 1360, 100);
                view.gameObject.AddComponent<RectMask2D>();
                var strip = EDXUIKit.Txt(view.gameObject, "Strip", 0, 0, 2000, 100, "", 72, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, false);
                strip.horizontalOverflow = HorizontalWrapMode.Overflow;
                strip.material = Mat("RBI LED Text", "RBI/Atmos/LED Text");
                var t = root.AddUdonSharpComponent<RBITicker>();
                UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(t);
                var input = EDXUIKit.Input(root, "Headline", 0, 160, 1000, 90, "Type a headline for everyone...", 34, ub, "_PostHeadline");
                Text lt; Image im;
                EDXUIKit.Btn(root, "Post", 1020, 160, 180, 90, "Post", 32, ub, "_PostHeadline", out lt, out im);
                EDXUIKit.Btn(root, "Clear", 1220, 160, 180, 90, "Clear", 32, ub, "_ClearHeadline", out lt, out im);
                t.strip = strip; t.view = view; t.headlineInput = input;
                t.weather = Object.FindObjectOfType<RBIWeather>();
                t.daylight = Object.FindObjectOfType<RBIDaylight>();
                t.broker = Object.FindObjectOfType<RBIDataBroker>();
                t.key = "atmos_ticker";
                EditorUtility.SetDirty(t);
                Done(root, "Ticker made: edit its lines ({time}, {weather}, {date}, {players} and {part}, like "this evening", fill in live). Keepers can post a headline for everyone.");
            });
        }

        // ---------------------------------------------------------------- toasts

        [MenuItem(Menu + "Create Toasts", false, 37)]
        private static void Toasts()
        {
            EDXUIKit.WhenReady("toasts", new Type[] { typeof(RBIToasts) }, () =>
            {
                var scene = EditorSceneManager.GetActiveScene();
                var root = new GameObject("RBI Toasts");
                Undo.RegisterCreatedObjectUndo(root, "Toasts");
                var canvas = EDXUIKit.Canvas(scene, "Toast", 700, 90, 0.0006f);
                canvas.transform.SetParent(root.transform, false);
                canvas.GetComponent<GraphicRaycaster>().enabled = false;
                var cg = canvas.AddComponent<CanvasGroup>();
                cg.interactable = false; cg.blocksRaycasts = false;
                EDXUIKit.Img(canvas, "Back", 0, 0, 700, 90, EDXUIKit.Panel, false, EDXUIKit.PanelMaterial("Toast", 0.5f, 0.02f));
                var text = EDXUIKit.Txt(canvas, "Text", 30, 0, 640, 90, "", 34, EDXUIKit.Ink, TextAnchor.MiddleCenter);
                var to = root.AddUdonSharpComponent<RBIToasts>();
                to.panel = canvas.transform; to.text = text; to.fade = cg;
                to.weather = Object.FindObjectOfType<RBIWeather>();
                AddListener(to.weather, to);
                EditorUtility.SetDirty(to);
                Done(root, "Toasts made: joins, leaves and weather changes pop up near the bottom of each player's view. Your scripts can call _Show(\"text\").");
            });
        }
    }
}

namespace RBI.Atmos
{
    internal static class AtmosFolders
    {
        public static void Ensure(string path)
        {
            string[] parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!UnityEditor.AssetDatabase.IsValidFolder(next)) UnityEditor.AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
#endif
