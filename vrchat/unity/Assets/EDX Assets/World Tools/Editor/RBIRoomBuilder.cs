// RBI World Tools, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Grown from the room builder in Maddie's cozy world (CozyRoomBuilder, a fixed 7×8 m room).
//
// Builds a room shell to your sizes: floor, ceiling and four walls, with windows and doorways cut into any wall, framed
// windows with glass and mullions, skirting boards and ceiling beams. Textures are painted from scratch (wood floor,
// wallpaper, plaster) unless you give your own materials. The parts are named Floor / Ceiling / Wall_Left / Wall_Right /
// Wall_Back / Wall_Front..., in the room's own space, so placement tools that look for those names work on it.
// Optional extras: a box-projected reflection probe and a light probe grid sized to the room. Static flags are set for
// baking (glass is left dynamic).
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RBI.WorldTools
{
    public class RBIRoomBuilder : EditorWindow
    {
        private const string MatDir = "Assets/EDX Assets/World Tools/Room Materials";
        private static readonly string[] WallNames = { "Back", "Front", "Left", "Right" };

        [SerializeField] private string roomName = "RBI Room";
        [SerializeField] private float width = 7f, depth = 8f, height = 3.2f, wall = 0.2f;
        [SerializeField] private int[] windows = { 0, 1, 0, 0 };
        [SerializeField] private float windowWidth = 1.6f, windowHeight = 1.5f, sill = 0.85f;
        [SerializeField] private bool[] door = { true, false, false, false };
        [SerializeField] private float doorWidth = 1f, doorHeight = 2.15f;
        [SerializeField] private bool skirting = true, beams = true, probes = true;
        [SerializeField] private Material floorMat, wallMat, ceilingMat, trimMat, glassMat;
        [SerializeField] private Color wallColour = new Color(0.62f, 0.7f, 0.62f), woodColour = new Color(0.55f, 0.36f, 0.22f);
        private Vector2 _scroll;

        [MenuItem("EDX Assets/World Tools/Room Builder", false, 40)]
        public static void Open() { GetWindow<RBIRoomBuilder>("RBI Room Builder"); }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            roomName = EditorGUILayout.TextField("Name", roomName);
            EditorGUILayout.LabelField("Size (inside, metres)", EditorStyles.boldLabel);
            width = Mathf.Max(1f, EditorGUILayout.FloatField("Width (X)", width));
            depth = Mathf.Max(1f, EditorGUILayout.FloatField("Depth (Z)", depth));
            height = Mathf.Max(2f, EditorGUILayout.FloatField("Height", height));
            wall = Mathf.Clamp(EditorGUILayout.FloatField("Wall thickness", wall), 0.05f, 1f);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Windows and doors", EditorStyles.boldLabel);
            for (int i = 0; i < 4; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(WallNames[i] + " wall", GUILayout.Width(90));
                windows[i] = EditorGUILayout.IntSlider(windows[i], 0, 6);
                door[i] = EditorGUILayout.ToggleLeft("door", door[i], GUILayout.Width(55));
                EditorGUILayout.EndHorizontal();
            }
            windowWidth = EditorGUILayout.Slider("Window width", windowWidth, 0.4f, 4f);
            windowHeight = EditorGUILayout.Slider("Window height", windowHeight, 0.4f, height - 0.4f);
            sill = EditorGUILayout.Slider("Window sill height", sill, 0f, height - windowHeight - 0.1f);
            doorWidth = EditorGUILayout.Slider("Door width", doorWidth, 0.7f, 3f);
            doorHeight = EditorGUILayout.Slider("Door height", doorHeight, 1.9f, height - 0.1f);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Details", EditorStyles.boldLabel);
            skirting = EditorGUILayout.Toggle("Skirting boards", skirting);
            beams = EditorGUILayout.Toggle("Ceiling beams", beams);
            probes = EditorGUILayout.Toggle("Reflection + light probes", probes);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Look (leave materials empty to paint them)", EditorStyles.boldLabel);
            wallColour = EditorGUILayout.ColorField("Wallpaper colour", wallColour);
            woodColour = EditorGUILayout.ColorField("Wood colour", woodColour);
            floorMat = (Material)EditorGUILayout.ObjectField("Floor", floorMat, typeof(Material), false);
            wallMat = (Material)EditorGUILayout.ObjectField("Walls", wallMat, typeof(Material), false);
            ceilingMat = (Material)EditorGUILayout.ObjectField("Ceiling", ceilingMat, typeof(Material), false);
            trimMat = (Material)EditorGUILayout.ObjectField("Trim", trimMat, typeof(Material), false);
            glassMat = (Material)EditorGUILayout.ObjectField("Glass", glassMat, typeof(Material), false);

            EditorGUILayout.Space();
            if (GUILayout.Button("Build room at the scene view's centre", GUILayout.Height(32))) Build();
            EditorGUILayout.HelpBox("Windows are spaced evenly along each wall; a door takes the middle and windows share the rest. Rebuilding makes a new room (the old one stays).", MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        private void Build()
        {
            RBITextureCanvas.EnsureFolder(MatDir);
            Material fm = floorMat ?? WoodFloor(), wm = wallMat ?? Wallpaper(), cm = ceilingMat ?? Solid("RBI Ceiling", new Color(0.94f, 0.9f, 0.82f), 0.05f);
            Material tm = trimMat ?? Solid("RBI Trim " + ColorUtility.ToHtmlStringRGB(woodColour), woodColour * 0.7f, 0.25f), gm = glassMat ?? Glass();

            // Building again used to leave a second room of the same name on top of the first.
            GameObject old = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == roomName);
            if (old != null)
            {
                int choice = EditorUtility.DisplayDialogComplex("RBI Room Builder", "There's already a room called \"" + roomName + "\" in this scene.",
                    "Replace it", "Cancel", "Build another");
                if (choice == 1) return;
                if (choice == 0) Undo.DestroyObjectImmediate(old);
                else roomName = GameObjectUtility.GetUniqueNameForSibling(null, roomName);
            }
            GameObject root = new GameObject(roomName);
            Undo.RegisterCreatedObjectUndo(root, "Build room");
            Vector3 at = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
            root.transform.position = new Vector3(at.x, Mathf.Round(at.y), at.z);

            float ow = width + wall * 2f, od = depth + wall * 2f;
            Block(root.transform, "Floor", new Vector3(0f, -0.1f, 0f), new Vector3(ow, 0.2f, od), fm);
            Block(root.transform, "Ceiling", new Vector3(0f, height + 0.1f, 0f), new Vector3(ow, 0.2f, od), cm);
            for (int w = 0; w < 4; w++) Wall(root.transform, w, wm, tm, gm);

            if (skirting)
            {
                Transform t = Group(root.transform, "Skirting");
                const float h = 0.12f, k = 0.025f;
                Block(t, "Skirting_Back", new Vector3(0f, h / 2f, -depth / 2f + k / 2f), new Vector3(width, h, k), tm);
                Block(t, "Skirting_Front", new Vector3(0f, h / 2f, depth / 2f - k / 2f), new Vector3(width, h, k), tm);
                Block(t, "Skirting_Left", new Vector3(-width / 2f + k / 2f, h / 2f, 0f), new Vector3(k, h, depth), tm);
                Block(t, "Skirting_Right", new Vector3(width / 2f - k / 2f, h / 2f, 0f), new Vector3(k, h, depth), tm);
            }
            if (beams)
            {
                Transform t = Group(root.transform, "Beams");
                int n = Mathf.Max(1, Mathf.RoundToInt(depth / 2.4f));
                for (int i = 0; i < n; i++)
                    Block(t, "Beam_" + (i + 1), new Vector3(0f, height - 0.07f, -depth / 2f + depth * (i + 0.5f) / n), new Vector3(width, 0.14f, 0.16f), tm);
            }

            StaticEditorFlags flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic;
            foreach (Transform c in root.GetComponentsInChildren<Transform>())
                if (!c.name.StartsWith("Glass")) GameObjectUtility.SetStaticEditorFlags(c.gameObject, flags);

            if (probes)
            {
                GameObject rp = new GameObject("Reflection Probe");
                rp.transform.SetParent(root.transform, false);
                rp.transform.localPosition = new Vector3(0f, height / 2f, 0f);
                ReflectionProbe p = rp.AddComponent<ReflectionProbe>();
                p.mode = UnityEngine.Rendering.ReflectionProbeMode.Baked;
                p.boxProjection = true;
                p.size = new Vector3(width, height, depth);
                GameObject lp = new GameObject("Light Probes");
                lp.transform.SetParent(root.transform, false);
                LightProbeGroup g = lp.AddComponent<LightProbeGroup>();
                List<Vector3> pts = new List<Vector3>();
                int nx = Mathf.Max(2, Mathf.CeilToInt(width / 1.5f) + 1), nz = Mathf.Max(2, Mathf.CeilToInt(depth / 1.5f) + 1);
                float[] ys = { 0.4f, 1.3f, height - 0.4f };
                for (int ix = 0; ix < nx; ix++) for (int iz = 0; iz < nz; iz++) foreach (float y in ys)
                    pts.Add(new Vector3(-width / 2f + 0.3f + (width - 0.6f) * ix / (nx - 1), y, -depth / 2f + 0.3f + (depth - 0.6f) * iz / (nz - 1)));
                g.probePositions = pts.ToArray();
            }
            Selection.activeGameObject = root;
            Debug.Log("[RBI Room Builder] Built " + roomName + " (" + width + " × " + depth + " × " + height + " m).");
        }

        /// One wall, cut around its doorway and windows.
        private void Wall(Transform root, int w, Material wm, Material tm, Material gm)
        {
            bool alongX = w < 2;
            float len = alongX ? width + wall * 2f : depth;
            float offset = (alongX ? depth : width) / 2f + wall / 2f;
            float sign = w == 0 || w == 2 ? -1f : 1f;
            Transform t = Group(root, "Wall_" + WallNames[w]);
            t.localPosition = alongX ? new Vector3(0f, 0f, sign * offset) : new Vector3(sign * offset, 0f, 0f);
            t.localRotation = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);

            // openings along the wall: (centre, half width, bottom, top, isWindow)
            List<Vector4> holes = new List<Vector4>();
            List<bool> isWindow = new List<bool>();
            float inner = alongX ? width : depth;
            if (door[w]) { holes.Add(new Vector4(0f, doorWidth / 2f, 0f, doorHeight)); isWindow.Add(false); }
            int nw = windows[w];
            for (int i = 0; i < nw; i++)
            {
                float c = -inner / 2f + inner * (i + 0.5f) / nw;
                if (door[w] && Mathf.Abs(c) < doorWidth / 2f + windowWidth / 2f + 0.2f)
                    c += (c <= 0f ? -1f : 1f) * (doorWidth / 2f + windowWidth / 2f + 0.25f - Mathf.Abs(c));
                if (Mathf.Abs(c) + windowWidth / 2f > inner / 2f - 0.1f) continue;   // no room for it
                holes.Add(new Vector4(c, windowWidth / 2f, sill, sill + windowHeight));
                isWindow.Add(true);
            }
            // sort by centre
            for (int a = 0; a < holes.Count; a++)
                for (int b = a + 1; b < holes.Count; b++)
                    if (holes[b].x < holes[a].x) { Vector4 v = holes[a]; holes[a] = holes[b]; holes[b] = v; bool f = isWindow[a]; isWindow[a] = isWindow[b]; isWindow[b] = f; }

            float x = -len / 2f;
            int part = 0;
            for (int i = 0; i < holes.Count; i++)
            {
                Vector4 h = holes[i];
                float left = h.x - h.y, right = h.x + h.y;
                if (left > x) Block(t, "Wall_" + WallNames[w] + "_" + (++part), new Vector3((x + left) / 2f, height / 2f, 0f), new Vector3(left - x, height, wall), wm);
                if (h.z > 0.001f) Block(t, "Wall_" + WallNames[w] + "_Sill_" + (i + 1), new Vector3(h.x, h.z / 2f, 0f), new Vector3(h.y * 2f, h.z, wall), wm);
                if (h.w < height) Block(t, "Wall_" + WallNames[w] + "_Header_" + (i + 1), new Vector3(h.x, (h.w + height) / 2f, 0f), new Vector3(h.y * 2f, height - h.w, wall), wm);
                if (isWindow[i]) Window(t, h, tm, gm, i + 1);
                else Frame(t, h, tm);
                x = right;
            }
            if (x < len / 2f) Block(t, "Wall_" + WallNames[w] + "_" + (++part), new Vector3((x + len / 2f) / 2f, height / 2f, 0f), new Vector3(len / 2f - x, height, wall), wm);
        }

        private void Window(Transform wallT, Vector4 h, Material tm, Material gm, int n)
        {
            Transform t = Group(wallT, "Window_" + n);
            float w = h.y * 2f, hh = h.w - h.z, cy = (h.z + h.w) / 2f;
            Block(t, "Window_Sill", new Vector3(h.x, h.z + 0.02f, 0f), new Vector3(w + 0.16f, 0.04f, wall + 0.08f), tm);
            Block(t, "Window_Top", new Vector3(h.x, h.w - 0.03f, 0f), new Vector3(w, 0.06f, 0.08f), tm);
            Block(t, "Window_Left", new Vector3(h.x - w / 2f + 0.03f, cy, 0f), new Vector3(0.06f, hh, 0.08f), tm);
            Block(t, "Window_Right", new Vector3(h.x + w / 2f - 0.03f, cy, 0f), new Vector3(0.06f, hh, 0.08f), tm);
            Block(t, "Window_Mullion", new Vector3(h.x, cy, 0f), new Vector3(w, 0.035f, 0.05f), tm);
            if (w > 1.2f) Block(t, "Window_MullionV", new Vector3(h.x, cy, 0f), new Vector3(0.035f, hh, 0.05f), tm);
            GameObject g = Block(t, "Glass", new Vector3(h.x, cy, 0f), new Vector3(w - 0.06f, hh - 0.06f, 0.01f), gm);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Frame(Transform wallT, Vector4 h, Material tm)
        {
            Transform t = Group(wallT, "Doorway");
            float w = h.y * 2f;
            Block(t, "Door_Top", new Vector3(h.x, h.w + 0.04f, 0f), new Vector3(w + 0.16f, 0.08f, wall + 0.04f), tm);
            Block(t, "Door_Left", new Vector3(h.x - w / 2f - 0.04f, h.w / 2f, 0f), new Vector3(0.08f, h.w, wall + 0.04f), tm);
            Block(t, "Door_Right", new Vector3(h.x + w / 2f + 0.04f, h.w / 2f, 0f), new Vector3(0.08f, h.w, wall + 0.04f), tm);
        }

        private static Transform Group(Transform parent, string name)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private static GameObject Block(Transform parent, string name, Vector3 pos, Vector3 scale, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        // ---------------------------------------------------------------- painted materials

        private Material Mat(string name)
        {
            string path = MatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private Material Solid(string name, Color c, float gloss)
        {
            Material m = Mat(name);
            m.color = c;
            m.SetFloat("_Glossiness", gloss);
            EditorUtility.SetDirty(m);
            return m;
        }

        private Material WoodFloor()
        {
            string key = "RBI Wood Floor " + ColorUtility.ToHtmlStringRGB(woodColour);
            Material m = Mat(key);
            if (m.mainTexture == null)
            {
                RBITextureCanvas c = new RBITextureCanvas(512, 512, woodColour);
                for (int y = 0; y < 512; y++)
                    for (int x = 0; x < 512; x++)
                    {
                        int plank = x / 64;
                        float grain = RBITextureCanvas.Fbm(x / 512f * 2f, (y / 512f + plank * 0.37f) % 1f * 0.25f, 8, 4, plank + 3);
                        float tone = 0.85f + 0.3f * RBITextureCanvas.Hash(plank, (y + plank * 97) / 256, 5);
                        Color col = woodColour * (tone * (0.8f + 0.4f * grain));
                        col.a = 1f;
                        bool seam = x % 64 == 0 || (y + plank * 97) % 256 == 0;
                        c.Set(x, y, seam ? woodColour * 0.45f : col, seam ? 0.3f : 0.5f + 0.1f * grain);
                    }
                m.mainTexture = c.SaveAlbedo(MatDir, key, TextureWrapMode.Repeat);
                m.SetTexture("_BumpMap", c.SaveNormal(MatDir, key + " Normal", 4f));
                m.EnableKeyword("_NORMALMAP");
            }
            m.mainTextureScale = new Vector2(width / 2f, depth / 2f);
            m.SetFloat("_Glossiness", 0.3f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private Material Wallpaper()
        {
            string key = "RBI Wallpaper " + ColorUtility.ToHtmlStringRGB(wallColour);
            Material m = Mat(key);
            if (m.mainTexture == null)
            {
                RBITextureCanvas c = new RBITextureCanvas(256, 256, wallColour);
                Color stripe = Color.Lerp(wallColour, Color.white, 0.15f);
                for (int x = 0; x < 256; x += 32) c.Rect(x, 0, 10, 256, stripe);
                for (int y = 0; y < 256; y += 64) for (int x = 16; x < 256; x += 64) c.Disc(x + (y / 64 % 2) * 32, y + 32, 6, Color.Lerp(wallColour, Color.white, 0.25f));
                for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) c.Blend(x, y, Color.black, 0.06f * RBITextureCanvas.Fbm(x / 256f, y / 256f, 16, 3, 9));
                m.mainTexture = c.SaveAlbedo(MatDir, key, TextureWrapMode.Repeat);
            }
            m.mainTextureScale = new Vector2(Mathf.Max(width, depth) / 1.2f, height / 1.2f);
            m.SetFloat("_Glossiness", 0.08f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private Material Glass()
        {
            Material m = Mat("RBI Window Glass");
            m.SetFloat("_Mode", 3f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            m.color = new Color(0.85f, 0.92f, 1f, 0.12f);
            m.SetFloat("_Glossiness", 0.92f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
