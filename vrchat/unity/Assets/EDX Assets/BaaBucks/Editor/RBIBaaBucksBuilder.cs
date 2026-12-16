// RBI BaaBucks: editor menus, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//   EDX Assets > BaaBucks > Make Baa Drinks          five original drinks as pickup prefabs (bottles, labels, caps, liquid)
//   EDX Assets > BaaBucks > Create Wallet            the RBI Wallet (BaaBucks) and daily bonus, if the scene has none
//   EDX Assets > BaaBucks > Create Vending Machine   a machine selling the five drinks, wired to the wallet
//   EDX Assets > BaaBucks > Create Caps Stash        a tin that shows your BaaBucks as a pile of caps
//   EDX Assets > BaaBucks > Make Selected Shop Items the selected objects become things to buy
//   EDX Assets > BaaBucks > Create Baa Gacha         a gacha machine with a collection board and eight capsule prizes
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
using RBI.WorldTools;

namespace RBI.BaaBucks
{
    public static class RBIBaaBucksBuilder
    {
        private const string Folder = "Assets/EDX Assets/BaaBucks";
        private const string Generated = Folder + "/Generated";
        private const string DrinksDir = Folder + "/Baa Drinks";

        // name, second line, shape, liquid, label background, label ink, cap colour, price
        private static readonly string[] Names = { "Baa-Cola", "Baa-Berry", "Baa-Orange", "Sundown", "Highland Baa" };
        private static readonly string[] Lines = { "THE ORIGINAL FIZZ", "CRANBERRY SPARKLE", "SUNNY ORANGE", "BAA-SAPARILLA", "GINGER BREW" };
        private static readonly int[] Shapes = { BaaShapes.Rocket, BaaShapes.Contour, BaaShapes.Classic, BaaShapes.LongNeck, BaaShapes.Flask };
        private static readonly Color[] Liquids = { C(0.22f, 0.07f, 0.04f, 0.92f), C(0.62f, 0.05f, 0.18f, 0.85f), C(0.98f, 0.52f, 0.08f, 0.85f), C(0.33f, 0.16f, 0.07f, 0.9f), C(0.85f, 0.55f, 0.18f, 0.8f) };
        private static readonly Color[] LabelBg = { C(0.78f, 0.13f, 0.2f), C(0.55f, 0.1f, 0.35f), C(0.98f, 0.62f, 0.15f), C(0.12f, 0.14f, 0.3f), C(0.1f, 0.3f, 0.2f) };
        private static readonly Color[] LabelInk = { C(0.98f, 0.94f, 0.85f), C(1f, 0.85f, 0.9f), C(0.35f, 0.12f, 0.05f), C(0.95f, 0.75f, 0.35f), C(0.95f, 0.88f, 0.7f) };
        private static readonly Color[] CapCol = { C(0.8f, 0.12f, 0.15f), C(0.85f, 0.85f, 0.88f), C(0.95f, 0.6f, 0.1f), C(0.78f, 0.6f, 0.25f), C(0.15f, 0.35f, 0.25f) };
        private static readonly int[] Prices = { 3, 3, 3, 4, 5 };

        private static Color C(float r, float g, float b, float a = 1f) { return new Color(r, g, b, a); }

        // ------------------------------------------------------------------ drinks

        [MenuItem("EDX Assets/BaaBucks/Make Baa Drinks", false, 20)]
        public static void MakeDrinks()
        {
            EDXUIKit.WhenReady("Baa Drinks", new Type[] { typeof(RBIBaaDrink) }, () =>
            {
                for (int i = 0; i < Names.Length; i++) DrinkPrefab(i, true);
                AssetDatabase.SaveAssets();
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(DrinksDir));
                Debug.Log("[RBI BaaBucks] Five Baa Drinks made in " + DrinksDir + ". Drag them into your world, or use Create Vending Machine.");
            });
        }

        private static string DrinkPath(int i) { return DrinksDir + "/" + Names[i] + ".prefab"; }

        /// Builds (or rebuilds) one drink prefab and returns it.
        private static GameObject DrinkPrefab(int i, bool rebuild)
        {
            Folders();
            string path = DrinkPath(i);
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !rebuild) return existing;

            Vector2[] glass = BaaShapes.Profile(Shapes[i]);
            float h = BaaShapes.Height(glass);
            string key = Names[i].Replace(" ", "");

            GameObject root = new GameObject(Names[i]);
            try
            {
                // glass (the pickup's own renderer)
                root.AddComponent<MeshFilter>().sharedMesh = SaveMesh(BaaShapes.Lathe(key + " Glass", glass, 32), key + " Glass");
                root.AddComponent<MeshRenderer>().sharedMaterial = GlassMat();
                var col = root.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, h * 0.5f, 0f);
                col.height = h;
                col.radius = BaaShapes.MaxRadius(glass, 0f, h);
                var body = root.AddComponent<Rigidbody>();
                body.mass = 0.4f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var pickup = root.AddComponent<VRCPickup>();
                pickup.AutoHold = VRC.SDKBase.VRC_Pickup.AutoHoldMode.Yes;
                pickup.InteractionText = Names[i];
                pickup.UseText = "";   // bottles: no sipping (only cans fizz); tick Can Style on the drink to make it a sipping can
                root.AddComponent<VRCObjectSync>();

