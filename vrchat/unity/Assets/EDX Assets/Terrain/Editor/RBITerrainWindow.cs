// RBI Terrain for Unity, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// EDX Assets > Terrain > Import Real Place: turns a .rbiterrain package (made by the RBI Terrain command line, or
// downloaded from terrain.etworks.xyz) into a Unity terrain with its hills, land cover, lochs, roads and buildings,
// all generated as assets in a folder of their own so the scene keeps them.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RBI.TerrainImport
{
    public class RBITerrainWindow : EditorWindow
    {
        private const string Out = "Assets/EDX Assets/Terrain/Generated";

        private string _path = "";
        private TerrainPackage _pkg;
        private string _error = "";
        private float _scale = 1f, _vertical = 1f;
        private int _heightCap = 2049, _splat = 1024;
        private bool _buildings = true, _water = true, _credits = true;
        private Vector2 _scroll;

        [MenuItem("EDX Assets/Terrain/Import Real Place (.rbiterrain)", false, 1)]
        public static void Open()
        {
            var w = GetWindow<RBITerrainWindow>(false, "RBI Terrain", true);
            w.minSize = new Vector2(420, 460);
        }

        [MenuItem("EDX Assets/Terrain/Get Places (terrain.etworks.xyz)", false, 20)]
        private static void Site() { Application.OpenURL("https://terrain.etworks.xyz/"); }

        [MenuItem("EDX Assets/Terrain/Download the Command Line", false, 21)]
        private static void Releases() { Application.OpenURL("https://github.com/Edx-X11/RBI-Terrain/releases/latest"); }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("Real places, from open map data", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Make a package with the RBI Terrain command line, for example\n  java -jar rbiterrain.jar build --place alexandria\nthen pick the .rbiterrain file here.", MessageType.None);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.TextField("Package", _path);
            if (GUILayout.Button("Choose…", GUILayout.Width(80)))
            {
                string p = EditorUtility.OpenFilePanel("Choose an RBI Terrain package", "", "rbiterrain");
                if (!string.IsNullOrEmpty(p)) Load(p);
            }
            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_error)) EditorGUILayout.HelpBox(_error, MessageType.Error);
            if (_pkg != null)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField(_pkg.name, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(string.Format("{0:0.#} x {1:0.#} km, a cell every {2:0.#} m", _pkg.WidthMetres / 1000f, _pkg.DepthMetres / 1000f, _pkg.cellMetres));
                EditorGUILayout.LabelField(string.Format("Ground from {0:0} to {1:0} m, {2} buildings, {3} roads, rails and rivers", _pkg.minHeight, _pkg.maxHeight, _pkg.buildings.Count, _pkg.ways.Count));

                EditorGUILayout.Space();
                _scale = EditorGUILayout.Slider(new GUIContent("Size", "1 is real size. Smaller makes a model of the place."), _scale, 0.01f, 1f);
                _vertical = EditorGUILayout.Slider(new GUIContent("Hill height", "1 is real. Raise it for a model of a flat place."), _vertical, 0.5f, 4f);
                _heightCap = EditorGUILayout.IntPopup("Height detail", _heightCap, new[] { "513", "1025", "2049", "4097" }, new[] { 513, 1025, 2049, 4097 });
                _splat = EditorGUILayout.IntPopup("Ground cover detail", _splat, new[] { "512", "1024", "2048" }, new[] { 512, 1024, 2048 });
                _buildings = EditorGUILayout.Toggle(new GUIContent("Buildings", "Every building footprint raised to its height, on the ground under it."), _buildings);
                _water = EditorGUILayout.Toggle(new GUIContent("Water surface", "A water plane at the lochs' level."), _water);
                _credits = EditorGUILayout.Toggle(new GUIContent("Credits sign", "OpenStreetMap's licence asks for its credit wherever the map is shown. Keep it on, or credit them on your world's page."), _credits);

                float m = _pkg.WidthMetres * _scale, d = _pkg.DepthMetres * _scale;
                if (m > 4000 || d > 4000)
                    EditorGUILayout.HelpBox(string.Format("At this size the world is {0:0.#} x {1:0.#} km. Players far from the middle see jitter; under 4 km is comfortable in VRChat.", m / 1000f, d / 1000f), MessageType.Warning);

                EditorGUILayout.Space();
                if (GUILayout.Button("Make the terrain", GUILayout.Height(32))) Build();
            }
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("Map data © OpenStreetMap contributors (ODbL). Heights: Terrain Tiles (Mapzen, USGS, Copernicus and others). The package's CREDITS.txt is saved beside the terrain.", MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        private void Load(string path)
        {
            _path = path; _error = ""; _pkg = null;
            try { _pkg = TerrainRules.Read(File.ReadAllBytes(path)); }
            catch (System.Exception e) { _error = "Couldn't read that package: " + e.Message; }
        }

        private void Build()
        {
            var p = _pkg;
            string safe = Safe(p.name);
            string folder = Out + "/" + safe;
            for (int n = 2; Directory.Exists(folder); n++) folder = Out + "/" + safe + " " + n;   // never overwrite an earlier import
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            try
            {
                EditorUtility.DisplayProgressBar("RBI Terrain", "Heights", 0.1f);
                int size = TerrainRules.HeightmapSize(p.width, p.height, _heightCap);
                var data = new TerrainData { heightmapResolution = size };
                float range = Mathf.Max(p.maxHeight - p.minHeight, 0.01f);
                data.size = new Vector3(p.WidthMetres * _scale, range * _vertical * _scale, p.DepthMetres * _scale);
                data.SetHeights(0, 0, TerrainRules.UnityHeights(p, size));

                EditorUtility.DisplayProgressBar("RBI Terrain", "Ground cover", 0.4f);
                var layers = new TerrainLayer[TerrainRules.Layers];
                for (int i = 0; i < layers.Length; i++) layers[i] = Layer(folder, i, data.size);
                data.terrainLayers = layers;
                int splat = Mathf.Clamp(Mathf.ClosestPowerOfTwo(Mathf.Max(p.width, p.height)), 128, _splat);
                data.alphamapResolution = splat;
                data.SetAlphamaps(0, 0, TerrainRules.Alphamaps(p, splat));
                AssetDatabase.CreateAsset(data, folder + "/" + safe + " Terrain.asset");

                var root = new GameObject("RBI Terrain: " + p.name);
                Undo.RegisterCreatedObjectUndo(root, "Make RBI Terrain");
                var t = Terrain.CreateTerrainGameObject(data);
                t.name = "Terrain";
                t.transform.SetParent(root.transform, false);
                t.transform.localPosition = new Vector3(-data.size.x / 2f, 0f, -data.size.z / 2f);   // the area's centre at the root

                if (_water)
                {
                    float level = TerrainRules.WaterLevel(p);
                    if (!float.IsNaN(level)) Water(root.transform, folder, Y(level) + 0.05f * _scale, data.size);
                }
                if (_buildings && p.buildings.Count > 0)
                {
                    EditorUtility.DisplayProgressBar("RBI Terrain", "Buildings", 0.7f);
                    Buildings(root.transform, folder, p);
                }
                if (_credits) Credits(root.transform, p, data.size);
                File.WriteAllText(folder + "/CREDITS.txt", p.credits + "\n");
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorSceneManager.MarkSceneDirty(root.scene);
                Selection.activeGameObject = root;
                Debug.Log("[RBI Terrain] Made " + p.name + ": " + size + " heightmap, " + p.buildings.Count + " buildings. Assets in " + folder + ".");
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                _error = "Making the terrain stopped: " + e.Message;
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        /// Metres above sea level -> height in the scene.
        private float Y(float metres) { return (metres - _pkg.minHeight) * _vertical * _scale; }

        private TerrainLayer Layer(string folder, int i, Vector3 size)
        {
            string path = folder + "/" + TerrainRules.LayerNames[i] + ".terrainlayer";
            int rgb = TerrainRules.LayerColours[i];
            Color c = new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
            // A small noisy swatch so big areas don't look flat-painted.
            var tex = new Texture2D(64, 64, TextureFormat.RGB24, true) { name = TerrainRules.LayerNames[i], wrapMode = TextureWrapMode.Repeat };
            var rnd = new System.Random(1000 + i);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float k = 0.88f + 0.24f * (float)rnd.NextDouble();
                    tex.SetPixel(x, y, new Color(c.r * k, c.g * k, c.b * k));
                }
            tex.Apply();
            string texPath = folder + "/" + TerrainRules.LayerNames[i] + ".asset";
            AssetDatabase.CreateAsset(tex, texPath);
            var layer = new TerrainLayer { diffuseTexture = tex, tileSize = new Vector2(8f, 8f) * Mathf.Max(_scale, 0.05f) };
            layer.smoothness = i == 1 ? 0.9f : 0.05f;
            AssetDatabase.CreateAsset(layer, path);
            return layer;
        }

        private void Water(Transform root, string folder, float y, Vector3 size)
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Plane);
            w.name = "Water";
            Object.DestroyImmediate(w.GetComponent<Collider>());
            w.transform.SetParent(root, false);
            w.transform.localPosition = new Vector3(0f, y, 0f);
            w.transform.localScale = new Vector3(size.x / 10f, 1f, size.z / 10f);
            var mat = new Material(Shader.Find("Standard")) { color = new Color(0.2f, 0.38f, 0.5f) };
            mat.SetFloat("_Glossiness", 0.92f);
            AssetDatabase.CreateAsset(mat, folder + "/Water.mat");
            w.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void Buildings(Transform root, string folder, TerrainPackage p)
        {
            var mat = new Material(Shader.Find("Standard")) { color = new Color(0.79f, 0.6f, 0.53f) };
            AssetDatabase.CreateAsset(mat, folder + "/Buildings.mat");
            var parent = new GameObject("Buildings").transform;
            parent.SetParent(root, false);
            var verts = new List<Vector3>(); var tris = new List<int>();
            int part = 0;
            foreach (var b in p.buildings)
            {
                var pts = TerrainRules.Points(b.ring);
                if (pts.Count < 3) continue;
                if (verts.Count + pts.Count * 6 > 60000) { Flush(parent, folder, mat, verts, tris, part++); }
                float y0 = Y(b.ground) - 0.3f * _scale, y1 = Y(b.ground) + b.height * _scale;
                bool ccw = TerrainRules.Area(pts) > 0;
                // walls: a quad per edge, wound to face outwards
                for (int i = 0; i < pts.Count; i++)
                {
                    var a = pts[ccw ? i : (pts.Count - i) % pts.Count];
                    var c = pts[ccw ? (i + 1) % pts.Count : (pts.Count - i - 1 + pts.Count) % pts.Count];
                    int s = verts.Count;
                    verts.Add(V(a, y0)); verts.Add(V(c, y0)); verts.Add(V(c, y1)); verts.Add(V(a, y1));
                    tris.Add(s); tris.Add(s + 2); tris.Add(s + 1); tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
                }
                // roof
                int r = verts.Count;
                foreach (var q in pts) verts.Add(V(q, y1));
                var roof = TerrainRules.Triangulate(b.ring);
                for (int i = 0; i < roof.Count; i += 3) { tris.Add(r + roof[i]); tris.Add(r + roof[i + 2]); tris.Add(r + roof[i + 1]); }
            }
            Flush(parent, folder, mat, verts, tris, part);
        }

        /// A footprint point (x east, y north) as a scene position: Unity's z is north.
        private Vector3 V(double[] q, float y) { return new Vector3((float)q[0] * _scale, y, (float)q[1] * _scale); }

        private static void Flush(Transform parent, string folder, Material mat, List<Vector3> verts, List<int> tris, int part)
        {
            if (verts.Count == 0) return;
            var mesh = new Mesh { name = "Buildings " + part };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, folder + "/Buildings " + part + ".asset");
            var go = new GameObject("Buildings " + part);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            verts.Clear(); tris.Clear();
        }

        private void Credits(Transform root, TerrainPackage p, Vector3 size)
        {
            var go = new GameObject("Map Credits");
            go.transform.SetParent(root, false);
            float y = Y(TerrainRules.GroundAt(p, -p.WidthMetres / 2.0 + 20, -p.DepthMetres / 2.0 + 20)) + 2f * Mathf.Max(_scale, 0.1f);
            go.transform.localPosition = new Vector3(-size.x / 2f + 20f * _scale, y, -size.z / 2f + 20f * _scale);
            var text = go.AddComponent<TextMesh>();
            text.text = p.name + "\nMap data © OpenStreetMap contributors (ODbL)\nHeights: Terrain Tiles\nMade with RBI Terrain";
            text.characterSize = 0.1f; text.fontSize = 48; text.anchor = TextAnchor.LowerLeft;
            text.color = new Color(0.906f, 0.639f, 0.678f);
        }

        private static string Safe(string s)
        {
            var b = new System.Text.StringBuilder();
            foreach (char c in s) b.Append(char.IsLetterOrDigit(c) || c == ' ' || c == '-' ? c : '_');
            string r = b.ToString().Trim();
            return r.Length == 0 ? "Place" : r;
        }
    }
}
