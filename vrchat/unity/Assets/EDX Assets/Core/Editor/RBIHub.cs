// E_DX Udon Core: RBI Hub, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// One window for every RBI / E_DX package in the project: EDX Assets > RBI Hub (or Tools > RBI Hub).
//   Start      a checklist for the world: what's set up, what's missing, one button to fix each
//   Packages   each installed package: what it does, its tools as buttons, and its pieces in this scene with
//              their settings right there, so you never hunt through menus or the hierarchy
//   Scene      every RBI piece in the open scene, searchable, with its settings
// It finds tools by itself (any menu under EDX Assets/), so packages added later show up without changes here.
// Opens once by itself the first time a package is imported.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RBI.Core
{
    public class RBIHub : EditorWindow
    {
        // ---------------------------------------------------------------- what we know about each package

        private class Pack
        {
            public string folder, title, ns, id, blurb, wiki;
            public Color accent;
            public Pack(string folder, string title, string ns, string id, string blurb, string wiki, Color accent)
            { this.folder = folder; this.title = title; this.ns = ns; this.id = id; this.blurb = blurb; this.wiki = wiki; this.accent = accent; }
        }

        private const string Wiki = "https://github.com/Edx-X11/RBI-Seedgen/wiki/";

        private static readonly Pack[] Packs =
        {
            new Pack("Core", "Udon Core", "RBI.Core", "com.edx-x11.udoncore", "The shared code under everything: daily seeds, hashes, random, noise, events, the Rose UI and saving between visits (Persistence).", Wiki + "Udon-Core", EDXUIKit.Rose),
            new Pack("Atmos", "Atmos", "RBI.Atmos", "com.edx-x11.atmos", "Weather, day and night, sky and clouds, baked day-to-night lighting (works with Bakery), window sunlight, swaying plants, a ticker and toasts.", Wiki + "Atmos", new Color32(0x3F, 0xA6, 0xA0, 0xFF)),
            new Pack("Punked", "Punked", "RBI.Punked", "com.edx-x11.punked", "A rainy neon city: windows with rooms behind them, holo ad pillars, neon signs from any words, wet streets and haze.", Wiki + "Punked", new Color32(0xE0, 0x40, 0x8F, 0xFF)),
            new Pack("Weathered", "Weathered", "RBI.Weathered", "com.edx-x11.weathered", "Age anything: chipped paint, rust, grime, peeling plaster and faded enamel on one slider, plus the Workshop build mode.", Wiki + "Weathered", new Color32(0xB0, 0x6A, 0x3A, 0xFF)),
            new Pack("Blocks", "Blocks & Cel", "RBI.Blocks", "com.edx-x11.blocks", "Block worlds from original pixel tiles, cel shading with outlines for any model, and floors that never visibly repeat.", Wiki + "Blocks-and-Cel", new Color32(0x8F, 0xD6, 0xA5, 0xFF)),
            new Pack("BaaBucks", "BaaBucks", "RBI.BaaBucks", "com.edx-x11.baabucks", "A fun currency shared across your worlds: drinks with sloshing liquid, a vending machine, caps, a gacha and daily streaks.", Wiki + "BaaBucks", EDXUIKit.Gold),
            new Pack("World Kit", "World Kit", "RBI.WorldKit", "com.edx-x11.worldkit", "27 ready pieces from the cosy world: doors, welcome guide, night mode, guestbook, tip jar, mirrors, lamps, seats and more.", Wiki + "World-Kit", EDXUIKit.Lilac),
            new Pack("World Tools", "World Tools", "RBI.WorldTools", "com.edx-x11.worldtools", "Editor helpers: LOD generator and fixer, room builder, light probe grid and a texture painter.", Wiki + "World-Tools", EDXUIKit.Blush),
            new Pack("Studio", "Studio", "RBI.Studio", "com.edx-x11.studio", "Toon, glass, water and vape shaders, a matcap maker, a normal-map maker and a synced paint tool.", Wiki + "Studio", EDXUIKit.Red),
            new Pack("Terrain", "Terrain", "RBI.TerrainImport", "com.edx-x11.terrain", "Real places from open map data: the hills, woods, roads, lochs and buildings of anywhere, as a Unity terrain.", Wiki + "Terrain", new Color32(0x7F, 0xA6, 0x5A, 0xFF)),
            new Pack("Seed Board", "Seed Board", "RBI.Seeds", "com.edx-x11.seedboard", "The Minecraft seed of the day on a board in your world, with phrase and random seeds to share.", Wiki + "Seed-Board", EDXUIKit.Green),
        };

        // ---------------------------------------------------------------- window

        [MenuItem("EDX Assets/RBI Hub", false, 0)]
        [MenuItem("Tools/RBI Hub")]
        public static void Open()
        {
            var w = GetWindow<RBIHub>(false, "RBI Hub", true);
            w.minSize = new Vector2(720, 460);
            w.Refresh();
        }

        [InitializeOnLoadMethod]
        private static void FirstImport()
        {
            const string key = "RBIHub.Welcomed.v1";
            if (EditorPrefs.GetBool(key, false)) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                EditorPrefs.SetBool(key, true);
                Open();
            };
        }

        private int _page;                       // 0 start, 1 scene, 2+ package index + 2
        private Vector2 _navScroll, _bodyScroll;
        private string _search = "";
        private readonly Dictionary<Object, bool> _open = new Dictionary<Object, bool>();
        private readonly Dictionary<Object, Editor> _editors = new Dictionary<Object, Editor>();
        private Dictionary<string, List<string>> _menus;   // package menu name -> item paths
        private List<Pack> _installed;
        private List<MonoBehaviour> _sceneItems;
        private double _nextScan;

        private void OnEnable()
        {
            Refresh();
            EditorSceneManager.sceneOpened += SceneOpened;
            EditorApplication.hierarchyChanged += Rescan;
        }

        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= Rescan;
            EditorSceneManager.sceneOpened -= SceneOpened;
            foreach (var e in _editors.Values) if (e != null) DestroyImmediate(e);
            _editors.Clear();
        }

        private void Rescan() { _nextScan = 0; }
        private void SceneOpened(UnityEngine.SceneManagement.Scene s, OpenSceneMode m) { Refresh(); }

        private void Refresh()
        {
            _menus = new Dictionary<string, List<string>>();
            foreach (MethodInfo m in TypeCache.GetMethodsWithAttribute<MenuItem>())
                foreach (MenuItem a in m.GetCustomAttributes(typeof(MenuItem), false))
                {
                    if (a.validate || a.menuItem == null || !a.menuItem.StartsWith("EDX Assets/")) continue;
                    string[] parts = a.menuItem.Split('/');
                    if (parts.Length < 3) continue;
                    List<string> list;
                    if (!_menus.TryGetValue(parts[1], out list)) _menus[parts[1]] = list = new List<string>();
                    if (!list.Contains(a.menuItem)) list.Add(a.menuItem);
                }
            _installed = Packs.Where(p => AssetDatabase.IsValidFolder("Assets/EDX Assets/" + p.folder)).ToList();
            _nextScan = 0;
            Repaint();
        }

        private void ScanScene()
        {
            if (EditorApplication.timeSinceStartup < _nextScan && _sceneItems != null) return;
            _nextScan = EditorApplication.timeSinceStartup + 2.0;
            _sceneItems = Object.FindObjectsOfType<MonoBehaviour>(true)
                .Where(b => b != null && b.GetType().Namespace != null && b.GetType().Namespace.StartsWith("RBI.") && (b.hideFlags & HideFlags.HideInHierarchy) == 0)
                .OrderBy(b => b.GetType().Namespace).ThenBy(b => b.name).ToList();
        }

        // ---------------------------------------------------------------- styles

        private GUIStyle _title, _sub, _navItem, _navOn, _card, _small, _chip, _good, _bad;
        private Texture2D _night, _panel, _raised;

        private static Texture2D Px(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        private void Styles()
        {
            if (_title != null && _night != null) return;
            _night = Px(EDXUIKit.Night); _panel = Px(EDXUIKit.Panel); _raised = Px(EDXUIKit.Raised);
            _title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 20, normal = { textColor = EDXUIKit.Blush } };
            _sub = new GUIStyle(EditorStyles.wordWrappedLabel) { fontSize = 12, normal = { textColor = EDXUIKit.Ink } };
            _small = new GUIStyle(EditorStyles.wordWrappedMiniLabel) { normal = { textColor = EDXUIKit.Dim } };
            _navItem = new GUIStyle(EditorStyles.label) { fontSize = 12, padding = new RectOffset(14, 6, 6, 6), normal = { textColor = EDXUIKit.Ink } };
            _navOn = new GUIStyle(_navItem) { fontStyle = FontStyle.Bold, normal = { textColor = EDXUIKit.Blush, background = _raised } };
            _card = new GUIStyle(EditorStyles.helpBox) { padding = new RectOffset(12, 12, 10, 10), margin = new RectOffset(0, 0, 4, 8), normal = { background = _panel } };
            _chip = new GUIStyle(EditorStyles.miniBoldLabel) { normal = { textColor = EDXUIKit.Night }, alignment = TextAnchor.MiddleCenter };
            _good = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = EDXUIKit.Green } };
            _bad = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = EDXUIKit.Gold } };
        }

        // ---------------------------------------------------------------- drawing

        private void OnGUI()
        {
            Styles();
            if (_menus == null) Refresh();
            ScanScene();
            EditorGUI.DrawRect(new Rect(0, 0, position.width, position.height), EDXUIKit.Night);

            EditorGUILayout.BeginHorizontal();
            // Navigation
            EditorGUILayout.BeginVertical(GUILayout.Width(190));
            GUILayout.Space(10);
            GUILayout.Label("  RBI Hub", _title);
            GUILayout.Label("    every E_DX package in one place", _small);
            GUILayout.Space(8);
            _navScroll = EditorGUILayout.BeginScrollView(_navScroll);
            Nav(0, "Start here");
            Nav(1, "In this scene (" + (_sceneItems != null ? _sceneItems.Count : 0) + ")");
            GUILayout.Space(6);
            GUILayout.Label("  Packages", _small);
            for (int i = 0; i < _installed.Count; i++) Nav(i + 2, _installed[i].title);
            foreach (string other in _menus.Keys.Where(k => !Packs.Any(p => MenuName(p) == k)).OrderBy(k => k))
                if (GUILayout.Button(other, _page == OtherPage(other) ? _navOn : _navItem)) _page = OtherPage(other);
            EditorGUILayout.EndScrollView();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Refresh", EditorStyles.miniButton)) Refresh();
            GUILayout.Space(6);
            EditorGUILayout.EndVertical();

            EditorGUI.DrawRect(new Rect(190, 0, 1, position.height), EDXUIKit.Line);

            // Body
            EditorGUILayout.BeginVertical();
            _bodyScroll = EditorGUILayout.BeginScrollView(_bodyScroll);
            GUILayout.Space(10);
            if (_page == 0) StartPage();
            else if (_page == 1) ScenePage();
            else if (_page - 2 < _installed.Count) PackPage(_installed[_page - 2]);
            else OtherPackPage();
            GUILayout.Space(10);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }

        private void Nav(int page, string label)
        {
            if (GUILayout.Button(label, _page == page ? _navOn : _navItem)) { _page = page; _bodyScroll = Vector2.zero; }
        }

        private int OtherPage(string menu) { return 1000 + Math.Abs(menu.GetHashCode() % 100000); }

        private static string MenuName(Pack p)
        {
            switch (p.folder)
            {
                case "Core": return "Udon Core";
                case "Blocks": return "Blocks & Cel";
                default: return p.folder;
            }
        }

        // ---------------------------------------------------------------- start page

        private struct Check
        {
            public string title, why, fixLabel;
            public Func<bool> done;
            public Action fix;
            public bool optional;
        }

        private static Type Find(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(fullName, false);
                if (t != null) return t;
            }
            return null;
        }

        private static bool InScene(string typeName)
        {
            Type t = Find(typeName);
            return t != null && Object.FindObjectOfType(t, true) != null;
        }

        private static Action Menu(string path) { return () => EditorApplication.ExecuteMenuItem(path); }

        private List<Check> Checks()
        {
            var list = new List<Check>();
            list.Add(new Check
            {
                title = "VRChat world descriptor",
                why = "Every VRChat world needs one: it sets the spawn point and lets the SDK upload the scene.",
                done = () => InScene("VRC.SDK3.Components.VRCSceneDescriptor"),
                fixLabel = "Open VRChat SDK",
                fix = Menu("VRChat SDK/Show Control Panel"),
            });
            list.Add(new Check
            {
                title = "Saving between visits",
                why = "An RBI Data Broker lets the world remember things (moved furniture, switches, the Workshop room, the age of the world, ticker headlines).",
                done = () => InScene("RBI.Core.RBIDataBroker"),
                fixLabel = "Add a Data Broker",
                fix = Menu("EDX Assets/Udon Core/Persistence/Create Data Broker"),
                optional = true,
            });
            if (Find("RBI.Atmos.RBIWeather") != null)
                list.Add(new Check
                {
                    title = "Weather",
                    why = "Rain, storms, snow and fog for the whole world. Shaders from every package (wet streets, windows, blocks, plants) react to it.",
                    done = () => InScene("RBI.Atmos.RBIWeather"),
                    fixLabel = "Add weather",
                    fix = Menu("EDX Assets/Atmos/Create Weather"),
                    optional = true,
                });
            if (Find("RBI.Atmos.RBIDaylight") != null)
                list.Add(new Check
                {
                    title = "Day, night and sky",
                    why = "A sun that follows the real sky, a sky with clouds, and moods. Day-Night Lit, Window Light and the ticker use it.",
                    done = () => InScene("RBI.Atmos.RBIDaylight"),
                    fixLabel = "Add daylight",
                    fix = Menu("EDX Assets/Atmos/Create Daylight, Sky and Looks"),
                    optional = true,
                });
            list.Add(new Check
            {
                title = "Light probes",
                why = "Players and moving things take their light from probes. Without them avatars look flat or wrongly lit in baked worlds.",
                done = () => Object.FindObjectOfType<LightProbeGroup>() != null,
                fixLabel = Find("RBI.WorldTools.RBILightProbeGrid") != null ? "Fill the room with probes" : "Add a probe group",
                fix = Find("RBI.WorldTools.RBILightProbeGrid") != null ? Menu("EDX Assets/World Tools/Light Probe Grid") : (Action)(() => EditorApplication.ExecuteMenuItem("GameObject/Light/Light Probe Group")),
            });
            list.Add(new Check
            {
                title = "Box-projected reflection probe",
                why = "Shiny and wet things (glass, puddles, enamel, CRT screens) need a reflection probe; box projection makes reflections line up with indoor walls.",
                done = () => Object.FindObjectsOfType<ReflectionProbe>().Any(p => p.boxProjection),
                fixLabel = "Add one here",
                fix = AddReflectionProbe,
            });
            list.Add(new Check
            {
                title = "Lightmap compression off",
                why = "Compressed lightmaps band in dark gradients (green and purple steps in night scenes). Worth turning off for moody worlds.",
                done = () => { try { return Lightmapping.lightingSettings.lightmapCompression == LightmapCompression.None; } catch { return false; } },
                fixLabel = "Turn it off",
                fix = () =>
                {
                    try { Lightmapping.lightingSettings.lightmapCompression = LightmapCompression.None; EditorUtility.SetDirty(Lightmapping.lightingSettings); }
                    catch { EditorUtility.DisplayDialog("RBI Hub", "This scene has no Lighting Settings asset yet: open Window > Rendering > Lighting and press New, then try again.", "OK"); }
                },
                optional = true,
            });
            list.Add(new Check
            {
                title = "Lighting baked",
                why = "Baked light is what makes VRChat worlds look good and run well, on PC and Quest. Bake again after big changes.",
                done = () => LightmapSettings.lightmaps.Length > 0,
                fixLabel = "Open Lighting",
                fix = Menu("Window/Rendering/Lighting"),
            });
            list.Add(new Check
            {
                title = "Few realtime shadows",
                why = "Each realtime light with shadows is expensive. Bake the room's lights; keep one realtime sun at most.",
                done = () => Object.FindObjectsOfType<Light>().Count(l => l.enabled && l.lightmapBakeType == LightmapBakeType.Realtime && l.shadows != LightShadows.None) <= 1,
                fixLabel = "Show them",
                fix = () => Selection.objects = Object.FindObjectsOfType<Light>().Where(l => l.enabled && l.lightmapBakeType == LightmapBakeType.Realtime && l.shadows != LightShadows.None).Select(l => (Object)l.gameObject).ToArray(),
            });
            return list;
        }

        private static void AddReflectionProbe()
        {
            var go = new GameObject("Reflection Probe (box)");
            Undo.RegisterCreatedObjectUndo(go, "Reflection probe");
            go.transform.position = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = UnityEngine.Rendering.ReflectionProbeMode.Baked;
            p.boxProjection = true;
            p.size = new Vector3(7f, 3f, 5f);
            p.resolution = 256;
            Selection.activeGameObject = go;
            Debug.Log("[RBI Hub] Reflection probe added: move it to the middle of the room and size its box to the walls, then bake.");
        }

        private void StartPage()
        {
            GUILayout.Label("Start here", _title);
            GUILayout.Label("A quick check of this scene. Green is set up; amber is worth a look. Every button does the setup for you.", _sub);
            GUILayout.Space(8);
            int done = 0, total = 0;
            foreach (var c in Checks())
            {
                bool ok = false;
                try { ok = c.done(); } catch { }
                total++; if (ok) done++;
                EditorGUILayout.BeginVertical(_card);
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(ok ? "✓" : (c.optional ? "○" : "!"), ok ? _good : _bad, GUILayout.Width(18));
                GUILayout.Label(c.title + (c.optional && !ok ? "  (optional)" : ""), EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (!ok && c.fix != null && GUILayout.Button(c.fixLabel, GUILayout.Width(170))) { c.fix(); Rescan(); }
                EditorGUILayout.EndHorizontal();
                GUILayout.Label(c.why, _small);
                EditorGUILayout.EndVertical();
            }
            GUILayout.Label(done + " of " + total + " done.", _small);

            GUILayout.Space(12);
            GUILayout.Label("Installed", EditorStyles.boldLabel);
            foreach (var p in _installed)
            {
                EditorGUILayout.BeginHorizontal(_card);
                EditorGUI.DrawRect(GUILayoutUtility.GetRect(4, 30, GUILayout.Width(4)), p.accent);
                GUILayout.Space(8);
                EditorGUILayout.BeginVertical();
                GUILayout.Label(p.title + "  " + Version(p), EditorStyles.boldLabel);
                GUILayout.Label(p.blurb, _small);
                EditorGUILayout.EndVertical();
                if (GUILayout.Button("Open", GUILayout.Width(70))) { _page = _installed.IndexOf(p) + 2; _bodyScroll = Vector2.zero; }
                EditorGUILayout.EndHorizontal();
            }
            var missing = Packs.Where(p => !_installed.Contains(p)).ToList();
            if (missing.Count > 0)
            {
                GUILayout.Space(8);
                GUILayout.Label("Also available: " + string.Join(", ", missing.Select(p => p.title)) + ". Add https://seeds.etworks.xyz/vpm.json in VCC (Settings > Packages > Add Repository), or vpm.etworks.xyz for every E_DX listing.", _small);
            }
        }

        private static string Version(Pack p)
        {
            string path = "Packages/" + p.id + "/package.json";
            if (!File.Exists(path)) return "";
            string json = File.ReadAllText(path);
            int i = json.IndexOf("\"version\"", StringComparison.Ordinal);
            if (i < 0) return "";
            int a = json.IndexOf('"', json.IndexOf(':', i) + 1), b = a >= 0 ? json.IndexOf('"', a + 1) : -1;
            return a >= 0 && b > a ? "v" + json.Substring(a + 1, b - a - 1) : "";
        }

        // ---------------------------------------------------------------- package page

        private void PackPage(Pack p)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUI.DrawRect(GUILayoutUtility.GetRect(6, 44, GUILayout.Width(6)), p.accent);
            GUILayout.Space(8);
            EditorGUILayout.BeginVertical();
            GUILayout.Label(p.title + "  " + Version(p), _title);
            GUILayout.Label(p.blurb, _sub);
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Guide (wiki)", EditorStyles.miniButtonLeft, GUILayout.Width(110))) Application.OpenURL(p.wiki);
            if (GUILayout.Button("Show files", EditorStyles.miniButtonRight, GUILayout.Width(110)))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>("Assets/EDX Assets/" + p.folder));
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(10);
            Tools(MenuName(p), p.accent);
            GUILayout.Space(10);
            SceneList(_sceneItems.Where(b => b.GetType().Namespace == p.ns || b.GetType().Namespace.StartsWith(p.ns + ".")).ToList(), "In this scene");
        }

        private void OtherPackPage()
        {
            string menu = _menus.Keys.FirstOrDefault(k => OtherPage(k) == _page);
            if (menu == null) { _page = 0; return; }
            GUILayout.Label(menu, _title);
            GUILayout.Label("Another E_DX package's tools.", _sub);
            GUILayout.Space(10);
            Tools(menu, EDXUIKit.Rose);
        }

        // Turns the package's menu into labelled buttons, grouped by what they do.
        private void Tools(string menu, Color accent)
        {
            List<string> items;
            if (!_menus.TryGetValue(menu, out items) || items.Count == 0) { GUILayout.Label("No tools.", _small); return; }
            string[] groups = { "Create", "Make", "Bake", "Other", "Help" };
            foreach (string g in groups)
            {
                var these = items.Where(i => Group(Leaf(i)) == g).OrderBy(i => i).ToList();
                if (these.Count == 0) continue;
                GUILayout.Label(g == "Create" ? "Add to the scene" : g == "Make" ? "Change what's selected" : g == "Bake" ? "Bake and build" : g == "Help" ? "Help" : "Tools", EditorStyles.boldLabel);
                EditorGUILayout.BeginVertical(_card);
                int col = 0;
                EditorGUILayout.BeginHorizontal();
                foreach (string path in these)
                {
                    string label = Leaf(path);
                    if (label.EndsWith("...")) label = label.Substring(0, label.Length - 3) + "  ›";
                    if (GUILayout.Button(new GUIContent(label, path.Replace("EDX Assets/", "")), GUILayout.Height(26), GUILayout.MinWidth(150)))
                        EditorApplication.delayCall += () => { EditorApplication.ExecuteMenuItem(path); Rescan(); };
                    if (++col % 3 == 0) { EditorGUILayout.EndHorizontal(); EditorGUILayout.BeginHorizontal(); }
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
            }
        }

        private static string Leaf(string path)
        {
            string[] parts = path.Split('/');
            return parts.Length > 3 ? string.Join(" › ", parts.Skip(2)) : parts[parts.Length - 1];
        }

        private static string Group(string leaf)
        {
            if (leaf.StartsWith("Help") || leaf.StartsWith("Open ")) return "Help";
            if (leaf.StartsWith("Create") || leaf.StartsWith("Block World") || leaf.StartsWith("Room Builder") || leaf.StartsWith("Persistence › Create")) return "Create";
            if (leaf.StartsWith("Make") || leaf.Contains("Selected") || leaf.StartsWith("Persistence › Make")) return "Make";
            if (leaf.StartsWith("Bake") || leaf.StartsWith("Day & Night") || leaf.StartsWith("Paint") || leaf.StartsWith("Rebuild") || leaf.StartsWith("LOD")) return "Bake";
            return "Other";
        }

        // ---------------------------------------------------------------- scene lists with inline settings

        private void ScenePage()
        {
            GUILayout.Label("In this scene", _title);
            GUILayout.Label("Every RBI piece in the open scene. Open one to change its settings here, or select it to find it.", _sub);
            GUILayout.Space(6);
            _search = EditorGUILayout.TextField("Search", _search);
            var items = _sceneItems.Where(b => string.IsNullOrEmpty(_search)
                || b.name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0
                || b.GetType().Name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            GUILayout.Space(6);
            SceneList(items, null);
        }

        private void SceneList(List<MonoBehaviour> items, string heading)
        {
            if (heading != null) GUILayout.Label(heading + " (" + items.Count + ")", EditorStyles.boldLabel);
            if (items.Count == 0) { GUILayout.Label("Nothing yet: use the buttons above to add some.", _small); return; }
            foreach (var b in items)
            {
                if (b == null) continue;
                EditorGUILayout.BeginVertical(_card);
                EditorGUILayout.BeginHorizontal();
                bool open;
                _open.TryGetValue(b, out open);
                bool now = EditorGUILayout.Foldout(open, Friendly(b.GetType().Name) + "  —  " + b.gameObject.name, true);
                if (now != open) _open[b] = now;
                GUILayout.FlexibleSpace();
                if (!b.gameObject.activeInHierarchy) GUILayout.Label("off", _small, GUILayout.Width(24));
                if (GUILayout.Button("Select", EditorStyles.miniButton, GUILayout.Width(60))) { Selection.activeObject = b.gameObject; EditorGUIUtility.PingObject(b.gameObject); SceneView.FrameLastActiveSceneView(); }
                EditorGUILayout.EndHorizontal();
                if (now)
                {
                    Editor ed;
                    _editors.TryGetValue(b, out ed);
                    Editor.CreateCachedEditor(b, null, ref ed);
                    _editors[b] = ed;
                    EditorGUILayout.Space(4);
                    if (ed != null) ed.OnInspectorGUI();
                }
                EditorGUILayout.EndVertical();
            }
        }

        // "RBIWeather" -> "Weather", "RBINeonSign" -> "Neon Sign"
        private static string Friendly(string typeName)
        {
            string n = typeName.StartsWith("RBI") ? typeName.Substring(3) : typeName.StartsWith("EDX") ? typeName.Substring(3) : typeName;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < n.Length; i++)
            {
                if (i > 0 && char.IsUpper(n[i]) && !char.IsUpper(n[i - 1])) sb.Append(' ');
                sb.Append(n[i]);
            }
            return sb.ToString();
        }
    }
}
#endif