                // liquid
                Vector2[] lp = BaaShapes.LiquidProfile(glass, Shapes[i] == BaaShapes.Flask ? 0.82f : 0.78f);
                var liquid = Child(root, "Liquid", SaveMesh(BaaShapes.Lathe(key + " Liquid", lp, 24), key + " Liquid"), LiquidMat(i, lp));
                // label
                float l0 = h * (Shapes[i] == BaaShapes.Flask ? 0.12f : 0.18f), l1 = h * (Shapes[i] == BaaShapes.Flask ? 0.55f : 0.55f);
                Child(root, "Label", SaveMesh(BaaShapes.LabelBand(key + " Label", glass, l0, l1, 32), key + " Label"), LabelMat(i));
                // cap
                float neck = glass[glass.Length - 1].x;
                var cap = Child(root, "Cap", SaveMesh(BaaShapes.Cap("Baa Cap", neck * 1.12f, 0.006f), "Baa Cap"), CapMat(i));
                cap.transform.localPosition = new Vector3(0f, h - 0.002f, 0f);

                var sip = root.AddComponent<AudioSource>();
                sip.playOnAwake = false;
                sip.spatialBlend = 1f;
                sip.maxDistance = 6f;
                sip.volume = 0.6f;
                sip.clip = SipSound();

