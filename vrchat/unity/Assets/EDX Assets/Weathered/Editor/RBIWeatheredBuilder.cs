// RBI Weathered: editor menus, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//   EDX Assets > Weathered > Make Selected > (preset)   painted metal, painted wood, rusty steel, peeling plaster, retro enamel
//   EDX Assets > Weathered > Bake Edge Wear             finds edges and creases so paint chips where it really would
//   EDX Assets > Weathered > Create Age Controller      a panel that ages the whole world, synced and remembered
//   EDX Assets > Weathered > Create Workshop            build mode: a grid floor and furniture players arrange
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.Udon;
using Object = UnityEngine.Object;
using RBI.Core;

namespace RBI.Weathered
{
    public static class RBIWeatheredBuilder
    {
        private const string Folder = "Assets/EDX Assets/Weathered";
        private const string Gen = Folder + "/Generated";
        private const string Menu = "EDX Assets/Weathered/";

        private static void Folders()
        {
            if (!AssetDatabase.IsValidFolder(Gen)) AssetDatabase.CreateFolder(Folder, "Generated");
        }

        private static Vector3 Here()
        {
            return SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        }

        // ---------------------------------------------------------------- presets

        private static Material Preset(string name)
        {
            Folders();
            string path = Gen + "/RBI " + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            string shader = name == "Peeling Plaster" ? "RBI/Weathered/Peeling Plaster"
                : name.StartsWith("Retro Enamel") ? "RBI/Weathered/Retro Enamel" : "RBI/Weathered/Aged Surface";
            Shader s = Shader.Find(shader);
            if (m != null)
            {
                if (m.shader != null && m.shader.name == shader) return m;
                // Made while the shader was broken (so it fell back to plain white Standard): repair it in place, so
                // everything already using it is fixed too.
                if (s == null) return m;
                m.shader = s;
                Configure(m, name);
                EditorUtility.SetDirty(m);
                AssetDatabase.SaveAssets();
                Debug.Log("[RBI Weathered] Repaired the " + name + " material (it was made while the shader wasn't working).");
                return m;
            }
            if (s == null) { Debug.LogWarning("[RBI Weathered] " + shader + " didn't compile: check the Console."); s = Shader.Find("Standard"); }
            m = new Material(s) { enableInstancing = true };
            Configure(m, name);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static void Configure(Material m, string name)
        {
            switch (name)
            {
                case "Painted Wood":
                    m.SetColor("_PaintColour", new Color(0.86f, 0.82f, 0.7f));
                    m.SetColor("_BaseColour", new Color(0.45f, 0.3f, 0.18f));
                    m.SetFloat("_BaseMetal", 0f); m.SetFloat("_BaseGloss", 0.2f);
                    m.SetFloat("_Rust", 0f); m.SetFloat("_Streaks", 0f); m.SetFloat("_PaintGloss", 0.35f);
                    break;
                case "Rusty Steel":
                    m.SetColor("_PaintColour", new Color(0.5f, 0.16f, 0.12f));
                    m.SetFloat("_Age", 0.8f); m.SetFloat("_Chips", 1f); m.SetFloat("_Rust", 1f); m.SetFloat("_Streaks", 0.8f);
                    break;
                case "Painted Metal":
                    break;   // the shader's own defaults: a green door that's seen some winters
                case "Retro Enamel (mint)":
                    break;
                case "Retro Enamel (cream)":
                    m.SetColor("_Colour", new Color(0.93f, 0.89f, 0.78f));
                    break;
                case "Retro Enamel (cherry)":
                    m.SetColor("_Colour", new Color(0.72f, 0.1f, 0.14f)); m.SetFloat("_Metallic", 0.35f);
                    break;
            }
        }

        private static void ApplyPreset(string name)
        {
            Material m = Preset(name);
            int n = 0;
            foreach (GameObject go in Selection.gameObjects)
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    Undo.RecordObject(r, "Weathered material");
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = m;
                    r.sharedMaterials = mats;
                    n++;
                }
            if (n == 0) { Selection.activeObject = m; EditorGUIUtility.PingObject(m); }
            Debug.Log("[RBI Weathered] " + (n == 0 ? "Nothing selected: made the " + name + " material." : name + " put on " + n + " renderer(s).")
                + " Slide Age on the material, or add an Age Controller to age the whole world.");
        }

