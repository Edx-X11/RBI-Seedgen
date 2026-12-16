// RBI World Kit: editor menus, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// EDX Assets > World Kit > ...: ready-made, wired-up versions of the kit's pieces, placed at the scene view's centre.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using TMPro;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;
using Object = UnityEngine.Object;
using RBI.Core;

namespace RBI.WorldKit
{
    public static class RBIWorldKitBuilder
    {
        private const string Folder = "Assets/EDX Assets/World Kit";
        private const string Generated = Folder + "/Generated";
        private const string Menu = "EDX Assets/World Kit/";

        private static Vector3 Here()
        {
            return SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        }

        private static GameObject Root(string name)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.position = Here();
            return go;
        }

        private static void Done(GameObject go)
        {
            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
        }

        private static void Folders()
        {
            if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder(Folder, "Generated");
        }

        private static Material Mat(string name, string shader, Color colour)
        {
            Folders();
            string path = Generated + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find(shader) ?? Shader.Find("Standard"));
            m.color = colour;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// The one fade sphere the doors and Night Mode share (made once per scene).
        private static Renderer FadeSphere(string name)
        {
            var existing = GameObject.Find(name);
            if (existing != null && existing.GetComponent<Renderer>() != null) return existing.GetComponent<Renderer>();
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = name;
            Undo.RegisterCreatedObjectUndo(s, "Fade sphere");
            Object.DestroyImmediate(s.GetComponent<Collider>());
            s.transform.localScale = Vector3.one * 0.6f;
            var r = s.GetComponent<Renderer>();
            r.sharedMaterial = Mat("RBI Screen Fade", "RBI/World Kit/Screen Fade", new Color(0, 0, 0, 0));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        private static void Wire(Button b, UdonBehaviour target, string evt)
        {
            UnityEventTools.AddStringPersistentListener(b.onClick, new UnityAction<string>(target.SendCustomEvent), evt);
        }

        // ---------------------------------------------------------------- doors

        [MenuItem(Menu + "Door Pair (teleport both ways)", false, 20)]
        public static void DoorPair()
        {
            EDXUIKit.WhenReady("doors", new Type[] { typeof(RBIDoorTeleporter) }, () =>
            {
                var root = Root("RBI Door Pair");
                Renderer fade = FadeSphere("RBI Screen Fade (doors)");
                var a = MakeDoor(root.transform, "Door A", new Vector3(-1.5f, 0f, 0f), fade);
                var b = MakeDoor(root.transform, "Door B", new Vector3(1.5f, 0f, 0f), fade);
                a.destination = b.transform.Find("Arrive");
                b.destination = a.transform.Find("Arrive");
                a.destinationName = "Door B"; b.destinationName = "Door A";
                EditorUtility.SetDirty(a); EditorUtility.SetDirty(b);
                Debug.Log("[RBI World Kit] Door pair made: two panelled walnut doors in painted frames. Move Door B to the other room; stand each door against a wall with its handle side facing the room. Each door's 'Arrive' point is where you land, facing away from the door.");
                Done(root);
            });
        }

        private static RBIDoorTeleporter MakeDoor(Transform parent, string name, Vector3 pos, Renderer fade)
        {
            // A modelled door, as in Harborlight Loft: a painted frame and head, a walnut leaf with two raised panels, a brass
            // handle and a brass plaque. One mesh with three materials; the clickable box covers the leaf.
            var d = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(d, "Create " + name);
            d.transform.SetParent(parent, false);
            d.transform.localPosition = pos;
            var model = new GameObject("Door Model");
            model.transform.SetParent(d.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = DoorMesh();
            var mr = model.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { WalnutMat(), Mat("RBI Door Frame", "Standard", new Color(0.80f, 0.76f, 0.68f)), BrassMat() };
            GameObjectUtility.SetStaticEditorFlags(model, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
            var col = d.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.04f, -0.06f); col.size = new Vector3(0.94f, 2.08f, 0.1f);
            var arrive = new GameObject("Arrive").transform;
            arrive.SetParent(d.transform, false);
            arrive.localPosition = new Vector3(0f, 0f, -0.8f);
            arrive.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var t = d.AddUdonSharpComponent<RBIDoorTeleporter>();
            t.fadeSphere = fade;
            return t;
        }

        /// A small mesh builder for the kit's modelled pieces: boxes wound outwards, metre UVs, lightmap UVs, one sub-mesh per material.
        private sealed class KitMesh
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int>[] subs;
            public KitMesh(int materials) { subs = new List<int>[materials]; for (int i = 0; i < materials; i++) subs[i] = new List<int>(); }

            public void Box(int sub, Vector3 c, Vector3 size)
            {
                Vector3 e = size * 0.5f;
                foreach (Vector3 fn in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                {
                    Vector3 a1 = Mathf.Abs(fn.y) > 0.5f ? Vector3.right : Vector3.up, a2 = Vector3.Cross(fn, a1);
                    Vector3 fc = c + Vector3.Scale(fn, e);
                    Vector3 h1 = a1 * (Mathf.Abs(a1.x) * e.x + Mathf.Abs(a1.y) * e.y + Mathf.Abs(a1.z) * e.z);
                    Vector3 h2 = a2 * (Mathf.Abs(a2.x) * e.x + Mathf.Abs(a2.y) * e.y + Mathf.Abs(a2.z) * e.z);
                    int s0 = v.Count;
                    Vector3[] q = { fc - h1 - h2, fc + h1 - h2, fc + h1 + h2, fc - h1 + h2 };
                    foreach (Vector3 p in q) { v.Add(p); n.Add(fn); uv.Add(new Vector2(Vector3.Dot(p, a1), Vector3.Dot(p, a2))); }
                    // Unity draws the clockwise side: wind so the face points along fn.
                    if (Vector3.Dot(Vector3.Cross(q[1] - q[0], q[2] - q[0]), fn) > 0f) subs[sub].AddRange(new[] { s0, s0 + 1, s0 + 2, s0, s0 + 2, s0 + 3 });
                    else subs[sub].AddRange(new[] { s0, s0 + 2, s0 + 1, s0, s0 + 3, s0 + 2 });
                }
            }

            /// A picture frame of four bars round a w × h opening centred on c, `bar` wide and `depth` deep.
            public void Frame(int sub, Vector3 c, float w, float h, float bar, float depth)
            {
                Box(sub, c + new Vector3(0f, (h + bar) * 0.5f, 0f), new Vector3(w + bar * 2f, bar, depth));
                Box(sub, c - new Vector3(0f, (h + bar) * 0.5f, 0f), new Vector3(w + bar * 2f, bar, depth));
                Box(sub, c + new Vector3((w + bar) * 0.5f, 0f, 0f), new Vector3(bar, h, depth));
                Box(sub, c - new Vector3((w + bar) * 0.5f, 0f, 0f), new Vector3(bar, h, depth));
            }

            /// Saves the mesh once under Generated (rebuilding it if the asset is missing) and returns it.
            public Mesh Save(string name)
            {
                Folders();
                string path = Generated + "/" + name + ".asset";
                var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool fresh = m == null;
                if (fresh) m = new Mesh { name = name };
                m.Clear();
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
                m.subMeshCount = subs.Length;
                for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i);
                m.RecalculateBounds(); m.RecalculateTangents();
                Unwrapping.GenerateSecondaryUVSet(m);
                if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
                return m;
            }
        }

        /// Puts a modelled piece (a KitMesh with its materials) under a parent as a static, lightmapped renderer.
        private static GameObject Model(Transform parent, string name, Mesh mesh, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        /// The door's mesh (its face towards -z, the floor at y 0), shared by every door.
        private static Mesh DoorMesh()
        {
            var k = new KitMesh(3);
            k.Box(0, new Vector3(0f, 1.04f, -0.03f), new Vector3(0.94f, 2.08f, 0.05f));                                  // the leaf
            foreach (float py in new[] { 0.55f, 1.5f }) k.Box(0, new Vector3(0f, py, -0.062f), new Vector3(0.66f, 0.7f, 0.012f));   // raised panels
            foreach (float s in new[] { -1f, 1f }) k.Box(1, new Vector3(s * 0.51f, 1.06f, -0.04f), new Vector3(0.08f, 2.12f, 0.08f));  // frame
            k.Box(1, new Vector3(0f, 2.14f, -0.04f), new Vector3(1.1f, 0.08f, 0.08f));                                   // head
            k.Box(2, new Vector3(0.36f, 1.02f, -0.09f), new Vector3(0.1f, 0.025f, 0.05f));                               // handle
            k.Box(2, new Vector3(0.36f, 1.02f, -0.06f), new Vector3(0.04f, 0.09f, 0.012f));                              // its rose
            k.Box(2, new Vector3(0f, 1.95f, -0.065f), new Vector3(0.36f, 0.08f, 0.01f));                                 // plaque
            return k.Save("RBI Door");
        }

        private static Material Backing() { return Mat("RBI Smoked Backing", "Standard", new Color(0.06f, 0.05f, 0.06f)); }
        private static Material Cork() { return Mat("RBI Board Felt", "Standard", new Color(0.16f, 0.11f, 0.13f)); }

        private static Material BrassMat()
        {
            Material m = Mat("RBI Door Brass", "Standard", new Color(0.78f, 0.60f, 0.32f));
            m.SetFloat("_Metallic", 0.9f); m.SetFloat("_Glossiness", 0.7f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// Walnut with a generated grain (256 px, repeats every metre).
        private static Material WalnutMat()
        {
            Material m = Mat("RBI Door Walnut", "Standard", Color.white);
            if (m.mainTexture == null)
            {
                string path = Generated + "/RBI Walnut Grain.png";
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex == null)
                {
                    const int N = 256;
                    var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
                    Color c = new Color(0.30f, 0.18f, 0.11f);
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++)
                        {
                            float u = x / (float)N, w = y / (float)N;
                            float warp = Mathf.PerlinNoise(u * 4f + 3.1f, w * 1.5f) * 3f;
                            float ring = Mathf.Sin((u * 18f + warp) * Mathf.PI * 2f) * 0.5f + 0.5f;
                            float k = (0.82f + 0.18f * ring) * (0.9f + 0.1f * Mathf.PerlinNoise(u * 40f, w * 3f + 7f));
                            t.SetPixel(x, y, new Color(c.r * k, c.g * k, c.b * k, 1f));
                        }
                    t.Apply();
                    System.IO.File.WriteAllBytes(path, t.EncodeToPNG());
                    Object.DestroyImmediate(t);
                    AssetDatabase.ImportAsset(path);
                    tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
                m.mainTexture = tex;
                m.SetFloat("_Glossiness", 0.45f);
                EditorUtility.SetDirty(m);
            }
            return m;
        }

        // ---------------------------------------------------------------- welcome guide + night mode

        [MenuItem(Menu + "Welcome Guide (with Night Mode)", false, 21)]
        public static void WelcomeGuide()
        {
            EDXUIKit.WhenReady("the Welcome Guide", new Type[] { typeof(RBIWelcomeGuide), typeof(RBIWelcomePlaque), typeof(RBINightMode) }, () =>
            {
                var scene = EditorSceneManager.GetActiveScene();
                var root = Root("RBI Welcome Guide");

                var night = new GameObject("Night Mode").AddUdonSharpComponent<RBINightMode>();
                night.transform.SetParent(root.transform, false);
                Renderer tint = FadeSphere("RBI Screen Fade (night)");
                tint.transform.SetParent(night.transform, true);
                night.tint = tint;

                GameObject canvas = EDXUIKit.Canvas(scene, "Card", 900, 640, 0.0011f);
                canvas.transform.SetParent(root.transform, false);
                canvas.transform.localPosition = new Vector3(0f, 1.5f, 0f);
                // The card hangs in a walnut frame on a smoked backing; the orb sits on a little brass bracket beside it.
                var km = new KitMesh(3);
                km.Frame(0, new Vector3(0f, 1.5f, 0.005f), 0.99f, 0.704f, 0.05f, 0.04f);
                km.Box(1, new Vector3(0f, 1.5f, 0.022f), new Vector3(1.0f, 0.714f, 0.01f));
                km.Box(2, new Vector3(0.6f, 1.15f, 0.0f), new Vector3(0.08f, 0.015f, 0.06f));
                km.Box(2, new Vector3(0.6f, 1.12f, 0.025f), new Vector3(0.02f, 0.06f, 0.01f));
                Model(root.transform, "Frame", km.Save("RBI Welcome Card Frame"), WalnutMat(), Backing(), BrassMat());
                var group = canvas.AddComponent<CanvasGroup>();
                var guide = root.AddUdonSharpComponent<RBIWelcomeGuide>();
                UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(guide);
                UdonBehaviour nb = UdonSharpEditorUtility.GetBackingUdonBehaviour(night);
                guide.card = canvas;
                guide.cardGroup = group;
                guide.canvas = canvas.transform;
                guide.nightMode = night;

                EDXUIKit.Img(canvas, "Background", 0, 0, 900, 640, EDXUIKit.Night, true, EDXUIKit.PanelMaterial("Board", 0.05f, 0.004f, 0.5f));
                EDXUIKit.Txt(canvas, "Title", 40, 24, 700, 60, "WELCOME", 40, EDXUIKit.Rose, TextAnchor.MiddleLeft, FontStyle.Bold);
                Text bt; Image bi;
                EDXUIKit.Btn(canvas, "Close", 780, 24, 90, 60, "Close", 24, ub, "_Close", out bt, out bi);

                string[] tabs = { "Welcome", "Rules", "Settings" };
                guide.pages = new GameObject[tabs.Length];
                guide.tabButtons = new Button[tabs.Length];
                guide.tabImages = new Image[tabs.Length];
                for (int i = 0; i < tabs.Length; i++)
                {
                    guide.tabButtons[i] = EDXUIKit.Btn(canvas, "Tab " + tabs[i], 40 + i * 200, 100, 190, 56, tabs[i], 24, ub, "_Page" + i, out bt, out bi);
                    guide.tabImages[i] = bi;
                    var page = EDXUIKit.Rect(canvas, "Page " + tabs[i], 40, 176, 820, 420).gameObject;
                    guide.pages[i] = page;
                }
                EDXUIKit.Txt(guide.pages[0], "Text", 0, 0, 820, 420, "Make yourself at home. Doors take you between rooms; open this guide again from the plaque, your left wrist in VR, or the M key on desktop.", 26, EDXUIKit.Ink, TextAnchor.UpperLeft);
                EDXUIKit.Txt(guide.pages[1], "Text", 0, 0, 820, 420, "Be kind. Keep it cosy. Ask before you hug.", 26, EDXUIKit.Ink, TextAnchor.UpperLeft);

                GameObject s = guide.pages[2];
                EDXUIKit.Txt(s, "Night Heading", 0, 0, 400, 44, "Night Mode", 26, EDXUIKit.Rose, TextAnchor.MiddleLeft, FontStyle.Bold);
                var slider = DefaultControls.CreateSlider(new DefaultControls.Resources()).GetComponent<Slider>();
                var srt = (RectTransform)slider.transform;
                srt.SetParent(s.transform, false);
                srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0f, 1f);
                srt.anchoredPosition = new Vector2(0, -60);
                srt.sizeDelta = new Vector2(500, 40);
                slider.wholeNumbers = true;
                slider.maxValue = 5;
                slider.navigation = new Navigation { mode = Navigation.Mode.None };
                UnityEventTools.AddStringPersistentListener(slider.onValueChanged, new UnityAction<string>(nb.SendCustomEvent), "_SliderChanged");
                Text nl = EDXUIKit.Txt(s, "Night Label", 520, 56, 300, 48, "Off", 24, EDXUIKit.Ink, TextAnchor.MiddleLeft);
                night.sliders = new Slider[] { slider };
                night.labels = new Text[] { nl };

                EDXUIKit.Txt(s, "Mirror Heading", 0, 140, 400, 44, "Mirrors", 26, EDXUIKit.Rose, TextAnchor.MiddleLeft, FontStyle.Bold);
                string[] mirror = { "Off", "Low", "Medium", "High" };
                guide.mirrorImages = new Image[4];
                for (int i = 0; i < 4; i++) { EDXUIKit.Btn(s, "Mirror " + mirror[i], i * 200, 192, 190, 64, mirror[i], 24, ub, "_Mirror" + mirror[i], out bt, out bi); guide.mirrorImages[i] = bi; }
                EDXUIKit.Btn(s, "Furniture", 0, 290, 390, 64, "Furniture", 24, ub, "_Furniture", out bt, out bi);
                guide.furnitureLabel = bt;
                var toggleGo = DefaultControls.CreateToggle(new DefaultControls.Resources());
                toggleGo.transform.SetParent(s.transform, false);
                var trt = (RectTransform)toggleGo.transform;
                trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0f, 1f);
                trt.anchoredPosition = new Vector2(420, -300);
                trt.sizeDelta = new Vector2(400, 40);
                var toggleText = toggleGo.GetComponentInChildren<Text>();
                toggleText.text = "Don't show when I arrive";
                toggleText.font = EDXUIKit.DefaultFont();
                toggleText.fontSize = 24;                 // the default toggle's label is 14 and grey: unreadable in VR
                toggleText.color = EDXUIKit.Ink;
                ((RectTransform)toggleText.transform).offsetMin = new Vector2(34, 0);
                foreach (var img in toggleGo.GetComponentsInChildren<Image>()) if (img.gameObject.name == "Background") ((RectTransform)img.transform).sizeDelta = new Vector2(28, 28);
                var toggle = toggleGo.GetComponent<Toggle>();
                toggle.isOn = false;
                UnityEventTools.AddStringPersistentListener(toggle.onValueChanged, new UnityAction<string>(ub.SendCustomEvent), "_DontShowChanged");
                guide.dontShowToggle = toggle;

                // the plaque / wrist orb
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "Welcome Orb";
                orb.transform.SetParent(root.transform, false);
                orb.transform.localScale = Vector3.one * 0.06f;
                orb.transform.localPosition = new Vector3(0.6f, 1.2f, 0f);
                orb.GetComponent<Renderer>().sharedMaterial = Mat("RBI Orb", "Standard", EDXUIKit.Rose);
                orb.GetComponent<Collider>().isTrigger = true;
                var plaque = orb.AddUdonSharpComponent<RBIWelcomePlaque>();
                plaque.guide = guide;
                plaque.orbRenderer = orb.GetComponent<Renderer>();
                plaque.orbCollider = orb.GetComponent<Collider>();

                guide.mirrors = Object.FindObjectsOfType<RBIMirror>();
                guide.furniture = Object.FindObjectOfType<RBIFurnitureColliders>();
                EditorUtility.SetDirty(guide); EditorUtility.SetDirty(night); EditorUtility.SetDirty(plaque);
                Debug.Log("[RBI World Kit] Welcome Guide made with Night Mode. It found " + guide.mirrors.Length + " RBI Mirror(s); add more in its Inspector. Write your own pages in the Card.");
                Done(root);
            });
        }

        // ---------------------------------------------------------------- guestbook

        [MenuItem(Menu + "Guestbook", false, 22)]
        public static void Guestbook()
        {
            EDXUIKit.WhenReady("the guestbook", new Type[] { typeof(RBIGuestbook) }, () =>
            {
                var scene = EditorSceneManager.GetActiveScene();
                var root = Root("RBI Guestbook");
                GameObject c = EDXUIKit.Canvas(scene, "Board", 900, 1000, 0.0011f);
                c.transform.SetParent(root.transform, false);
                c.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                // Hung like a noticeboard: a walnut frame and a felt backing behind the page, a brass ledge under it.
                var km = new KitMesh(3);
                km.Frame(0, new Vector3(0f, 1.6f, 0.005f), 0.99f, 1.1f, 0.06f, 0.05f);
                km.Box(1, new Vector3(0f, 1.6f, 0.025f), new Vector3(1.0f, 1.11f, 0.01f));
                km.Box(2, new Vector3(0f, 0.99f, -0.03f), new Vector3(1.05f, 0.025f, 0.1f));
                Model(root.transform, "Frame", km.Save("RBI Guestbook Frame"), WalnutMat(), Cork(), BrassMat());
                var gb = c.AddUdonSharpComponent<RBIGuestbook>();
                UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(gb);
                EDXUIKit.Img(c, "Background", 0, 0, 900, 1000, EDXUIKit.Night, true, EDXUIKit.PanelMaterial("Board", 0.05f, 0.004f, 0.5f));
                EDXUIKit.Txt(c, "Title", 40, 24, 820, 60, "GUESTBOOK", 40, EDXUIKit.Rose, TextAnchor.MiddleLeft, FontStyle.Bold);
                gb.headerText = EDXUIKit.Txt(c, "Header", 40, 94, 820, 40, "", 22, EDXUIKit.Dim, TextAnchor.MiddleLeft);
                gb.logText = EDXUIKit.Txt(c, "Log", 40, 150, 820, 640, "Waiting for visitors...", 24, EDXUIKit.Ink, TextAnchor.UpperLeft, FontStyle.Normal, false);
                gb.personalText = EDXUIKit.Txt(c, "You", 40, 800, 820, 40, "", 22, EDXUIKit.Lilac, TextAnchor.MiddleLeft);
                Text t; Image i;
                gb.signButton = EDXUIKit.Btn(c, "Sign", 40, 860, 820, 100, "Sign the guestbook", 32, ub, "_Sign", out t, out i);
                gb.signLabel = t;
                gb.wallet = Object.FindObjectOfType<RBIWallet>();
                EditorUtility.SetDirty(gb);
                Done(root);
            });
        }

        // ---------------------------------------------------------------- mirror

        [MenuItem(Menu + "Mirror (Off / Low / Medium / High)", false, 23)]
        public static void Mirror()
        {
            EDXUIKit.WhenReady("the mirror", new Type[] { typeof(RBIMirror) }, () =>
            {
                var scene = EditorSceneManager.GetActiveScene();
                var root = Root("RBI Mirror");
                var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
                glass.name = "Mirror";
                Object.DestroyImmediate(glass.GetComponent<Collider>());
                glass.transform.SetParent(root.transform, false);
                glass.transform.localPosition = new Vector3(0f, 1.5f, 0f);
                glass.transform.localScale = new Vector3(1.6f, 2f, 1f);
                var refl = glass.AddComponent<VRCMirrorReflection>();
                glass.SetActive(false);
                // A walnut frame round the glass, a smoked backing (so the wall doesn't show when it's off) and a brass ledge for the buttons.
                var km = new KitMesh(3);
                km.Frame(0, new Vector3(0f, 1.5f, -0.005f), 1.6f, 2f, 0.07f, 0.05f);
                km.Box(1, new Vector3(0f, 1.5f, 0.012f), new Vector3(1.62f, 2.02f, 0.01f));
                km.Box(2, new Vector3(0f, 0.35f, 0.0f), new Vector3(0.88f, 0.15f, 0.02f));
                Model(root.transform, "Frame", km.Save("RBI Mirror Frame"), WalnutMat(), Backing(), BrassMat());
                var m = root.AddUdonSharpComponent<RBIMirror>();
                UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(m);
                m.mirror = glass;
                m.reflection = refl;
                GameObject c = EDXUIKit.Canvas(scene, "Buttons", 820, 110, 0.001f);
                c.transform.SetParent(root.transform, false);
                c.transform.localPosition = new Vector3(0f, 0.35f, -0.015f);
                string[] names = { "Off", "Low", "Medium", "High" };
                Text t; Image i;
                for (int k = 0; k < 4; k++) EDXUIKit.Btn(c, names[k], k * 205, 0, 200, 110, names[k], 30, ub, "_Set" + names[k], out t, out i);
                EditorUtility.SetDirty(m);
                Done(root);
            });
        }

        // ---------------------------------------------------------------- reset + void

        [MenuItem(Menu + "Pickup Reset Button (finds every pickup)", false, 24)]
        public static void ResetButton()
        {
            EDXUIKit.WhenReady("the reset button", new Type[] { typeof(RBIPickupReset) }, () =>
            {
                var root = Root("RBI Pickup Reset");
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = "Button";
                b.transform.SetParent(root.transform, false);
                b.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                b.transform.localScale = new Vector3(0.3f, 0.15f, 0.05f);
                b.GetComponent<Renderer>().sharedMaterial = Mat("RBI Button", "Standard", EDXUIKit.Rose);
                // Modelled as in Harborlight Loft: a night-blue wall plate with a brass rim and a round rose push button. The box
                // keeps the collider and the script but isn't drawn.
                b.GetComponent<Renderer>().enabled = false;
                var km = new KitMesh(2);
                km.Box(0, new Vector3(0f, 1.2f, 0.012f), new Vector3(0.32f, 0.18f, 0.025f));
                km.Frame(1, new Vector3(0f, 1.2f, 0.0f), 0.32f, 0.18f, 0.012f, 0.03f);
                Model(root.transform, "Plate", km.Save("RBI Reset Plate"), Mat("RBI Board", "Standard", EDXUIKit.Night), BrassMat());
                var knob = new GameObject("Push Button");
                knob.transform.SetParent(root.transform, false);
                knob.transform.localPosition = new Vector3(0f, 1.2f, -0.001f);
                knob.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                knob.AddComponent<MeshFilter>().sharedMesh = Lathe("RBI Reset Push Button", new[] { new Vector2(0.001f, 0f), new Vector2(0.06f, 0f), new Vector2(0.06f, 0.02f), new Vector2(0.05f, 0.035f), new Vector2(0.001f, 0.04f) }, 32);
                knob.AddComponent<MeshRenderer>().sharedMaterial = Mat("RBI Button", "Standard", EDXUIKit.Rose);
                var reset = b.AddUdonSharpComponent<RBIPickupReset>();
                var synced = new List<VRCObjectSync>();
                var local = new List<GameObject>();
                foreach (VRC_Pickup p in Object.FindObjectsOfType<VRC_Pickup>(true))
                {
                    var s = p.GetComponent<VRCObjectSync>();
                    if (s != null) synced.Add(s); else local.Add(p.gameObject);
                }
                reset.syncedPickups = synced.ToArray();
                reset.localPickups = local.ToArray();
                var gacha = Object.FindObjectsOfType<UdonBehaviour>();
                var listen = new List<UdonBehaviour>();
                foreach (var u in gacha) if (u.programSource != null && u.programSource.name.Contains("RBIBaaGacha")) listen.Add(u);
                reset.listeners = listen.ToArray();
                EditorUtility.SetDirty(reset);
                Debug.Log("[RBI World Kit] Reset button: " + synced.Count + " synced and " + local.Count + " local pickups. Run it again after adding pickups, or edit its lists.");
                Done(root);
            });
        }

        [MenuItem(Menu + "Void Catcher (under the whole world)", false, 25)]
        public static void VoidCatcher()
        {
            EDXUIKit.WhenReady("the void catcher", new Type[] { typeof(RBIVoidCatcher) }, () =>
            {
                Bounds b = new Bounds(Vector3.zero, Vector3.one);
                bool any = false;
                foreach (Renderer r in Object.FindObjectsOfType<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                var root = Root("RBI Void Catcher");
                root.transform.position = new Vector3(b.center.x, b.min.y - 15f, b.center.z);
                var box = root.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(b.size.x + 200f, 10f, b.size.z + 200f);
                var v = root.AddUdonSharpComponent<RBIVoidCatcher>();
                var desc = Object.FindObjectOfType<VRC.SDKBase.VRC_SceneDescriptor>();
                if (desc != null && desc.spawns != null && desc.spawns.Length > 0) v.respawnPoint = desc.spawns[0];
                var picks = new List<GameObject>();
                foreach (VRC_Pickup p in Object.FindObjectsOfType<VRC_Pickup>(true)) picks.Add(p.gameObject);
                v.pickups = picks.ToArray();
                var parkers = new List<UdonBehaviour>();
                foreach (var u in Object.FindObjectsOfType<UdonBehaviour>()) if (u.programSource != null && u.programSource.name.Contains("RBIBaaGacha")) parkers.Add(u);
                v.parkers = parkers.ToArray();
                EditorUtility.SetDirty(v);
                if (desc != null && desc.RespawnHeightY > root.transform.position.y - 5f)
                    Debug.LogWarning("[RBI World Kit] Your scene descriptor's Respawn Height is above the void catcher: lower it below " + (root.transform.position.y - 5f) + " so the catcher is reached first.");
                Done(root);
            });
        }

        // ---------------------------------------------------------------- tip jar + supporters board

        // The jar's shape, turned round the up axis: outside up from the base, over the lip, then the inside back
        // down to the floor (radius, height in metres).
        private static readonly Vector2[] JarProfile =
        {
            new Vector2(0f, 0f), new Vector2(0.062f, 0f), new Vector2(0.071f, 0.008f), new Vector2(0.072f, 0.02f),
            new Vector2(0.072f, 0.128f), new Vector2(0.066f, 0.148f), new Vector2(0.05f, 0.16f), new Vector2(0.047f, 0.165f),
            new Vector2(0.047f, 0.186f), new Vector2(0.052f, 0.19f), new Vector2(0.049f, 0.194f), new Vector2(0.043f, 0.192f),
            new Vector2(0.043f, 0.166f), new Vector2(0.047f, 0.16f), new Vector2(0.062f, 0.147f), new Vector2(0.068f, 0.128f),
            new Vector2(0.068f, 0.02f), new Vector2(0.06f, 0.012f), new Vector2(0f, 0.012f),
        };

        /// A mesh turned from a profile, saved once in the Generated folder so scenes keep it.
        private static Mesh Lathe(string name, Vector2[] profile, int sides)
        {
            Folders();
            string path = Generated + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            int rows = profile.Length, cols = sides + 1;
            var verts = new Vector3[rows * cols];
            var uvs = new Vector2[rows * cols];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    float a = c * Mathf.PI * 2f / sides;
                    verts[r * cols + c] = new Vector3(Mathf.Sin(a) * profile[r].x, profile[r].y, Mathf.Cos(a) * profile[r].x);
                    uvs[r * cols + c] = new Vector2((float)c / sides, (float)r / (rows - 1));
                }
            var tris = new List<int>();
            for (int r = 0; r < rows - 1; r++)
                for (int c = 0; c < sides; c++)
                {
                    int i = r * cols + c;
                    // The angle runs clockwise seen from above (x = sin, z = cos), so this order puts the outside on the right of
                    // the profile as it's traced: up the outside of the jar faces out, back down the inside faces in.
                    tris.Add(i); tris.Add(i + 1); tris.Add(i + cols);
                    tris.Add(i + 1); tris.Add(i + cols + 1); tris.Add(i + cols);
                }
            // Rebuilt every time, so a mesh saved by an older version (wound inside out) is corrected in place.
            var mesh = existing != null ? existing : new Mesh { name = name };
            mesh.Clear();
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (existing == null) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// Clear glass. With E_DX Studio installed it's the E_DX Glass shader (edge glow, reflections); without it,
        /// Standard set to Transparent, so the coins still show through and it still catches highlights.
        private static Material Glass()
        {
            Shader edx = Shader.Find("E_DX/Studio/Glass");
            if (edx != null)
            {
                Material g = Mat("RBI Jar EDX Glass", "E_DX/Studio/Glass", Color.white);
                if (g.shader != edx) g.shader = edx;
                g.SetColor("_Tint", new Color(0.92f, 0.95f, 1f, 0.18f));
                EditorUtility.SetDirty(g);
                return g;
            }
            Material m = Mat("RBI Jar Glass", "Standard", new Color(0.82f, 0.92f, 1f, 0.22f));
            m.color = new Color(0.82f, 0.92f, 1f, 0.22f);
            m.SetFloat("_Mode", 3f);
            m.SetFloat("_Glossiness", 0.95f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        [MenuItem(Menu + "Tip Jar", false, 26)]
        public static void TipJar()
        {
            EDXUIKit.WhenReady("the tip jar", new Type[] { typeof(RBITipJar) }, () =>
            {
                var root = Root("RBI Tip Jar");
                // A real jar: a turned glass body with a shoulder, neck and lip (open, so you can see in), a brass
                // collar at the neck and a kraft-paper label with TIPS on it.
                var jar = new GameObject("Jar");
                jar.transform.SetParent(root.transform, false);
                jar.AddComponent<MeshFilter>().sharedMesh = Lathe("RBI Tip Jar Glass", JarProfile, 40);
                jar.AddComponent<MeshRenderer>().sharedMaterial = Glass();
                var hit = jar.AddComponent<CapsuleCollider>();
                hit.center = new Vector3(0f, 0.095f, 0f); hit.radius = 0.072f; hit.height = 0.19f;
                var collar = new GameObject("Collar");
                collar.transform.SetParent(root.transform, false);
                collar.AddComponent<MeshFilter>().sharedMesh = Lathe("RBI Tip Jar Collar", new[] { new Vector2(0.0475f, 0.163f), new Vector2(0.0485f, 0.166f), new Vector2(0.0485f, 0.182f), new Vector2(0.0475f, 0.185f) }, 40);
                Material brass = Mat("RBI Brass", "Standard", new Color(0.78f, 0.6f, 0.3f));
                brass.SetFloat("_Metallic", 0.85f); brass.SetFloat("_Glossiness", 0.6f);
                collar.AddComponent<MeshRenderer>().sharedMaterial = brass;
                var band = new GameObject("Label");
                band.transform.SetParent(root.transform, false);
                band.AddComponent<MeshFilter>().sharedMesh = Lathe("RBI Tip Jar Label", new[] { new Vector2(0.0712f, 0.05f), new Vector2(0.0712f, 0.1f) }, 40);
                band.AddComponent<MeshRenderer>().sharedMaterial = Mat("RBI Kraft Paper", "Standard", new Color(0.78f, 0.64f, 0.45f));
                var word = Tmp(root.transform, "Label Text", new Vector3(0f, 0.075f, -0.0725f), new Vector2(0.12f, 0.05f), 0.32f, TextAlignmentOptions.Center);
                word.text = "TIPS";
                word.fontStyle = FontStyles.Bold;
                word.color = new Color(0.35f, 0.2f, 0.12f);
                var tip = root.AddUdonSharpComponent<RBITipJar>();
                // The heap grows upwards from the jar's floor: a pivot on the floor, the coins' disc sitting on it.
                var heap = new GameObject("Coin Heap");
                heap.transform.SetParent(root.transform, false);
                heap.transform.localPosition = new Vector3(0f, 0.012f, 0f);
                var pile = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pile.name = "Pile";
                Object.DestroyImmediate(pile.GetComponent<Collider>());
                pile.transform.SetParent(heap.transform, false);
                pile.transform.localScale = new Vector3(0.118f, 0.01f, 0.118f);
                pile.transform.localPosition = new Vector3(0f, 0.01f, 0f);
                Material gold = Mat("RBI Coin", "Standard", new Color(0.95f, 0.75f, 0.3f));
                gold.SetFloat("_Metallic", 0.9f);
                pile.GetComponent<Renderer>().sharedMaterial = gold;
                tip.coinHeap = heap.transform;
                tip.heapBaseHeight = 0.02f;
                tip.heapMaxHeight = 0.1f;
                tip.mouthHeight = 0.2f;
                tip.coins = new Transform[10];
                for (int i = 0; i < 10; i++)
                {
                    var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    c.name = "Coin " + i;
                    Object.DestroyImmediate(c.GetComponent<Collider>());
                    c.transform.SetParent(root.transform, false);
                    c.transform.localScale = new Vector3(0.025f, 0.002f, 0.025f);
                    c.GetComponent<Renderer>().sharedMaterial = gold;
                    tip.coins[i] = c.transform;
                }
                var label = new GameObject("Thanks").AddComponent<TextMeshPro>();
                label.transform.SetParent(root.transform, false);
                label.transform.localPosition = new Vector3(0f, 0.32f, 0f);
                label.fontSize = 1.2f;
                label.alignment = TextAlignmentOptions.Center;
                ((RectTransform)label.transform).sizeDelta = new Vector2(1.2f, 0.3f);
                tip.thanksTmp = label;
                tip.wallet = Object.FindObjectOfType<RBIWallet>();
                EditorUtility.SetDirty(tip);
                Debug.Log("[RBI World Kit] Tip jar made. Set its Tip Product and Listing ID (prod_…) from vrchat.com > Marketplace before uploading.");
                Done(root);
            });
        }

        [MenuItem(Menu + "Supporters Board (shareholders / members)", false, 27)]
        public static void SupportersBoard()
        {
            EDXUIKit.WhenReady("the supporters board", new Type[] { typeof(RBIShareholderBoard), typeof(RBIStoreButton) }, () =>
            {
                var root = Root("RBI Supporters Board");
                // The board: a night-blue panel in a walnut frame, as in Harborlight Loft.
                var km = new KitMesh(3);
                km.Box(1, new Vector3(0f, 1.6f, 0.02f), new Vector3(2f, 1.3f, 0.02f));
                km.Frame(0, new Vector3(0f, 1.6f, 0.01f), 2f, 1.3f, 0.07f, 0.06f);
                Model(root.transform, "Board", km.Save("RBI Supporters Board"), WalnutMat(), Mat("RBI Board", "Standard", EDXUIKit.Night), BrassMat());
                var board = root.AddUdonSharpComponent<RBIShareholderBoard>();
                board.columns = new TextMeshPro[3];
                for (int i = 0; i < 3; i++) board.columns[i] = Tmp(root.transform, "Column " + (i + 1), new Vector3(-0.62f + i * 0.62f, 1.5f, 0f), new Vector2(0.58f, 0.95f), 0.5f, TextAlignmentOptions.Top);
                Tmp(root.transform, "Title", new Vector3(0f, 2.15f, 0f), new Vector2(1.9f, 0.2f), 1.1f, TextAlignmentOptions.Center).text = "SHAREHOLDERS";
                board.countLabel = Tmp(root.transform, "Count", new Vector3(0f, 2.0f, 0f), new Vector2(1.9f, 0.1f), 0.6f, TextAlignmentOptions.Center);
                board.emptyLabel = Tmp(root.transform, "Empty", new Vector3(0f, 1.6f, 0f), new Vector2(1.9f, 0.2f), 0.7f, TextAlignmentOptions.Center);
                board.emptyLabel.text = "Be the first!";
                board.pageLabel = Tmp(root.transform, "Page", new Vector3(0.85f, 1.0f, 0f), new Vector2(0.3f, 0.08f), 0.5f, TextAlignmentOptions.Right);
                for (int k = 0; k < 2; k++)
                {
                    var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    b.name = k == 0 ? "Join Button" : "Shareholder Button";
                    b.transform.SetParent(root.transform, false);
                    b.transform.localPosition = new Vector3(k == 0 ? -0.5f : 0.5f, 0.75f, 0f);
                    b.transform.localScale = new Vector3(0.8f, 0.18f, 0.04f);
                    b.GetComponent<Renderer>().sharedMaterial = Mat("RBI Button", "Standard", EDXUIKit.Rose);
                    var sb = b.AddUdonSharpComponent<RBIStoreButton>();
                    sb.action = k == 0 ? RBIStoreButton.GroupPage : RBIStoreButton.ListingOrStore;
                    sb.interactText = k == 0 ? "Join the group" : "Become a shareholder";
                    EditorUtility.SetDirty(sb);
                    Tmp(b.transform, "Label", new Vector3(0f, 0f, -0.6f), new Vector2(1f, 1f), 0.6f, TextAlignmentOptions.Center).text = k == 0 ? "JOIN" : "BECOME A SHAREHOLDER";
                }
                EditorUtility.SetDirty(board);
                Debug.Log("[RBI World Kit] Supporters board made. Set its Product, and each button's full grp_ ID / prod_ listing, before uploading. Turn on 'Owner Names in Udon' for the product on vrchat.com.");
                Done(root);
            });
        }

        private static TextMeshPro Tmp(Transform parent, string name, Vector3 pos, Vector2 size, float fontSize, TextAlignmentOptions align)
        {
            var t = new GameObject(name).AddComponent<TextMeshPro>();
            t.transform.SetParent(parent, false);
            t.transform.localPosition = pos;
            ((RectTransform)t.transform).sizeDelta = size;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = EDXUIKit.Ink;
            return t;
        }

        // ---------------------------------------------------------------- clock

        [MenuItem(Menu + "Digital Clock", false, 28)]
        public static void Clock()
        {
            EDXUIKit.WhenReady("the clock", new Type[] { typeof(RBIClock) }, () =>
            {
                var scene = EditorSceneManager.GetActiveScene();
                var root = Root("RBI Clock");
                GameObject c = EDXUIKit.Canvas(scene, "Face", 600, 260, 0.001f);
                c.transform.SetParent(root.transform, false);
                c.transform.localPosition = new Vector3(0f, 1.8f, 0f);
                EDXUIKit.Img(c, "Background", 0, 0, 600, 260, EDXUIKit.Night, true, EDXUIKit.PanelMaterial("Screen", 0.04f, 0f, 0f, 0.6f, 0.7f));
                var clock = c.AddUdonSharpComponent<RBIClock>();
                clock.timeText = EDXUIKit.Txt(c, "Time", 20, 20, 460, 160, "12:00", 120, EDXUIKit.Rose, TextAnchor.MiddleCenter, FontStyle.Bold);
                clock.amPmText = EDXUIKit.Txt(c, "AmPm", 480, 60, 100, 80, "PM", 40, EDXUIKit.Dim, TextAnchor.MiddleLeft);
                clock.dateText = EDXUIKit.Txt(c, "Date", 20, 190, 560, 50, "", 34, EDXUIKit.Ink, TextAnchor.MiddleCenter);
                EditorUtility.SetDirty(clock);
                Done(root);
            });
        }

        [MenuItem(Menu + "Help and Source (GitHub)", false, 60)]
        private static void Help() { Application.OpenURL("https://github.com/Edx-X11/RBI-Seedgen/wiki/World-Kit"); }
    }
}
#endif
