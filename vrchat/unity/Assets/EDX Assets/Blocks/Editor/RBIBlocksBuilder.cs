// RBI Blocks & Cel: editor menus, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//   EDX Assets > Blocks & Cel > Block World...            build a block landscape: hills, beaches, lakes, trees, snow
//   EDX Assets > Blocks & Cel > Paint Block Atlas         the 16-pixel tiles (all original art), remade any time
//   EDX Assets > Blocks & Cel > Make Selected > ...       Cel, Cel Outlined, No-Repeat Surface (keeps your textures)
//   EDX Assets > Blocks & Cel > Smooth Normals for Outlines   clean outlines on hard-edged meshes
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RBI.Blocks
{
    public static class RBIBlocksBuilder
    {
        private const string Folder = "Assets/EDX Assets/Blocks";
        private const string Gen = Folder + "/Generated";
        private const string Menu = "EDX Assets/Blocks & Cel/";
        public const int Tile = 16, Cols = 8, Rows = 4;

        private static void Folders()
        {
            if (!AssetDatabase.IsValidFolder(Gen)) AssetDatabase.CreateFolder(Folder, "Generated");
        }

        // ---------------------------------------------------------------- the atlas (original pixel art)

        private static uint _h;
        private static float R01(int x, int y, int t)
        {
            unchecked
            {
                _h = (uint)x * 73856093u ^ (uint)y * 19349663u ^ (uint)t * 83492791u;
                _h ^= _h >> 13; _h *= 1274126177u; _h ^= _h >> 16;
                return (_h & 0xFFFF) / 65535f;
            }
        }

        private static Color Hex(string hex) { Color c; ColorUtility.TryParseHtmlString(hex, out c); return c; }
        private static Color Vary(Color c, float r, float amount) { float k = 1f + (r - 0.5f) * amount; return new Color(c.r * k, c.g * k, c.b * k, c.a); }

        private static Color PaintPixel(int t, int x, int y)
        {
            float r = R01(x, y, t), r2 = R01(x + 31, y + 17, t);
            Color dirt = Vary(Hex("#7a5236"), r, 0.35f), grass = Vary(Hex("#5f9e4a"), r, 0.3f);
            switch (t)
            {
                case 0: return r2 > 0.92f ? Hex("#8cc263") : grass;
                case 1: { int fringe = 12 + (int)(R01(x, 0, 99) * 3f); return y >= fringe ? grass : (y == fringe - 1 && r2 > 0.5f ? grass : dirt); }
                case 2: return r2 > 0.9f ? Hex("#5a3b26") : dirt;
                case 3: { Color s = Vary(Hex("#8a8a8e"), r, 0.25f); return (x * 7 + y * 3) % 11 == 0 && r2 > 0.4f ? s * 0.7f : s; }
                case 4: return Vary(Hex("#e3d39b"), r, 0.15f);
                case 5: return Vary((x % 4 == 1) ? Hex("#5a4028") : Hex("#6f5033"), r, 0.2f);
                case 6: { float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8, 8)); return (int)d % 3 == 0 ? Hex("#a8834f") : (d > 7f ? Hex("#5a4028") : Hex("#c49c62")); }
                case 7: return r2 < 0.22f ? new Color(0, 0, 0, 0) : Vary(Hex("#3f7f3a"), r, 0.45f);
                case 8: { bool seam = y % 4 == 3 || (x + (y / 4) * 5) % 8 == 7; return seam ? Hex("#8a6a3e") : Vary(Hex("#b89160"), r, 0.15f); }
                case 9: { int row = y / 4; bool mortar = y % 4 == 3 || (x + row * 4) % 8 == 7; return mortar ? Hex("#b8b0a2") : Vary(Hex("#8a4a32"), r, 0.25f); }
                case 10: { bool streak = (x + y) % 9 == 0 && x > 2 && x < 9 || (x + y) % 11 == 0 && x > 8; return streak ? new Color(1, 1, 1, 0.8f) : new Color(1, 1, 1, 0); }
                case 11: { float w = Mathf.Sin((x + y * 0.5f) * 0.8f) * 0.5f + 0.5f; float g = 0.35f + 0.4f * w + (r - 0.5f) * 0.1f; return new Color(g, g, g, 1); }
                case 12: return Vary(Hex("#eef2f7"), r, 0.08f);
                case 13: return y >= 13 ? Vary(Hex("#eef2f7"), r, 0.08f) : dirt;
                case 14: { float cx = Mathf.Floor(x / 5f) + Mathf.Floor(y / 4f) * 3; bool gap = x % 5 == 4 || y % 4 == 3; return gap ? Hex("#55555a") : Vary(Hex("#8d8d92"), R01((int)cx, 1, t), 0.35f); }
                case 15: { bool frame = x == 0 || y == 0 || x == 15 || y == 15 || x == 7 || y == 7; return frame ? Hex("#5a4028") : Vary(Hex("#f2c46a"), r, 0.12f); }
                case 16: return (x + y) % 8 == 0 ? Hex("#f3c1c9") : Vary(Hex("#e7a3ad"), r, 0.06f);
                case 17: return (x - y + 16) % 8 == 0 ? Hex("#7fd0c8") : Vary(Hex("#3fa6a0"), r, 0.06f);
            }
            return Hex("#ff00ff");
        }

        [MenuItem(Menu + "Paint Block Atlas", false, 11)]
        public static Texture2D PaintAtlas()
        {
            Folders();
            var tex = new Texture2D(Cols * Tile, Rows * Tile, TextureFormat.RGBA32, false);
            var clear = new Color[tex.width * tex.height];
            tex.SetPixels(clear);
            for (int t = 0; t < 18; t++)
            {
                int cx = t % Cols, row = t / Cols;
                for (int y = 0; y < Tile; y++)
                    for (int x = 0; x < Tile; x++)
                        tex.SetPixel(cx * Tile + x, (Rows - 1 - row) * Tile + y, PaintPixel(t, x, y));
            }
            string path = Gen + "/RBI Block Atlas.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.filterMode = FilterMode.Point;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D Atlas()
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "/RBI Block Atlas.png");
            return t != null ? t : PaintAtlas();
        }

        private static Material BlockMat(string name, string shader)
        {
            Folders();
            string path = Gen + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader s = Shader.Find(shader);
                if (s == null) { Debug.LogWarning("[RBI Blocks] " + shader + " didn't compile: check the Console."); s = Shader.Find("Standard"); }
                m = new Material(s);
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_Atlas", Atlas());
            return m;
        }

        // ---------------------------------------------------------------- the world

        public class WorldSettings
        {
            public int chunksX = 4, chunksZ = 4, height = 40, seed = 1, sea = 14, hills = 22, snowLine = 30;
            public float trees = 0.06f;
            public bool house = true, lightmapUVs = false;
        }

        /// Fills a block grid from the settings: hills, beaches, lakes, snow tops, trees and (optionally) a small house.
        public static int[,,] MakeTerrain(WorldSettings s)
        {
            int W = s.chunksX * 16, D = s.chunksZ * 16, H = s.height;
            var b = new int[W, H, D];
            var ground = new int[W, D];
            for (int x = 0; x < W; x++)
                for (int z = 0; z < D; z++)
                {
                    int g = VoxelRules.Height(x, z, s.seed, s.sea, s.hills, H - 8);
                    ground[x, z] = g;
                    for (int y = 0; y < H; y++) b[x, y, z] = VoxelRules.Column(y, g, s.sea, s.snowLine);
                }
            for (int x = 2; x < W - 2; x++)
                for (int z = 2; z < D - 2; z++)
                {
                    int g = ground[x, z];
                    if (g <= s.sea + 1 || g >= s.snowLine - 1 || !VoxelRules.TreeAt(x, z, s.seed, s.trees)) continue;
                    int trunk = 4 + (int)(VoxelRules.Noise(x, z, 1f, s.seed + 5) * 2f);
                    for (int dy = -2; dy <= 1; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                            for (int dz = -2; dz <= 2; dz++)
                            {
                                int r = dy >= 0 ? 1 : 2;
                                if (Mathf.Abs(dx) > r || Mathf.Abs(dz) > r || (Mathf.Abs(dx) == 2 && Mathf.Abs(dz) == 2)) continue;
                                int y = g + trunk + dy;
                                if (y < H && b[x + dx, y, z + dz] == VoxelRules.Air) b[x + dx, y, z + dz] = VoxelRules.Leaves;
                            }
                    for (int y = g + 1; y <= g + trunk && y < H; y++) b[x, y, z] = VoxelRules.Log;
                }
            if (s.house) House(b, ground, W / 2, D / 2, s.sea);
            return b;
        }

        // A small brick house with glass windows, a plank floor, a lamp and a rose-and-haze striped roof.
        private static void House(int[,,] b, int[,] ground, int cx, int cz, int sea)
        {
            int H = b.GetLength(1);
            int g = Mathf.Max(ground[cx, cz], sea + 1);
            int x0 = cx - 3, z0 = cz - 3;
            if (x0 < 0 || z0 < 0 || x0 + 7 >= b.GetLength(0) || z0 + 7 >= b.GetLength(2) || g + 8 >= H) return;
            for (int x = x0; x <= x0 + 6; x++)
                for (int z = z0; z <= z0 + 6; z++)
                {
                    for (int y = ground[x, z]; y <= g; y++) b[x, y, z] = VoxelRules.Cobble;   // foundation
                    for (int y = g + 1; y < H; y++) b[x, y, z] = VoxelRules.Air;
                    bool wall = x == x0 || x == x0 + 6 || z == z0 || z == z0 + 6;
                    b[x, g, z] = wall ? VoxelRules.Cobble : VoxelRules.Planks;
                    for (int y = g + 1; y <= g + 4 && wall; y++) b[x, y, z] = VoxelRules.Brick;
                    b[x, g + 5, z] = (x + z) % 2 == 0 ? VoxelRules.RoseBlock : VoxelRules.HazeBlock;
                }
            for (int i = 1; i <= 5; i++)
                for (int y = g + 2; y <= g + 3; y++)
                {
                    if (i == 3) continue;
                    b[x0 + i, y, z0] = VoxelRules.Glass; b[x0 + i, y, z0 + 6] = VoxelRules.Glass;
                    b[x0, y, z0 + i] = VoxelRules.Glass;
                }
            b[x0 + 6, g + 1, z0 + 3] = VoxelRules.Air; b[x0 + 6, g + 2, z0 + 3] = VoxelRules.Air;   // the door
            b[x0 + 3, g + 4, z0 + 3] = VoxelRules.Lamp;
        }

        /// Builds chunk objects (solid with collider, glass with collider, water without) for a block grid.
        public static GameObject BuildWorld(int[,,] blocks, string name, Vector3 origin, bool lightmapUVs)
        {
            Folders();
            string meshFolder = Gen + "/" + name + " meshes";
            if (!AssetDatabase.IsValidFolder(meshFolder)) AssetDatabase.CreateFolder(Gen, name + " meshes");
            Material solid = BlockMat("RBI Blocks", "RBI/Blocks/Voxel");
            Material glass = BlockMat("RBI Block Glass", "RBI/Blocks/Voxel Glass");
            Material water = BlockMat("RBI Block Water", "RBI/Blocks/Voxel Water");
            var root = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(root, "Block world");
            root.transform.position = origin;
            int W = blocks.GetLength(0), D = blocks.GetLength(2);
            string[] kinds = { "Solid", "Glass", "Water" };
            Material[] mats = { solid, glass, water };
            int faces = 0;
            for (int cx = 0; cx * 16 < W; cx++)
                for (int cz = 0; cz * 16 < D; cz++)
                {
                    EditorUtility.DisplayProgressBar("RBI Blocks", "Meshing chunk " + cx + ", " + cz, (cx * ((D + 15) / 16) + cz) / (float)(((W + 15) / 16) * ((D + 15) / 16)));
                    var chunk = new GameObject("Chunk " + cx + "," + cz);
                    chunk.transform.SetParent(root.transform, false);
                    chunk.transform.localPosition = new Vector3(cx * 16, 0, cz * 16);
                    for (int k = 0; k < 3; k++)
                    {
                        Mesh m = VoxelMesher.Build(blocks, cx * 16, cz * 16, 16, k, name + " " + cx + "," + cz + " " + kinds[k]);
                        if (m == null) continue;
                        faces += m.vertexCount / 4;
                        if (lightmapUVs && k == 0) Unwrapping.GenerateSecondaryUVSet(m);
                        string path = meshFolder + "/" + m.name + ".asset";
                        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                        if (old != null) AssetDatabase.DeleteAsset(path);
                        AssetDatabase.CreateAsset(m, path);
                        var go = new GameObject(kinds[k]);
                        go.transform.SetParent(chunk.transform, false);
                        go.AddComponent<MeshFilter>().sharedMesh = m;
                        var r = go.AddComponent<MeshRenderer>();
                        r.sharedMaterial = mats[k];
                        if (k != 0) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        if (k != 2) go.AddComponent<MeshCollider>().sharedMesh = m;
                        var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
                        if (k == 0) flags |= StaticEditorFlags.ContributeGI;
                        GameObjectUtility.SetStaticEditorFlags(go, flags);
                    }
                }
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
            Debug.Log("[RBI Blocks] " + name + " built: " + faces + " faces in " + root.transform.childCount + " chunks.");
            return root;
        }

        public class WorldWindow : EditorWindow
        {
            private WorldSettings s = new WorldSettings();
            private string worldName = "RBI Block World";

            [MenuItem(Menu + "Block World...", false, 10)]
            public static void Open() { GetWindow<WorldWindow>(true, "RBI Block World", true).minSize = new Vector2(360, 380); }

            private void OnGUI()
            {
                EditorGUILayout.LabelField("A block landscape, all from original tiles.", EditorStyles.wordWrappedMiniLabel);
                worldName = EditorGUILayout.TextField("Name", worldName);
                s.chunksX = EditorGUILayout.IntSlider("Width (16-block chunks)", s.chunksX, 1, 12);
                s.chunksZ = EditorGUILayout.IntSlider("Depth (16-block chunks)", s.chunksZ, 1, 12);
                s.height = EditorGUILayout.IntSlider("Height (blocks)", s.height, 16, 96);
                s.seed = EditorGUILayout.IntField("Seed", s.seed);
                s.sea = EditorGUILayout.IntSlider("Water level", s.sea, 2, s.height - 10);
                s.hills = EditorGUILayout.IntSlider("Hills", s.hills, 0, s.height - 4);
                s.snowLine = EditorGUILayout.IntSlider("Snow line", s.snowLine, s.sea + 2, s.height);
                s.trees = EditorGUILayout.Slider("Trees", s.trees, 0f, 0.3f);
                s.house = EditorGUILayout.Toggle("Add a little house", s.house);
                s.lightmapUVs = EditorGUILayout.Toggle(new GUIContent("Lightmap UVs (slower)", "For baking light into the blocks."), s.lightmapUVs);
                EditorGUILayout.Space();
                int blocks = s.chunksX * 16 * s.chunksZ * 16 * s.height;
                EditorGUILayout.HelpBox(blocks.ToString("N0") + " blocks. The meshes only keep faces you can see, so even big worlds stay light.", MessageType.None);
                if (GUILayout.Button("Build", GUILayout.Height(32)))
                {
                    Vector3 at = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
                    var root = BuildWorld(MakeTerrain(s), worldName, at - new Vector3(s.chunksX * 8, s.sea, s.chunksZ * 8), s.lightmapUVs);
                    EditorSceneManager.MarkSceneDirty(root.scene);
                    Selection.activeGameObject = root;
                }
            }
        }

        // ---------------------------------------------------------------- materials for your own models

        private static Material Convert(Material src, string shader, string suffix)
        {
            Folders();
            string path = Gen + "/" + src.name + " (" + suffix + ").mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            Shader s = Shader.Find(shader);
            if (s == null) { Debug.LogWarning("[RBI Blocks] " + shader + " didn't compile: check the Console."); return src; }
            m = new Material(s);
            if (src.HasProperty("_MainTex")) { m.SetTexture("_MainTex", src.GetTexture("_MainTex")); m.SetTextureScale("_MainTex", src.GetTextureScale("_MainTex")); m.SetTextureOffset("_MainTex", src.GetTextureOffset("_MainTex")); }
            if (src.HasProperty("_Color")) m.SetColor("_Color", src.GetColor("_Color"));
            if (src.HasProperty("_BumpMap") && m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
            if (src.HasProperty("_EmissionMap") && m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", src.GetTexture("_EmissionMap"));
            if (src.HasProperty("_EmissionColor") && m.HasProperty("_EmissionColor") && src.IsKeywordEnabled("_EMISSION")) m.SetColor("_EmissionColor", src.GetColor("_EmissionColor"));
            if (src.HasProperty("_Glossiness") && m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", src.GetFloat("_Glossiness"));
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static void ConvertSelected(string shader, string suffix)
        {
            int n = 0;
            foreach (GameObject go in Selection.gameObjects)
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    Undo.RecordObject(r, "Convert materials");
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].shader.name != shader) mats[i] = Convert(mats[i], shader, suffix);
                    r.sharedMaterials = mats;
                    n++;
                }
            AssetDatabase.SaveAssets();
            Debug.Log("[RBI Blocks] " + n + " renderer(s) now use " + shader + ". The originals are untouched; the new materials are in " + Gen + ".");
        }

        [MenuItem(Menu + "Make Selected/Cel", false, 20)] private static void MCel() { ConvertSelected("RBI/Blocks/Cel World", "cel"); }
        [MenuItem(Menu + "Make Selected/Cel Outlined", false, 21)] private static void MOut() { ConvertSelected("RBI/Blocks/Cel Outlined", "cel outlined"); }
        [MenuItem(Menu + "Make Selected/No-Repeat Surface", false, 22)] private static void MNo() { ConvertSelected("RBI/Blocks/No-Repeat Surface", "no repeat"); }

        // ---------------------------------------------------------------- smooth normals for outlines

        /// Averages the normals of every vertex sharing a position (so hard edges don't split the outline) and stores
        /// them in the vertex colours, where Cel Outlined reads them when "Use smoothed normals" is ticked.
        public static Color[] SmoothNormalColours(Mesh mesh)
        {
            Vector3[] v = mesh.vertices, n = mesh.normals;
            var sum = new Dictionary<Vector3Int, Vector3>();
            System.Func<Vector3, Vector3Int> key = p => new Vector3Int(Mathf.RoundToInt(p.x * 10000f), Mathf.RoundToInt(p.y * 10000f), Mathf.RoundToInt(p.z * 10000f));
            for (int i = 0; i < v.Length; i++) { var k = key(v[i]); Vector3 s; sum.TryGetValue(k, out s); sum[k] = s + n[i]; }
            var c = new Color[v.Length];
            for (int i = 0; i < v.Length; i++) { Vector3 a = sum[key(v[i])].normalized; c[i] = new Color(a.x * 0.5f + 0.5f, a.y * 0.5f + 0.5f, a.z * 0.5f + 0.5f, 1f); }
            return c;
        }

        [MenuItem(Menu + "Smooth Normals for Outlines (selected)", false, 30)]
        private static void SmoothNormals()
        {
            Folders();
            int n = 0;
            foreach (GameObject go in Selection.gameObjects)
                foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    Mesh src = mf.sharedMesh;
                    if (src == null) continue;
                    if (!src.isReadable) { Debug.LogWarning("[RBI Blocks] " + src.name + ": tick Read/Write on its model import first."); continue; }
                    Mesh copy = Object.Instantiate(src);
                    copy.name = src.name.Replace(" (outline)", "") + " (outline)";
                    copy.colors = SmoothNormalColours(copy);
                    AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath(Gen + "/" + copy.name + ".asset"));
                    Undo.RecordObject(mf, "Smooth normals");
                    mf.sharedMesh = copy;
                    var r = mf.GetComponent<Renderer>();
                    if (r != null)
                    {
                        Undo.RecordObject(r, "Smooth normals");
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            if (mats[i] == null || !mats[i].HasProperty("_SmoothedNormals") || mats[i].GetFloat("_SmoothedNormals") > 0.5f) continue;
                            string vp = Gen + "/" + mats[i].name + " (smooth outline).mat";
                            var v = AssetDatabase.LoadAssetAtPath<Material>(vp);
                            if (v == null) { v = new Material(mats[i]); v.SetFloat("_SmoothedNormals", 1f); AssetDatabase.CreateAsset(v, vp); }
                            mats[i] = v;
                        }
                        r.sharedMaterials = mats;
                    }
                    n++;
                }
            AssetDatabase.SaveAssets();
            Debug.Log("[RBI Blocks] Smoothed outline normals for " + n + " mesh(es).");
        }

        [MenuItem(Menu + "Help and Source (GitHub)", false, 60)]
        private static void Help() { Application.OpenURL("https://github.com/Edx-X11/RBI-Seedgen/wiki/Blocks-and-Cel"); }
    }
}
#endif