        [MenuItem(Menu + "Make Selected/Painted Metal", false, 10)] private static void P1() { ApplyPreset("Painted Metal"); }
        [MenuItem(Menu + "Make Selected/Painted Wood", false, 11)] private static void P2() { ApplyPreset("Painted Wood"); }
        [MenuItem(Menu + "Make Selected/Rusty Steel", false, 12)] private static void P3() { ApplyPreset("Rusty Steel"); }
        [MenuItem(Menu + "Make Selected/Peeling Plaster Wall", false, 13)] private static void P4() { ApplyPreset("Peeling Plaster"); }
        [MenuItem(Menu + "Make Selected/Retro Enamel (mint)", false, 14)] private static void P5() { ApplyPreset("Retro Enamel (mint)"); }
        [MenuItem(Menu + "Make Selected/Retro Enamel (cream)", false, 15)] private static void P6() { ApplyPreset("Retro Enamel (cream)"); }
        [MenuItem(Menu + "Make Selected/Retro Enamel (cherry)", false, 16)] private static void P7() { ApplyPreset("Retro Enamel (cherry)"); }

        // ---------------------------------------------------------------- edge wear

        /// R = how much of an outside edge a vertex is, G = how much of a crease. Positions are welded first,
        /// so hard edges (split vertices) count as edges.
        public static Color[] WearColours(Mesh mesh)
        {
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            var weld = new Dictionary<Vector3Int, int>();
            int[] group = new int[v.Length];
            int groups = 0;
            for (int i = 0; i < v.Length; i++)
            {
                var key = new Vector3Int(Mathf.RoundToInt(v[i].x * 10000f), Mathf.RoundToInt(v[i].y * 10000f), Mathf.RoundToInt(v[i].z * 10000f));
                int g;
                if (!weld.TryGetValue(key, out g)) { g = groups++; weld[key] = g; }
                group[i] = g;
            }
            Vector3[] pos = new Vector3[groups], normal = new Vector3[groups];
            float[] minDot = new float[groups];
            var firstFace = new Vector3[groups];
            var hasFace = new bool[groups];
            var neighbours = new List<int>[groups];
            for (int g = 0; g < groups; g++) { neighbours[g] = new List<int>(); minDot[g] = 1f; }
            for (int i = 0; i < v.Length; i++) pos[group[i]] = v[i];
            for (int k = 0; k + 2 < t.Length; k += 3)
            {
                int a = group[t[k]], b = group[t[k + 1]], c = group[t[k + 2]];
                Vector3 fn = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]);
                float area = fn.magnitude;
                if (area < 1e-12f) continue;
                Vector3 unit = fn / area;
                foreach (int g in new[] { a, b, c })
                {
                    normal[g] += fn;
                    if (!hasFace[g]) { firstFace[g] = unit; hasFace[g] = true; }
                    else minDot[g] = Mathf.Min(minDot[g], Vector3.Dot(firstFace[g], unit));
                }
                if (!neighbours[a].Contains(b)) neighbours[a].Add(b); if (!neighbours[a].Contains(c)) neighbours[a].Add(c);
                if (!neighbours[b].Contains(a)) neighbours[b].Add(a); if (!neighbours[b].Contains(c)) neighbours[b].Add(c);
                if (!neighbours[c].Contains(a)) neighbours[c].Add(a); if (!neighbours[c].Contains(b)) neighbours[c].Add(b);
            }
            float[] edge = new float[groups], crease = new float[groups];
            for (int g = 0; g < groups; g++)
            {
                Vector3 n = normal[g].normalized;
                float sum = 0f;
                foreach (int nb in neighbours[g]) sum += Vector3.Dot(n, (pos[nb] - pos[g]).normalized);
                float bend = neighbours[g].Count > 0 ? sum / neighbours[g].Count : 0f;   // < 0 outside edge, > 0 crease
                float sharp = 1f - Mathf.Clamp01(minDot[g]);                              // how much the faces disagree
                edge[g] = Mathf.Clamp01(Mathf.Max(-bend * 2.5f, bend <= 0f ? sharp * 0.9f : 0f));
                crease[g] = Mathf.Clamp01(Mathf.Max(bend * 2.5f, bend > 0f ? sharp * 0.9f : 0f));
            }
            var colours = new Color[v.Length];
            for (int i = 0; i < v.Length; i++) colours[i] = new Color(edge[group[i]], crease[group[i]], 0f, 1f);
            return colours;
        }

        [MenuItem(Menu + "Bake Edge Wear (selected meshes)", false, 30)]
        private static void BakeWear()
        {
            Folders();
            int n = 0;
            var variants = new Dictionary<Material, Material>();
            foreach (GameObject go in Selection.gameObjects)
                foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    Mesh src = mf.sharedMesh;
                    if (src == null) continue;
                    if (!src.isReadable) { Debug.LogWarning("[RBI Weathered] " + src.name + ": tick Read/Write on its model import first."); continue; }
                    Mesh copy = Object.Instantiate(src);
                    copy.name = src.name.Replace(" (wear)", "") + " (wear)";
                    copy.colors = WearColours(copy);
                    string path = AssetDatabase.GenerateUniqueAssetPath(Gen + "/" + copy.name + ".asset");
                    AssetDatabase.CreateAsset(copy, path);
                    Undo.RecordObject(mf, "Bake edge wear");
                    mf.sharedMesh = copy;
                    // Point Weathered materials at the baked colours (a copy, so meshes without them aren't all edge).
                    var r = mf.GetComponent<Renderer>();
                    if (r != null)
                    {
                        Undo.RecordObject(r, "Bake edge wear");
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            Material m = mats[i];
                            if (m == null || !m.HasProperty("_UseVertexWear") || m.GetFloat("_UseVertexWear") > 0.5f) continue;
                            Material v;
                            if (!variants.TryGetValue(m, out v))
                            {
                                string vp = Gen + "/" + m.name + " (edge wear).mat";
                                v = AssetDatabase.LoadAssetAtPath<Material>(vp);
                                if (v == null) { v = new Material(m); v.SetFloat("_UseVertexWear", 1f); AssetDatabase.CreateAsset(v, vp); }
                                variants[m] = v;
                            }
                            mats[i] = v;
                        }
                        r.sharedMaterials = mats;
                    }
                    n++;
                }
            AssetDatabase.SaveAssets();
            Debug.Log("[RBI Weathered] Edge wear baked into " + n + " mesh(es). Paint now chips on outside edges first, and grime sits in creases.");
        }

        // ---------------------------------------------------------------- age controller

        private static RBIDataBroker Broker() { return Object.FindObjectOfType<RBIDataBroker>(); }

        [MenuItem(Menu + "Create Age Controller", false, 40)]
        public static void AgeController()
        {
            EDXUIKit.WhenReady("the age controller", new Type[] { typeof(RBIAgeController) }, () =>
            {
                var scene = EditorSceneManager.GetActiveScene();
                var root = EDXUIKit.Canvas(scene, "RBI Age Controller", 640, 300, 0.001f);
                Undo.RegisterCreatedObjectUndo(root, "Age controller");
                root.transform.position = Here() + Vector3.up * 1.3f;
                EDXUIKit.Img(root, "Back", 0, 0, 640, 300, EDXUIKit.Panel, false, EDXUIKit.PanelMaterial("Age Panel", 0.08f, 0.01f));
                EDXUIKit.Txt(root, "Title", 30, 22, 580, 50, "How old is this place?", 34, EDXUIKit.Blush, TextAnchor.MiddleLeft, FontStyle.Bold);
                var label = EDXUIKit.Txt(root, "Age", 30, 80, 580, 60, "Worn", 44, EDXUIKit.Ink, TextAnchor.MiddleCenter);
                var ctl = root.AddUdonSharpComponent<RBIAgeController>();
                UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(ctl);
                Text t; Image im;
                EDXUIKit.Btn(root, "Newer", 30, 170, 180, 90, "Newer", 32, ub, "_Newer", out t, out im);
                EDXUIKit.Btn(root, "Reset", 230, 170, 180, 90, "Reset", 32, ub, "_Reset", out t, out im);
                EDXUIKit.Btn(root, "Older", 430, 170, 180, 90, "Older", 32, ub, "_Older", out t, out im);
                ctl.label = label;
                ctl.broker = Broker();
                ctl.key = "weathered_age";
                EditorUtility.SetDirty(ctl);
                Done(root, "Age controller made. Every Weathered material with \"Follow the world\" ticked ages with it"
                    + (ctl.broker != null ? ", and the broker remembers where it was left." : ". Add an RBI Persistence broker to remember it between visits."));
            });
        }

        // ---------------------------------------------------------------- workshop

        private struct PieceSpec
        {
            public string name; public int w, d; public float h; public string preset;
            public PieceSpec(string name, int w, int d, float h, string preset) { this.name = name; this.w = w; this.d = d; this.h = h; this.preset = preset; }
        }

        private static readonly PieceSpec[] Specs =
        {
            new PieceSpec("Crate", 1, 1, 0.45f, "Painted Wood"),
            new PieceSpec("Table", 2, 1, 0.75f, "Painted Wood"),
            new PieceSpec("Chair", 1, 1, 0.9f, "Painted Metal"),
            new PieceSpec("Shelf", 2, 1, 1.6f, "Rusty Steel"),
            new PieceSpec("Fridge", 1, 1, 1.5f, "Retro Enamel (mint)"),
            new PieceSpec("Cooker", 1, 1, 0.9f, "Retro Enamel (cream)"),
            new PieceSpec("Locker", 1, 1, 1.8f, "Painted Metal"),
            new PieceSpec("Rug", 2, 2, 0.02f, "Painted Wood"),
        };

        private static void Box(Transform parent, Vector3 centre, Vector3 size, Material m)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(c.GetComponent<Collider>());
            c.transform.SetParent(parent, false);
            c.transform.localPosition = centre;
            c.transform.localScale = size;
            c.GetComponent<Renderer>().sharedMaterial = m;
        }

        // Simple, recognisable shapes from boxes: swap the children for your own models, keep the root.
        private static void Shape(Transform root, PieceSpec s, float cell)
        {
            float W = s.w * cell * 0.9f, D = s.d * cell * 0.9f, H = s.h;
            Material m = Movable(s.preset);
            switch (s.name)
            {
                case "Table":
                    Box(root, new Vector3(0, H - 0.03f, 0), new Vector3(W, 0.06f, D), m);
                    foreach (var x in new[] { -1, 1 }) foreach (var z in new[] { -1, 1 })
                        Box(root, new Vector3(x * (W / 2 - 0.05f), (H - 0.06f) / 2, z * (D / 2 - 0.05f)), new Vector3(0.06f, H - 0.06f, 0.06f), m);
                    break;
                case "Chair":
                    Box(root, new Vector3(0, 0.45f, 0), new Vector3(W * 0.8f, 0.05f, D * 0.8f), m);
                    Box(root, new Vector3(0, 0.68f, -D * 0.38f), new Vector3(W * 0.8f, 0.45f, 0.05f), m);
                    foreach (var x in new[] { -1, 1 }) foreach (var z in new[] { -1, 1 })
                        Box(root, new Vector3(x * W * 0.35f, 0.22f, z * D * 0.35f), new Vector3(0.04f, 0.44f, 0.04f), m);
                    break;
                case "Shelf":
                    foreach (var y in new[] { 0.05f, 0.55f, 1.05f, 1.55f }) Box(root, new Vector3(0, y, 0), new Vector3(W, 0.04f, D * 0.8f), m);
                    foreach (var x in new[] { -1, 1 }) Box(root, new Vector3(x * W / 2, H / 2, 0), new Vector3(0.04f, H, D * 0.8f), m);
                    break;
                case "Cooker":
                    Box(root, new Vector3(0, H / 2, 0), new Vector3(W, H, D), m);
                    Box(root, new Vector3(0, H * 0.45f, D / 2 + 0.005f), new Vector3(W * 0.7f, H * 0.4f, 0.02f), Movable("Rusty Steel"));
                    break;
                case "Fridge":
                    Box(root, new Vector3(0, H / 2, 0), new Vector3(W, H, D), m);
                    Box(root, new Vector3(W * 0.36f, H * 0.62f, D / 2 + 0.02f), new Vector3(0.03f, 0.25f, 0.04f), Movable("Rusty Steel"));
                    break;
                default:
                    Box(root, new Vector3(0, H / 2, 0), new Vector3(W, H, D), m);
                    break;
            }
        }

        // Pieces move, so their wear mustn't follow where they stand.
        private static Material Movable(string preset)
        {
            string path = Gen + "/RBI " + preset + " (movable).mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Preset(preset));
            m.SetFloat("_VaryByPlace", 0f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        [MenuItem(Menu + "Create Workshop (build mode)", false, 41)]
        public static void Workshop()
        {
            EDXUIKit.WhenReady("the workshop", new Type[] { typeof(RBIWorkshop), typeof(RBIWorkshopPiece) }, () =>
            {
                const float cell = 0.5f; const int width = 12, depth = 10;
                var root = new GameObject("RBI Workshop");
                Undo.RegisterCreatedObjectUndo(root, "Workshop");
                root.transform.position = Here();

                var floorObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floorObj.name = "Floor";
                floorObj.transform.SetParent(root.transform, false);
                floorObj.transform.localScale = new Vector3(width * cell, 0.1f, depth * cell);
                floorObj.transform.localPosition = new Vector3(width * cell / 2, -0.05f, depth * cell / 2);
                floorObj.GetComponent<Renderer>().sharedMaterial = Preset("Painted Wood");
                var corner = new GameObject("Floor Corner (grid starts here)").transform;
                corner.SetParent(root.transform, false);

                var grid = new GameObject("Grid (build mode)");
                grid.transform.SetParent(root.transform, false);
                Material line = Preset("Retro Enamel (cherry)");
                for (int x = 0; x <= width; x++) Box(grid.transform, new Vector3(x * cell, 0.003f, depth * cell / 2), new Vector3(0.012f, 0.004f, depth * cell), line);
                for (int z = 0; z <= depth; z++) Box(grid.transform, new Vector3(width * cell / 2, 0.003f, z * cell), new Vector3(width * cell, 0.004f, 0.012f), line);

                var ws = root.AddUdonSharpComponent<RBIWorkshop>();
                var pieces = new List<RBIWorkshopPiece>();
                var shelf = new List<Transform>();
                var spots = new GameObject("Shelf Spots").transform;
                spots.SetParent(root.transform, false);
                float sx = 0f;
                for (int i = 0; i < Specs.Length; i++)
                {
                    PieceSpec s = Specs[i];
                    var spot = new GameObject("Spot " + s.name).transform;
                    spot.SetParent(spots, false);
                    spot.localPosition = new Vector3(sx + s.w * cell / 2, 0f, -1.2f - s.d * cell / 2);
                    sx += s.w * cell + 0.25f;
                    shelf.Add(spot);

                    var go = new GameObject(s.name);
                    go.transform.SetParent(root.transform, false);
                    go.transform.position = spot.position;
                    Shape(go.transform, s, cell);
                    var col = go.AddComponent<BoxCollider>();
                    col.size = new Vector3(s.w * cell * 0.9f, Mathf.Max(s.h, 0.05f), s.d * cell * 0.9f);
                    col.center = new Vector3(0, Mathf.Max(s.h, 0.05f) / 2, 0);
                    var body = go.AddComponent<Rigidbody>();
                    body.isKinematic = true; body.useGravity = false;
                    var pickup = go.AddComponent<VRCPickup>();
                    pickup.AutoHold = VRC.SDKBase.VRC_Pickup.AutoHoldMode.Yes;
                    pickup.UseText = "Turn";
                    pickup.InteractionText = s.name;
                    var piece = go.AddUdonSharpComponent<RBIWorkshopPiece>();
                    piece.workshop = ws; piece.index = i; piece.footWidth = s.w; piece.footDepth = s.d;
                    EditorUtility.SetDirty(piece);
                    pieces.Add(piece);
                }

                var panel = EDXUIKit.Canvas(root.scene, "Workshop Panel", 520, 220, 0.001f);
                panel.transform.SetParent(root.transform, false);
                panel.transform.localPosition = new Vector3(-0.6f, 1.3f, 0f);
                panel.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                EDXUIKit.Img(panel, "Back", 0, 0, 520, 220, EDXUIKit.Panel, false, EDXUIKit.PanelMaterial("Workshop Panel", 0.08f, 0.01f));
                EDXUIKit.Txt(panel, "Title", 24, 16, 470, 50, "Workshop", 34, EDXUIKit.Blush, TextAnchor.MiddleLeft, FontStyle.Bold);
                UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(ws);
                Text t; Image im;
                EDXUIKit.Btn(panel, "Build", 24, 90, 225, 100, "Build mode", 30, ub, "_ToggleBuild", out t, out im);
                EDXUIKit.Btn(panel, "Clear", 270, 90, 225, 100, "Clear room", 30, ub, "_ClearAll", out t, out im);

                ws.floor = corner;
                ws.cellSize = cell; ws.width = width; ws.depth = depth;
                ws.gridLines = grid;
                ws.pieces = pieces.ToArray();
                ws.shelfSpots = shelf.ToArray();
                ws.broker = Broker();
                ws.key = "workshop";
                EditorUtility.SetDirty(ws);
                Done(root, "Workshop made: " + Specs.Length + " pieces on the shelf. Press Build mode, pick pieces up (Use turns them) and drop them on the floor."
                    + (ws.broker != null ? " The broker remembers the room." : " Add an RBI Persistence broker to remember the room between visits."));
            });
        }

        private static void Done(GameObject go, string message)
        {
            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
            Debug.Log("[RBI Weathered] " + message);
        }

        [MenuItem(Menu + "Help and Source (GitHub)", false, 60)]
        private static void Help() { Application.OpenURL("https://github.com/Edx-X11/RBI-Seedgen/wiki/Weathered"); }
    }
}
#endif