                var drink = root.AddUdonSharpComponent<RBIBaaDrink>();
                drink.drinkName = Names[i] + (i == 3 ? " " + Lines[i] : "");
                drink.canStyle = false;
                drink.liquid = liquid.GetComponent<Renderer>();
                drink.sipSound = sip;
                EditorUtility.SetDirty(drink);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static GameObject Child(GameObject parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------------ materials and textures

        private static void Folders()
        {
            RBITextureCanvas.EnsureFolder(Generated);
            RBITextureCanvas.EnsureFolder(DrinksDir);
        }

        private static Mesh SaveMesh(Mesh m, string name)
        {
            string path = Generated + "/" + name + ".asset";
            Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); return old; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material NewMat(string name, string shader, string fallback)
        {
            string path = Generated + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            Shader s = Shader.Find(shader) ?? Shader.Find(fallback);
            m = new Material(s);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material GlassMat()
        {
            // E_DX Studio's glass when installed; otherwise a clear Standard material
            Material m = NewMat("Baa Glass", "E_DX/Studio/Glass", "Standard");
            if (m.shader.name == "Standard")
            {
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = 3000;
                m.SetColor("_Color", new Color(0.85f, 0.95f, 0.9f, 0.18f));
                m.SetFloat("_Glossiness", 0.95f);
            }
            return m;
        }

        private static Material LiquidMat(int i, Vector2[] lp)
        {
            Material m = NewMat("Baa Liquid " + Names[i], "RBI/BaaBucks/Liquid", "Unlit/Color");
            Color top = Color.Lerp(Liquids[i], Color.white, 0.25f); top.a = 0.95f;
            m.SetColor("_Color", Liquids[i]);
            m.SetColor("_TopColor", top);
            m.SetFloat("_MinY", lp[0].y);
            m.SetFloat("_MaxY", lp[lp.Length - 1].y);
            m.SetFloat("_Radius", BaaShapes.MaxRadius(lp, lp[0].y, lp[lp.Length - 1].y));
            m.SetFloat("_Bubbles", i == 4 ? 0.2f : 0.45f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// A prize card's picture: the capsule in its colour (top) and cream (bottom), with the prize's first letter.
        private static Sprite CapsuleIcon(int i, int n)
        {
            Folders();
            Color top = Color.HSVToRGB(i / (float)n, 0.45f, 1f), cream = new Color(0.97f, 0.93f, 0.86f);
            var c = new RBITextureCanvas(128, 128, new Color(0, 0, 0, 0));
            c.Disc(64, 64, 58, new Color(0.08f, 0.04f, 0.06f, 1f));
            c.Disc(64, 64, 54, cream);
            for (int y = 64; y < 128; y++) for (int x = 0; x < 128; x++)
                    if ((x - 64) * (x - 64) + (y - 64) * (y - 64) <= 54 * 54) c.Set(x, y, top);
            c.Rect(10, 62, 108, 4, new Color(0.08f, 0.04f, 0.06f, 1f));
            c.Disc(46, 92, 9, new Color(1f, 1f, 1f, 0.75f));   // shine
            c.Text(CapsuleNames[i].Substring(0, 1), 64, 36, 4, new Color(0.25f, 0.12f, 0.18f));
            Texture2D tex = c.SaveAlbedo(Generated, "Baa Capsule Icon " + i, TextureWrapMode.Clamp);
            string path = AssetDatabase.GetAssetPath(tex);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.alphaIsTransparency = true;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Material LabelMat(int i)
        {
            Material m = NewMat("Baa Label " + Names[i], "Standard", "Standard");
            m.SetTexture("_MainTex", LabelTexture(i));
            m.SetFloat("_Glossiness", 0.35f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CapMat(int i)
        {
            Material m = NewMat("Baa Cap " + Names[i], "Standard", "Standard");
            m.SetTexture("_MainTex", CapTexture(i));
            m.SetFloat("_Metallic", 0.7f);
            m.SetFloat("_Glossiness", 0.6f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// The label, painted from scratch: brand colour, stripes, a round sheep badge, the name and its line.
        private static Texture2D LabelTexture(int i)
        {
            var c = new RBITextureCanvas(512, 128, LabelBg[i]);
            Color ink = LabelInk[i];
            c.Rect(0, 6, 512, 4, ink); c.Rect(0, 118, 512, 4, ink);
            for (int side = 0; side < 2; side++)   // the badge twice, so one shows from any side
            {
                int cx = side == 0 ? 70 : 326;
                Sheep(c, cx, 64, 34, ink, LabelBg[i]);
                c.Text(Names[i].ToUpperInvariant(), cx + 126, 76, 3, ink);
                c.Text(Lines[i], cx + 126, 44, 2, ink);
            }
            return c.SaveAlbedo(Generated, "Baa Label " + Names[i], TextureWrapMode.Repeat);
        }

        /// The cap: its colour with the BaaBucks sheep on top. (A cap is a BaaBuck.)
        private static Texture2D CapTexture(int i)
        {
            var c = new RBITextureCanvas(128, 128, CapCol[i]);
            Color ink = i == 1 ? C(0.75f, 0.1f, 0.25f) : C(0.97f, 0.95f, 0.9f);
            c.Ring(64, 64, 52, 4, ink);
            Sheep(c, 64, 64, 30, ink, CapCol[i]);
            return c.SaveAlbedo(Generated, "Baa Cap " + Names[i], TextureWrapMode.Clamp);
        }

        /// The BaaBucks sheep: a fluffy cloud of wool, a face and two legs, in a circle.
        private static void Sheep(RBITextureCanvas c, int cx, int cy, int r, Color ink, Color bg)
        {
            c.Disc(cx, cy, r, ink);
            c.Disc(cx, cy, r - 4, bg);
            for (int k = 0; k < 7; k++)
            {
                float a = k / 7f * Mathf.PI * 2f;
                c.Disc(cx + Mathf.Cos(a) * r * 0.32f, cy + 4 + Mathf.Sin(a) * r * 0.22f, r * 0.24f, ink);
            }
            c.Disc(cx + r * 0.5f, cy + 2, r * 0.17f, ink);   // head
            c.Rect(cx - (int)(r * 0.25f), cy - (int)(r * 0.55f), 3, (int)(r * 0.3f), ink);
            c.Rect(cx + (int)(r * 0.15f), cy - (int)(r * 0.55f), 3, (int)(r * 0.3f), ink);
        }

        /// A short "gulp" made from scratch, saved as a WAV the first time.
        private static AudioClip SipSound()
        {
            return Sound("Baa Sip", 0.45f, 7, (t, rng) =>
            {
                float gulp = Mathf.Sin(2f * Mathf.PI * (180f + 260f * t) * t) * Mathf.Exp(-Mathf.Pow((t - 0.12f) / 0.05f, 2f));
                float fizz = (float)(rng.NextDouble() * 2 - 1) * 0.25f * Mathf.Clamp01((t - 0.1f) * 8f) * Mathf.Exp(-(t - 0.1f) * 6f);
                return (gulp * 0.8f + fizz) * 0.8f;
            });
        }

        /// A drink dropping: a soft thunk, then two bright notes.
        private static AudioClip VendSound()
        {
            return Sound("Baa Vend", 0.7f, 11, (t, rng) =>
            {
                float thunk = Mathf.Sin(2f * Mathf.PI * 90f * t) * Mathf.Exp(-t * 28f) + (float)(rng.NextDouble() * 2 - 1) * 0.3f * Mathf.Exp(-t * 60f);
                float n1 = t > 0.18f ? Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-(t - 0.18f) * 9f) : 0f;
                float n2 = t > 0.3f ? Mathf.Sin(2f * Mathf.PI * 1318.5f * t) * Mathf.Exp(-(t - 0.3f) * 7f) : 0f;
                return thunk * 0.7f + (n1 + n2) * 0.25f;
            });
        }

        /// "Not enough": two low, short buzzes.
        private static AudioClip DeniedSound()
        {
            return Sound("Baa Denied", 0.45f, 13, (t, rng) =>
            {
                bool on = (t > 0.02f && t < 0.15f) || (t > 0.24f && t < 0.37f);
                float tone = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 150f * t)) * 0.5f + Mathf.Sin(2f * Mathf.PI * 300f * t) * 0.3f;
                return on ? tone * 0.35f : 0f;
            });
        }

        /// Writes a mono 16-bit WAV, made once and kept in the Generated folder.
        private static AudioClip Sound(string name, float seconds, int seed, Func<float, System.Random, float> wave)
        {
            Folders();
            string path = Generated + "/" + name + ".wav";
            AudioClip existing = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (existing != null) return existing;
            const int Rate = 22050;
            int n = Mathf.RoundToInt(Rate * seconds);
            var rng = new System.Random(seed);
            using (var ms = new System.IO.MemoryStream())
            using (var w = new System.IO.BinaryWriter(ms))
            {
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + n * 2); w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(n * 2);
                for (int i = 0; i < n; i++)
                {
                    float fade = Mathf.Clamp01((n - i) / (Rate * 0.02f));   // no click at the end
                    w.Write((short)Mathf.RoundToInt(Mathf.Clamp(wave(i / (float)Rate, rng) * fade, -1f, 1f) * 32767f));
                }
                System.IO.File.WriteAllBytes(path, ms.ToArray());
            }
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static AudioSource SoundAt(GameObject go, AudioClip clip, float volume)
        {
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.maxDistance = 8f;
            a.volume = volume;
            a.clip = clip;
            return a;
        }

        // ------------------------------------------------------------------ wallet

        [MenuItem("EDX Assets/BaaBucks/Create Wallet", false, 21)]
        public static void CreateWalletMenu()
        {
            EDXUIKit.WhenReady("the wallet", new Type[] { typeof(RBIWallet), typeof(RBIBaaEarner) }, () =>
            {
                RBIWallet w = Wallet();
                Selection.activeGameObject = w.gameObject;
            });
        }

        /// The scene's wallet, made (with a daily bonus) if there isn't one.
        private static RBIWallet Wallet()
        {
            RBIWallet w = Object.FindObjectOfType<RBIWallet>();
            if (w != null) return w;
            var go = new GameObject("RBI Wallet (BaaBucks)");
            Undo.RegisterCreatedObjectUndo(go, "Create wallet");
            w = go.AddUdonSharpComponent<RBIWallet>();
            var earner = go.AddUdonSharpComponent<RBIBaaEarner>();
            earner.wallet = w;
            // A small board showing your balance, so it's somewhere in the world from the start (move it anywhere).
            var scene = go.scene;
            GameObject board = EDXUIKit.Canvas(scene, "Balance Board", 420, 150, 0.0011f);
            board.transform.SetParent(go.transform, false);
            board.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            EDXUIKit.Img(board, "Background", 0, 0, 420, 150, EDXUIKit.Night, false, EDXUIKit.PanelMaterial("Board", 0.12f, 0.004f));
            EDXUIKit.Txt(board, "Title", 24, 14, 372, 40, "Your BaaBucks", 24, EDXUIKit.Dim, TextAnchor.MiddleLeft);
            w.balanceText = EDXUIKit.Txt(board, "Balance", 24, 56, 372, 74, "", 48, EDXUIKit.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            EditorUtility.SetDirty(w);
            EditorUtility.SetDirty(earner);
            EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log("[RBI BaaBucks] Wallet made. It keeps BaaBucks under \"" + w.balanceKey + "\", shared with any script using that key (like the cozy world gacha).");
            return w;
        }

        private static void Listen(RBIWallet w, UdonSharp.UdonSharpBehaviour who)
        {
            var list = new List<UdonBehaviour>(w.listeners ?? new UdonBehaviour[0]);
            UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(who);
            if (ub != null && !list.Contains(ub)) list.Add(ub);
            Undo.RecordObject(w, "Wallet listener");
            w.listeners = list.ToArray();
            EditorUtility.SetDirty(w);
        }

        // ------------------------------------------------------------------ vending machine

        [MenuItem("EDX Assets/BaaBucks/Create Vending Machine", false, 22)]
        public static void CreateVending()
        {
            EDXUIKit.WhenReady("the vending machine", new Type[] { typeof(RBIVendingMachine), typeof(RBIBaaDrink), typeof(RBIWallet), typeof(RBIBaaEarner) }, () =>
            {
                RBIWallet wallet = Wallet();
                var scene = EditorSceneManager.GetActiveScene();
                var root = new GameObject("RBI Baa Vending Machine");
                Undo.RegisterCreatedObjectUndo(root, "Create vending machine");
                Vector3 at = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
                root.transform.position = new Vector3(at.x, 0f, at.z);

                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.name = "Body";
                body.transform.SetParent(root.transform, false);
                body.transform.localScale = new Vector3(0.9f, 1.9f, 0.7f);
                body.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                body.GetComponent<Renderer>().sharedMaterial = Paint("Baa Machine Body", LabelBg[0]);
                // Finished as in Harborlight Loft: a dark kick plinth, a chrome header band, chrome edge rails, a framed window
                // round the front panel and a push flap over the tray. One mesh, built from Unity's cube.
                {
                    Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                    var chromeParts = new List<CombineInstance>(); var darkParts = new List<CombineInstance>();
                    Action<List<CombineInstance>, Vector3, Vector3> bx = (l, c, sz) => l.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(c, Quaternion.identity, sz) });
                    bx(darkParts, new Vector3(0f, 0.04f, -0.01f), new Vector3(0.88f, 0.08f, 0.7f));                       // kick plinth
                    bx(darkParts, new Vector3(0f, 0.35f, -0.355f), new Vector3(0.5f, 0.16f, 0.02f));                      // tray flap
                    bx(chromeParts, new Vector3(0f, 1.86f, 0f), new Vector3(0.92f, 0.06f, 0.72f));                       // header band
                    foreach (float sx in new[] { -1f, 1f })
                        bx(chromeParts, new Vector3(sx * 0.455f, 0.95f, -0.355f), new Vector3(0.025f, 1.9f, 0.025f));    // front edge rails
                    bx(chromeParts, new Vector3(0f, 1.82f, -0.356f), new Vector3(0.74f, 0.02f, 0.012f));                  // window frame
                    bx(chromeParts, new Vector3(0f, 0.5f, -0.356f), new Vector3(0.74f, 0.02f, 0.012f));
                    foreach (float sx in new[] { -0.37f, 0.37f }) bx(chromeParts, new Vector3(sx, 1.16f, -0.356f), new Vector3(0.02f, 1.34f, 0.012f));
                    var chromeMesh = new Mesh(); chromeMesh.CombineMeshes(chromeParts.ToArray(), true, true);
                    var darkMesh = new Mesh(); darkMesh.CombineMeshes(darkParts.ToArray(), true, true);
                    var trimMesh = new Mesh { name = "Baa Vending Trim" };
                    trimMesh.CombineMeshes(new[] { new CombineInstance { mesh = chromeMesh, transform = Matrix4x4.identity }, new CombineInstance { mesh = darkMesh, transform = Matrix4x4.identity } }, false, true);
                    trimMesh.RecalculateBounds();
                    Unwrapping.GenerateSecondaryUVSet(trimMesh);
                    Object.DestroyImmediate(chromeMesh); Object.DestroyImmediate(darkMesh);
                    Material chrome = Paint("Baa Gacha Chrome", new Color(0.82f, 0.8f, 0.78f));
                    chrome.SetFloat("_Metallic", 0.9f); chrome.SetFloat("_Glossiness", 0.75f);
                    var trim = Child(root, "Trim", SaveMesh(trimMesh, "Baa Vending Trim"), chrome);
                    trim.GetComponent<MeshRenderer>().sharedMaterials = new[] { chrome, Paint("Baa Vending Plinth", new Color(0.1f, 0.08f, 0.1f)) };
                }

                var tray = new GameObject("Tray").transform;
                tray.SetParent(root.transform, false);
                tray.localPosition = new Vector3(0f, 0.35f, -0.42f);

                GameObject panel = EDXUIKit.Canvas(scene, "Front Panel", 700, 1300, 0.001f);
                panel.transform.SetParent(root.transform, false);
                panel.transform.localPosition = new Vector3(0f, 1.15f, -0.352f);
                EDXUIKit.Img(panel, "Background", 0, 0, 700, 1300, EDXUIKit.Night, true, EDXUIKit.PanelMaterial("Board", 0.04f, 0.004f, 0.4f));
                EDXUIKit.Txt(panel, "Title", 30, 24, 640, 70, "BAA DRINKS", 52, EDXUIKit.Rose, TextAnchor.MiddleCenter, FontStyle.Bold);
                Text screen = EDXUIKit.Txt(panel, "Screen", 30, 1150, 640, 110, "Pick a drink", 30, EDXUIKit.Ink, TextAnchor.MiddleCenter);

                var vm = root.AddUdonSharpComponent<RBIVendingMachine>();
                UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(vm);
                vm.wallet = wallet;
                vm.tray = tray;
                vm.vendSound = SoundAt(root, VendSound(), 0.7f);
                vm.deniedSound = SoundAt(root, DeniedSound(), 0.5f);
                vm.screen = screen;
                vm.slotNames = new string[Names.Length];
                vm.prices = new int[Names.Length];
                vm.pools = new VRCObjectPool[Names.Length];
                vm.priceLabels = new Text[Names.Length];
                for (int i = 0; i < Names.Length; i++)
                {
                    vm.slotNames[i] = Names[i] + (i == 3 ? " " + Lines[i] : "");
                    vm.prices[i] = Prices[i];
                    Text t; Image img;
                    float y = 120 + i * 200;
                    EDXUIKit.Btn(panel, "Slot " + i, 30, y, 640, 180, vm.slotNames[i], 36, ub, "_Slot" + i, out t, out img);
                    img.color = LabelBg[i];
                    t.color = LabelInk[i];
                    t.alignment = TextAnchor.MiddleLeft;
                    t.rectTransform.offsetMin += new Vector2(30, 0);
                    vm.priceLabels[i] = EDXUIKit.Txt(img.gameObject, "Price", 430, 0, 190, 180, "", 32, LabelInk[i], TextAnchor.MiddleRight, FontStyle.Bold);

                    // a pool of four drinks hidden inside the machine
                    var poolGo = new GameObject("Pool " + Names[i]);
                    poolGo.transform.SetParent(root.transform, false);
                    poolGo.transform.localPosition = new Vector3(0f, 1f, 0f);
                    var pool = poolGo.AddComponent<VRCObjectPool>();
                    var items = new GameObject[4];
                    GameObject prefab = DrinkPrefab(i, false);
                    for (int k = 0; k < items.Length; k++)
                    {
                        var d = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                        d.transform.SetParent(poolGo.transform, false);
                        d.transform.localPosition = new Vector3((k - 1.5f) * 0.08f, 0f, 0f);
                        var drink = d.GetComponent<RBIBaaDrink>();
                        drink.wallet = wallet;
                        drink.returnTo = pool;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(drink);
                        UdonSharpEditorUtility.CopyProxyToUdon(drink);
                        d.SetActive(false);
                        items[k] = d;
                    }
                    pool.Pool = items;
                    vm.pools[i] = pool;
                }
                EditorUtility.SetDirty(vm);
                EditorSceneManager.MarkSceneDirty(scene);
                Selection.activeGameObject = root;
                Debug.Log("[RBI BaaBucks] Vending machine made with " + Names.Length + " drinks, four of each. Prices are on the machine's Inspector.");
            });
        }

        private static Material Paint(string name, Color c)
        {
            Material m = NewMat(name, "Standard", "Standard");
            m.SetColor("_Color", c);
            m.SetFloat("_Glossiness", 0.45f);
            return m;
        }

        // ------------------------------------------------------------------ caps stash

        [MenuItem("EDX Assets/BaaBucks/Create Caps Stash", false, 23)]
        public static void CreateStash()
        {
            EDXUIKit.WhenReady("the caps stash", new Type[] { typeof(RBICapsStash), typeof(RBIWallet), typeof(RBIBaaEarner) }, () =>
            {
                Folders();
                RBIWallet wallet = Wallet();
                var scene = EditorSceneManager.GetActiveScene();
                var root = new GameObject("RBI Caps Stash");
                Undo.RegisterCreatedObjectUndo(root, "Create caps stash");
                Vector3 at = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
                root.transform.position = at;

                // the tin: a short open cylinder with a floor
                Vector2[] tin = { new Vector2(0f, 0f), new Vector2(0.11f, 0f), new Vector2(0.11f, 0.07f), new Vector2(0.115f, 0.075f) };
                var tinGo = Child(root, "Tin", SaveMesh(BaaShapes.Lathe("Caps Tin", tin, 40), "Caps Tin"), Paint("Caps Tin", new Color(0.75f, 0.2f, 0.25f)));
                tinGo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                tinGo.AddComponent<MeshCollider>();

                // forty caps in a heap that fills from the bottom
                var caps = new GameObject[40];
                var rng = new System.Random(11);
                Mesh capMesh = SaveMesh(BaaShapes.Cap("Baa Cap", 0.0145f, 0.006f), "Baa Cap");
                for (int k = 0; k < caps.Length; k++)
                {
                    int layer = k / 10;
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = 0.02f + (float)rng.NextDouble() * (0.075f - layer * 0.012f);
                    var cap = Child(root, "Cap " + k, capMesh, CapMat(k % Names.Length));
                    cap.transform.localPosition = new Vector3(Mathf.Cos(a) * r, 0.004f + layer * 0.007f, Mathf.Sin(a) * r);
                    cap.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 30f - 15f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 30f - 15f);
                    if (rng.NextDouble() < 0.3) cap.transform.localRotation *= Quaternion.Euler(180f, 0f, 0f);
                    caps[k] = cap;
                }
                GameObject lid = EDXUIKit.Canvas(scene, "Balance", 500, 120, 0.0005f);
                lid.transform.SetParent(root.transform, false);
                lid.transform.localPosition = new Vector3(0f, 0.12f, -0.12f);
                Text lidText = EDXUIKit.Txt(lid, "Text", 0, 0, 500, 120, "", 60, EDXUIKit.Rose, TextAnchor.MiddleCenter, FontStyle.Bold);

                var stash = root.AddUdonSharpComponent<RBICapsStash>();
                stash.wallet = wallet;
                stash.caps = caps;
                stash.lid = lidText;
                EditorUtility.SetDirty(stash);
                Listen(wallet, stash);
                EditorSceneManager.MarkSceneDirty(scene);
                Selection.activeGameObject = root;
            });
        }

        // ------------------------------------------------------------------ gacha

        private static readonly string[] CapsuleNames = { "Wool Ball", "Tiny Haybale", "Bell Charm", "Baa Badge", "Cloud Sheep", "Night Sheep", "Golden Fleece", "Rose Ram" };
        private static readonly int[] CapsuleTier = { 0, 0, 0, 0, 1, 1, 2, 2 };

        [MenuItem("EDX Assets/BaaBucks/Create Baa Gacha", false, 25)]
        public static void CreateGacha()
        {
            EDXUIKit.WhenReady("the gacha", new Type[] { typeof(RBIBaaGacha), typeof(RBIWallet), typeof(RBIBaaEarner) }, () =>
            {
                Folders();
                RBIWallet wallet = Wallet();
                var scene = EditorSceneManager.GetActiveScene();
                var root = new GameObject("RBI Baa Gacha");
                Undo.RegisterCreatedObjectUndo(root, "Create gacha");
                Vector3 at = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
                root.transform.position = new Vector3(at.x, 0f, at.z);

                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.name = "Machine";
                body.transform.SetParent(root.transform, false);
                body.transform.localPosition = new Vector3(0f, 0.6f, 0f);
                body.transform.localScale = new Vector3(0.6f, 1.2f, 0.6f);
                body.GetComponent<Renderer>().sharedMaterial = Paint("Baa Gacha Body", new Color(0.9f, 0.55f, 0.65f));
                // The machine you see is turned, as in Harborlight Loft: a footed base, a rounded drum, a chrome collar for the
                // dome, a coin plate and a prize chute. The box keeps its collider and the gacha's script (its prizes are parked
                // inside it), so it stays but isn't drawn.
                body.GetComponent<Renderer>().enabled = false;
                Material pink = Paint("Baa Gacha Body", new Color(0.9f, 0.55f, 0.65f));
                Material chrome = Paint("Baa Gacha Chrome", new Color(0.82f, 0.8f, 0.78f));
                chrome.SetFloat("_Metallic", 0.9f); chrome.SetFloat("_Glossiness", 0.75f);
                Child(root, "Machine Body", SaveMesh(BaaShapes.Lathe("Baa Gacha Body", new[] {
                    new Vector2(0.001f, 0f), new Vector2(0.36f, 0f), new Vector2(0.36f, 0.06f), new Vector2(0.3f, 0.1f), new Vector2(0.28f, 0.2f),
                    new Vector2(0.31f, 0.3f), new Vector2(0.32f, 1.0f), new Vector2(0.3f, 1.12f), new Vector2(0.24f, 1.18f), new Vector2(0.001f, 1.19f) }, 40), "Baa Gacha Body"), pink);
                Child(root, "Dome Collar", SaveMesh(BaaShapes.Lathe("Baa Gacha Collar", new[] {
                    new Vector2(0.24f, 1.15f), new Vector2(0.27f, 1.17f), new Vector2(0.27f, 1.21f), new Vector2(0.24f, 1.23f) }, 40), "Baa Gacha Collar"), chrome);
                var plate = Child(root, "Coin Plate", SaveMesh(BaaShapes.Lathe("Baa Gacha Coin Plate", new[] {
                    new Vector2(0.001f, -0.012f), new Vector2(0.13f, -0.012f), new Vector2(0.13f, 0.0f), new Vector2(0.11f, 0.012f), new Vector2(0.001f, 0.012f) }, 32), "Baa Gacha Coin Plate"), chrome);
                plate.transform.localPosition = new Vector3(0f, 0.75f, -0.322f);
                plate.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                var chute = Child(root, "Prize Chute", SaveMesh(BaaShapes.Lathe("Baa Gacha Chute", new[] {
                    new Vector2(0.001f, -0.01f), new Vector2(0.1f, -0.01f), new Vector2(0.1f, 0.03f), new Vector2(0.085f, 0.03f), new Vector2(0.085f, 0.0f), new Vector2(0.001f, 0.0f) }, 32), "Baa Gacha Chute"), chrome);
                chute.transform.localPosition = new Vector3(0f, 0.35f, -0.322f);
                chute.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dome.name = "Dome";
                dome.transform.SetParent(root.transform, false);
                dome.transform.localPosition = new Vector3(0f, 1.42f, 0f);
                dome.transform.localScale = Vector3.one * 0.55f;
                dome.GetComponent<Renderer>().sharedMaterial = GlassMat();
                var crank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                crank.name = "Crank";
                Object.DestroyImmediate(crank.GetComponent<Collider>());
                crank.transform.SetParent(root.transform, false);
                crank.transform.localPosition = new Vector3(0f, 0.75f, -0.32f);
                crank.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                crank.transform.localScale = new Vector3(0.16f, 0.03f, 0.16f);
                crank.GetComponent<Renderer>().sharedMaterial = Paint("Baa Gacha Crank", new Color(0.95f, 0.85f, 0.4f));
                var tray = new GameObject("Tray").transform;
                tray.SetParent(root.transform, false);
                tray.localPosition = new Vector3(0f, 0.35f, -0.42f);

                var g = body.AddUdonSharpComponent<RBIBaaGacha>();
                UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(g);
                g.wallet = wallet;
                g.crank = crank.transform;
                g.tray = tray;
                g.prizes = new GameObject[CapsuleNames.Length];
                g.prizeNames = (string[])CapsuleNames.Clone();
                g.prizeTier = (int[])CapsuleTier.Clone();
                g.prizeIcons = new Sprite[CapsuleNames.Length];
                for (int i = 0; i < CapsuleNames.Length; i++) g.prizeIcons[i] = CapsuleIcon(i, CapsuleNames.Length);
                var park = new GameObject("Parked Prizes").transform;
                park.SetParent(body.transform, false);
                for (int i = 0; i < CapsuleNames.Length; i++)
                {
                    var cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    cap.name = CapsuleNames[i];
                    cap.transform.SetParent(park, false);
                    cap.transform.localScale = Vector3.one * 0.12f;
                    cap.transform.localPosition = new Vector3((i % 4 - 1.5f) * 0.25f, 0.3f, (i / 4 - 0.5f) * 0.3f);
                    Color c = Color.HSVToRGB(i / (float)CapsuleNames.Length, 0.45f, 1f);
                    cap.GetComponent<Renderer>().sharedMaterial = Paint("Baa Capsule " + i, c);
                    var rb = cap.AddComponent<Rigidbody>();
                    rb.mass = 0.2f;
                    var pk = cap.AddComponent<VRCPickup>();
                    pk.InteractionText = CapsuleNames[i];
                    cap.AddComponent<VRCObjectSync>();
                    cap.SetActive(false);
                    g.prizes[i] = cap;
                }

                // the collection board
                GameObject board = EDXUIKit.Canvas(scene, "Collection Board", 960, 820, 0.0011f);
                board.transform.SetParent(root.transform, false);
                board.transform.localPosition = new Vector3(1.1f, 1.4f, 0f);
                EDXUIKit.Img(board, "Background", 0, 0, 960, 820, EDXUIKit.Night, true, EDXUIKit.PanelMaterial("Board", 0.05f, 0.004f, 0.5f));
                EDXUIKit.Txt(board, "Title", 30, 20, 600, 60, "BAA GACHA", 42, EDXUIKit.Rose, TextAnchor.MiddleLeft, FontStyle.Bold);
                g.balanceText = EDXUIKit.Txt(board, "Balance", 600, 20, 330, 60, "", 30, EDXUIKit.Gold, TextAnchor.MiddleRight);
                g.collectedText = EDXUIKit.Txt(board, "Collected", 30, 90, 450, 40, "", 26, EDXUIKit.Ink, TextAnchor.MiddleLeft);
                g.pityText = EDXUIKit.Txt(board, "Pity", 480, 90, 450, 40, "", 22, EDXUIKit.Dim, TextAnchor.MiddleRight);
                int n = CapsuleNames.Length;
                g.cardIcons = new Image[n]; g.cardNames = new Text[n]; g.cardTags = new Text[n]; g.spawnButtons = new Button[n]; g.spawnLabels = new Text[n];
                for (int i = 0; i < n; i++)
                {
                    float x = 30 + (i % 4) * 230, y = 150 + (i / 4) * 290;
                    EDXUIKit.Img(board, "Card " + i, x, y, 215, 275, EDXUIKit.Panel, false, EDXUIKit.PanelMaterial("Card", 0.1f, 0.006f));
                    g.cardIcons[i] = EDXUIKit.Img(board, "Icon " + i, x + 57, y + 15, 100, 100, Color.white, false);
                    g.cardIcons[i].sprite = CapsuleIcon(i, n);
                    g.cardIcons[i].preserveAspect = true;
                    g.cardNames[i] = EDXUIKit.Txt(board, "Name " + i, x + 8, y + 122, 199, 44, "???", 22, EDXUIKit.Ink, TextAnchor.MiddleCenter);
                    g.cardTags[i] = EDXUIKit.Txt(board, "Tier " + i, x + 8, y + 166, 199, 30, "", 18, EDXUIKit.Dim, TextAnchor.MiddleCenter);
                    Text st; Image si;
                    g.spawnButtons[i] = EDXUIKit.Btn(board, "Spawn " + i, x + 20, y + 205, 175, 56, "Locked", 22, ub, "_Spawn" + i, out st, out si);
                    g.spawnLabels[i] = st;
                }
                Text bt; Image bi;
                EDXUIKit.Btn(board, "Spin", 30, 740, 440, 66, "Spin", 30, ub, "_Spin", out bt, out bi);
                EDXUIKit.Btn(board, "Return", 490, 740, 440, 66, "Return idle prizes", 26, ub, "_ReturnIdlePrizes", out bt, out bi);
                var banner = EDXUIKit.Img(board, "Banner", 30, 640, 900, 80, EDXUIKit.Raised, false, EDXUIKit.PanelMaterial("Glow", 0.1f, 0.006f, 0.6f));
                g.bannerText = EDXUIKit.Txt(banner.gameObject, "Text", 0, 0, 900, 80, "", 28, EDXUIKit.Ink, TextAnchor.MiddleCenter);
                g.banner = banner.gameObject;
                banner.gameObject.SetActive(false);
                EditorUtility.SetDirty(g);
                Listen(wallet, g);
                EditorSceneManager.MarkSceneDirty(scene);
                Selection.activeGameObject = root;
                Debug.Log("[RBI BaaBucks] Baa Gacha made with eight capsule prizes. Swap in your own prize pickups (up to 31) and names in the Inspector.");
            });
        }

        // ------------------------------------------------------------------ shop items

        [MenuItem("EDX Assets/BaaBucks/Make Selected Shop Items", false, 24)]
        public static void MakeShopItems()
        {
            if (Selection.gameObjects.Length == 0) { EditorUtility.DisplayDialog("RBI BaaBucks", "Select the things to sell first.", "OK"); return; }
            EDXUIKit.WhenReady("shop items", new Type[] { typeof(RBIShopItem), typeof(RBIWallet), typeof(RBIBaaEarner) }, () =>
            {
                RBIWallet wallet = Wallet();
                foreach (GameObject go in Selection.gameObjects)
                {
                    if (go.GetComponent<RBIShopItem>() != null) continue;
                    if (go.GetComponent<Collider>() == null) Undo.AddComponent<BoxCollider>(go);
                    var item = go.AddUdonSharpComponent<RBIShopItem>();
                    Undo.RegisterCreatedObjectUndo(UdonSharpEditorUtility.GetBackingUdonBehaviour(item), "Shop item");
                    item.wallet = wallet;
                    item.itemName = go.name;
                    item.saveKey = "rbi_shop_" + go.name.ToLowerInvariant().Replace(' ', '_');
                    EditorUtility.SetDirty(item);
                }
                Debug.Log("[RBI BaaBucks] Shop items made. Set each one's price and what it unlocks in the Inspector; every save key must be different.");
            });
        }

        [MenuItem("EDX Assets/BaaBucks/Help and Source (GitHub)", false, 50)]
        private static void Help()
        {
            Application.OpenURL("https://github.com/Edx-X11/RBI-Seedgen/wiki/BaaBucks");
        }
    }
}
#endif
