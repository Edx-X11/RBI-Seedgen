// RBI Punked: editor menus, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//   EDX Assets > Punked > Create Holo Ad Pillar          a column of light showing four original ads, in sync for everyone
//   EDX Assets > Punked > Create Neon Sign...            type the words; tubes are bent from the 5×7 letters
//   EDX Assets > Punked > Make Selected Buildings Lit    windows with rooms behind them, sized to each building
//   EDX Assets > Punked > Create Street Lamp with Haze   a lamp, its light and the glow in the air under it
//   EDX Assets > Punked > Make Wet Street Material       asphalt that soaks up the rain and the neon
//   EDX Assets > Punked > Create City Clock              lights in the windows follow the time of night
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using RBI.Core;
using RBI.WorldTools;

namespace RBI.Punked
{
    public static class RBIPunkedBuilder
    {
        private const string Folder = "Assets/EDX Assets/Punked";
        private const string Gen = Folder + "/Generated";
        private const string Menu = "EDX Assets/Punked/";

        private static void Folders() { RBITextureCanvas.EnsureFolder(Gen); }

        private static Vector3 Here()
        {
            return SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        }

        /// Moves t to where the middle of the Scene view meets a collider, a couple of centimetres off it, its front
        /// (-Z, where the tubes face) facing out. Leaves it where it is if the view looks at nothing.
        private static void OnSurface(Transform t)
        {
            var view = SceneView.lastActiveSceneView;
            if (view == null || view.camera == null) return;
            Ray ray = view.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            RaycastHit hit;
            if (!Physics.Raycast(ray, out hit, 500f)) { Debug.Log("[RBI Punked] Nothing with a collider in the middle of the Scene view: the sign is at the view's pivot instead."); return; }
            Vector3 up = Mathf.Abs(Vector3.Dot(hit.normal, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
            t.rotation = Quaternion.LookRotation(-hit.normal, up);
            t.position = hit.point + hit.normal * 0.02f;
        }

        private static Material Mat(string name, string shader)
        {
            Folders();
            string path = Gen + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            Shader s = Shader.Find(shader);
            if (s == null) { Debug.LogWarning("[RBI Punked] " + shader + " didn't compile: check the Console."); s = Shader.Find("Standard"); }
            m = new Material(s) { enableInstancing = true };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Mesh SaveMesh(Mesh m)
        {
            Folders();
            string path = Gen + "/" + m.name + ".asset";
            Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); return old; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ---------------------------------------------------------------- holo pillar

        private static readonly string[,] Ads =
        {
            { "BAA-COLA", "DRINK THE FIZZ" },
            { "RBINDUSTRIES", "BUILDING TOMORROW" },
            { "DAILY BAA", "FIND THE SHEEP" },
            { "NEON NOODLES", "OPEN ALL NIGHT" },
        };
        private static readonly Color[] AdColours = { new Color(1f, 0.3f, 0.45f), new Color(0.35f, 0.85f, 1f), new Color(0.6f, 1f, 0.55f), new Color(1f, 0.75f, 0.3f) };

        /// Four ads side by side, each a tall strip: the name running down in big letters, the line underneath, shapes.
        private static Texture2D AdAtlas()
        {
            Folders();
            string path = Gen + "/RBI Holo Ads.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            const int W = 256, H = 1024;
            var c = new RBITextureCanvas(W * 4, H, Color.black);
            for (int a = 0; a < 4; a++)
            {
                int x0 = a * W;
                Color ink = AdColours[a];
                c.Frame(x0 + 8, 8, W - 16, H - 16, 4, ink * 0.8f);
                // the name, one letter under another
                string name = Ads[a, 0];
                int scale = 7, step = 7 * scale + 18;
                int top = H - 80;
                for (int i = 0; i < name.Length && top - i * step > 260; i++)
                    if (name[i] != ' ') c.Text(name[i].ToString(), x0 + W / 2, top - i * step, scale, ink);
                // the line, small, at the bottom
                c.Text(Ads[a, 1], x0 + W / 2, 150, 2, Color.white * 0.9f);
                // a different shape on each: rings, bars, a sheep, a bowl's steam
                if (a == 0) { c.Ring(x0 + W / 2, 220, 40, 6, ink); c.Disc(x0 + W / 2, 220, 18, ink); }
                if (a == 1) for (int b = 0; b < 5; b++) c.Rect(x0 + 40 + b * 36, 190, 24, 20 + b * 12, ink);
                if (a == 2) { for (int k = 0; k < 6; k++) c.Disc(x0 + W / 2 + Mathf.Cos(k) * 30, 220 + Mathf.Sin(k) * 18, 22, ink); c.Disc(x0 + W / 2 + 48, 225, 14, Color.white); }
                if (a == 3) { c.Rect(x0 + 60, 190, W - 120, 26, ink); for (int k = 0; k < 3; k++) c.Line(x0 + 90 + k * 38, 220, x0 + 100 + k * 38, 270, 5, Color.white * 0.8f); }
                // scan noise so it reads as light, not paper
                for (int y = 0; y < H; y += 3) for (int x = x0; x < x0 + W; x++) c.Blend(x, y, Color.black, 0.25f);
            }
            return c.SaveAlbedo(Gen, "RBI Holo Ads", TextureWrapMode.Clamp);
        }

        /// A surface of revolution round +y from a profile (x = radius, y = height). Trace it with the outside on your right:
        /// up the outside of a pole, outwards along a base, inwards across a top.
        private static Mesh Lathe(string name, Vector2[] profile, int sides)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int p = 0; p < profile.Length; p++)
                for (int k = 0; k <= sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(a) * profile[p].x, profile[p].y, Mathf.Sin(a) * profile[p].x));
                }
            int row = sides + 1;
            for (int p = 0; p + 1 < profile.Length; p++)
                for (int k = 0; k < sides; k++)
                {
                    int a0 = p * row + k, b0 = a0 + row;
                    t.AddRange(new[] { a0, b0, a0 + 1, a0 + 1, b0, b0 + 1 });
                }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// The street lamp: plinth and pole, a curved arm reaching 0.62 m out, the lantern and its glass. Floor at y 0.
        /// The holo pillar's projector: a stepped plinth (sub-mesh 0) and its emitter ring (sub-mesh 1). Floor at y 0.
        private static Mesh ProjectorMesh()
        {
            var plinth = new Mesh { name = "plinth" };
            plinth.CombineMeshes(new[] {
                new CombineInstance { mesh = Lathe("o", new[] { new Vector2(0.001f, 0f), new Vector2(0.8f, 0f), new Vector2(0.8f, 0.06f), new Vector2(0.76f, 0.1f),
                                                                 new Vector2(0.74f, 0.14f), new Vector2(0.7f, 0.16f), new Vector2(0.66f, 0.16f) }, 48), transform = Matrix4x4.identity },
                new CombineInstance { mesh = Lathe("i", new[] { new Vector2(0.55f, 0.16f), new Vector2(0.5f, 0.12f), new Vector2(0.001f, 0.12f) }, 48), transform = Matrix4x4.identity } }, true, true);
            var ring = Lathe("r", new[] { new Vector2(0.66f, 0.161f), new Vector2(0.55f, 0.161f) }, 48);
            var m = new Mesh { name = "RBI Holo Projector" };
            m.CombineMeshes(new[] { new CombineInstance { mesh = plinth, transform = Matrix4x4.identity }, new CombineInstance { mesh = ring, transform = Matrix4x4.identity } }, false, true);
            m.RecalculateBounds();
            Unwrapping.GenerateSecondaryUVSet(m);
            Object.DestroyImmediate(plinth); Object.DestroyImmediate(ring);
            return m;
        }

        /// The neon sign's board trim: a brushed aluminium frame round the board and four stand-offs to the wall, built from
        /// Unity's own cube (so the faces point out) and saved as one mesh.
        private static Mesh BoardTrimMesh(float w, float h, float z, float depth)
        {
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            const float bar = 0.035f;
            var parts = new List<CombineInstance>();
            Action<Vector3, Vector3> box = (c, size) => parts.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(c, Quaternion.identity, size) });
            box(new Vector3(0f, (h + bar) * 0.5f, z), new Vector3(w + bar * 2f, bar, depth + 0.01f));
            box(new Vector3(0f, -(h + bar) * 0.5f, z), new Vector3(w + bar * 2f, bar, depth + 0.01f));
            box(new Vector3((w + bar) * 0.5f, 0f, z), new Vector3(bar, h, depth + 0.01f));
            box(new Vector3(-(w + bar) * 0.5f, 0f, z), new Vector3(bar, h, depth + 0.01f));
            foreach (float sx in new[] { -0.4f, 0.4f }) foreach (float sy in new[] { -0.35f, 0.35f })
                box(new Vector3(sx * w, sy * h, z + depth * 0.5f + 0.04f), new Vector3(0.03f, 0.03f, 0.08f));
            var m = new Mesh { name = "RBI Neon Board Trim " + w.ToString("0.00") + "x" + h.ToString("0.00") };
            m.CombineMeshes(parts.ToArray(), true, true);
            m.RecalculateBounds();
            Unwrapping.GenerateSecondaryUVSet(m);
            return m;
        }

        private static Mesh LampMesh()
        {
            var metal = new List<CombineInstance>();
            Action<Mesh, Matrix4x4> add = (mesh, at) => metal.Add(new CombineInstance { mesh = mesh, transform = at });
            add(Lathe("p", new[] { new Vector2(0.001f, 0f), new Vector2(0.22f, 0f), new Vector2(0.22f, 0.08f), new Vector2(0.17f, 0.14f), new Vector2(0.15f, 0.55f),
                                   new Vector2(0.17f, 0.6f), new Vector2(0.11f, 0.7f), new Vector2(0.075f, 0.78f), new Vector2(0.055f, 4.55f), new Vector2(0.07f, 4.6f),
                                   new Vector2(0.05f, 4.68f), new Vector2(0.001f, 4.72f) }, 16), Matrix4x4.identity);
            // The arm: eight short tubes along a quarter circle from the pole's top out to the lantern.
            Vector3 prev = new Vector3(0f, 4.5f, 0f);
            for (int i = 1; i <= 8; i++)
            {
                float a = i / 8f * Mathf.PI * 0.5f;
                Vector3 p = new Vector3(0.55f * (1f - Mathf.Cos(a)), 4.5f + 0.25f * Mathf.Sin(a), 0f) + new Vector3(0.07f * i / 8f, 0f, 0f);
                Vector3 d = p - prev;
                add(Lathe("a", new[] { new Vector2(0.025f, 0f), new Vector2(0.025f, d.magnitude) }, 8),
                    Matrix4x4.TRS(prev, Quaternion.FromToRotation(Vector3.up, d.normalized), Vector3.one));
                prev = p;
            }
            // The lantern: a hood, a cage and a rim, hung under the arm's end.
            add(Lathe("l", new[] { new Vector2(0.17f, -0.02f), new Vector2(0.19f, -0.01f), new Vector2(0.17f, 0.0f), new Vector2(0.2f, 0.11f), new Vector2(0.26f, 0.11f),
                                   new Vector2(0.24f, 0.13f), new Vector2(0.06f, 0.27f), new Vector2(0.001f, 0.28f) }, 16),
                Matrix4x4.Translate(new Vector3(0.62f, 4.52f, 0f)));
            var bulb = Lathe("b", new[] { new Vector2(0.001f, -0.07f), new Vector2(0.14f, -0.05f), new Vector2(0.165f, 0.0f) }, 16);
            var metalMesh = new Mesh { name = "metal", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            metalMesh.CombineMeshes(metal.ToArray(), true, true);
            var lamp = new Mesh { name = "RBI Street Lamp", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            lamp.CombineMeshes(new[] { new CombineInstance { mesh = metalMesh, transform = Matrix4x4.identity },
                                       new CombineInstance { mesh = bulb, transform = Matrix4x4.Translate(new Vector3(0.62f, 4.52f, 0f)) } }, false, true);
            lamp.RecalculateBounds();
            Unwrapping.GenerateSecondaryUVSet(lamp);
            foreach (CombineInstance c in metal) Object.DestroyImmediate(c.mesh);
            Object.DestroyImmediate(metalMesh); Object.DestroyImmediate(bulb);
            return lamp;
        }

        private static Mesh Cylinder(string name, float radius, float height, int sides, bool cone, float topRadius)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(dir * (cone ? radius : radius)); uv.Add(new Vector2(s / (float)sides, cone ? 1f : 0f));
                v.Add(dir * (cone ? topRadius : radius) + Vector3.up * height); uv.Add(new Vector2(s / (float)sides, cone ? 0f : 1f));
            }
            for (int s = 0; s < sides; s++) { int i = s * 2; t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i + 2); t.Add(i + 1); t.Add(i + 3); }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        [MenuItem(Menu + "Create Holo Ad Pillar", false, 20)]
        public static void HoloPillar()
        {
            EDXUIKit.WhenReady("the holo pillar", new Type[] { typeof(RBIHoloAdPlayer) }, () =>
            {
                var root = new GameObject("RBI Holo Ad Pillar");
                Undo.RegisterCreatedObjectUndo(root, "Holo pillar");
                root.transform.position = Here();
                var beam = new GameObject("Beam");
                beam.transform.SetParent(root.transform, false);
                beam.AddComponent<MeshFilter>().sharedMesh = SaveMesh(Cylinder("RBI Holo Pillar", 0.6f, 6f, 40, false, 0.6f));
                var r = beam.AddComponent<MeshRenderer>();
                Material m = Mat("RBI Holo Ads", "RBI/Punked/Holo Pillar");
                m.SetTexture("_Ads", AdAtlas());
                m.SetVector("_Frames", new Vector4(4, 1, 0, 0));
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                var baseRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                baseRing.name = "Projector";
                baseRing.transform.SetParent(root.transform, false);
                baseRing.transform.localScale = new Vector3(1.5f, 0.08f, 1.5f);
                baseRing.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                // The projector you see is turned, as in Harborlight Loft: a stepped dark-metal plinth with a glowing emitter ring.
                // The cylinder keeps its collider but isn't drawn.
                baseRing.GetComponent<Renderer>().enabled = false;
                var proj = new GameObject("Projector Model");
                proj.transform.SetParent(root.transform, false);
                proj.AddComponent<MeshFilter>().sharedMesh = SaveMesh(ProjectorMesh());
                Material dark = Mat("RBI Lamp Metal", "Standard");
                dark.color = new Color(0.11f, 0.11f, 0.13f); dark.SetFloat("_Glossiness", 0.45f); dark.SetFloat("_Metallic", 0.6f);
                Material ring = Mat("RBI Holo Emitter", "RBI/Punked/Neon");
                ring.SetColor("_Colour", new Color(0.5f, 0.85f, 1f)); ring.SetFloat("_Intensity", 3f);
                proj.AddComponent<MeshRenderer>().sharedMaterials = new[] { dark, ring };
                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(root.transform, false);
                glow.transform.localPosition = new Vector3(0f, 2f, 0f);
                glow.type = LightType.Point; glow.range = 6f; glow.intensity = 1.2f; glow.color = new Color(0.5f, 0.85f, 1f);
                glow.lightmapBakeType = LightmapBakeType.Baked;
                var player = root.AddUdonSharpComponent<RBIHoloAdPlayer>();
                player.pillars = new Renderer[] { r };
                player.frames = 4;
                EditorUtility.SetDirty(player);
                Done(root, "Holo pillar made with four original ads. Paint your own ads into an atlas (frames side by side) and set it on the material's Ad atlas.");
            });
        }

        // ---------------------------------------------------------------- neon sign

        [MenuItem(Menu + "Create Neon Sign...", false, 21)]
        public static void NeonSignMenu() { NeonSignWindow.Open(); }

        public class NeonSignWindow : EditorWindow
        {
            private string text = "OPEN";
            private Color colour = new Color(1f, 0.25f, 0.75f);
            private float letterHeight = 0.5f, glow = 2.2f, thickness = 1f, broken = 0f;
            private bool spell = false, backboard = true, onSurface = true;
            private Color boardColour = new Color(0.086f, 0.047f, 0.07f);
            private int who = RBINeonSign.JustMe;
            private static readonly string[] Who = { "Everyone (switches it for everyone)", "Just whoever clicks (only for them)", "Keepers only (for everyone)" };

            public static void Open()
            {
                var w = GetWindow<NeonSignWindow>(true, "RBI Neon Sign", true);
                w.minSize = new Vector2(440, 380);
                w.maxSize = new Vector2(640, 420);
            }

            private void OnGUI()
            {
                EditorGUIUtility.labelWidth = 190;   // room for the longer labels
                text = EditorGUILayout.TextField(new GUIContent("Words", "A-Z, 0-9 and - . ' : ! / + &. Anything else is left as a gap."), text);
                string gaps = "";
                foreach (char ch in (text ?? "").ToUpperInvariant()) if (ch != ' ' && RBITextureCanvas.GlyphBits(ch) == null && gaps.IndexOf(ch) < 0) gaps += ch;
                EditorGUILayout.LabelField(" ", gaps.Length == 0 ? "Every letter can be drawn." : "Left as gaps: " + gaps, EditorStyles.miniLabel);
                colour = EditorGUILayout.ColorField("Colour", colour);
                glow = EditorGUILayout.Slider(new GUIContent("Glow strength", "How bright the tubes are. Without post-processing bloom the colour is kept; with bloom, higher means a bigger glow."), glow, 0.5f, 8f);
                letterHeight = EditorGUILayout.Slider("Letter height (m)", letterHeight, 0.1f, 3f);
                thickness = EditorGUILayout.Slider("Tube thickness", thickness, 0.5f, 2f);
                spell = EditorGUILayout.Toggle("Spell out when switched on", spell);
                broken = EditorGUILayout.Slider("Broken (stutters)", broken, 0f, 1f);
                backboard = EditorGUILayout.Toggle("Backboard", backboard);
                using (new EditorGUI.DisabledScope(!backboard)) boardColour = EditorGUILayout.ColorField("Backboard colour", boardColour);
                who = EditorGUILayout.Popup(new GUIContent("Who can switch it", "Keepers: the instance owner, or the master when the owner isn't here."), who, Who);
                onSurface = EditorGUILayout.Toggle(new GUIContent("Put it on the wall I'm looking at", "Places the sign where the middle of the Scene view meets a collider, facing out from it."), onSurface);
                EditorGUILayout.Space();
                if (GUILayout.Button("Make the sign", GUILayout.Height(30)))
                {
                    MakeNeon(text, colour, letterHeight, spell, broken, glow, thickness, backboard, boardColour, who, onSurface);
                    Close();
                }
            }
        }

        /// One tube mesh per letter: thin bars along every pair of neighbouring cells in the 5×7 letter, with round joints.
        private static Mesh LetterTube(char ch, float cell, float thick, string name)
        {
            string g = RBITextureCanvas.GlyphBits(ch);
            if (g == null) return null;
            var combine = new List<CombineInstance>();
            Mesh bar = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            Mesh ball = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            Func<int, int, bool> on = (r, c) => r >= 0 && r < 7 && c >= 0 && c < 5 && g[r * 5 + c] == '#';
            for (int r = 0; r < 7; r++)
                for (int c = 0; c < 5; c++)
                {
                    if (!on(r, c)) continue;
                    Vector3 p = new Vector3(c * cell, (6 - r) * cell, 0f);
                    combine.Add(new CombineInstance { mesh = ball, transform = Matrix4x4.TRS(p, Quaternion.identity, Vector3.one * thick) });
                    int[,] nb = { { 0, 1 }, { 1, 0 }, { 1, 1 }, { 1, -1 } };
                    for (int k = 0; k < 4; k++)
                    {
                        int r2 = r + nb[k, 0], c2 = c + nb[k, 1];
                        if (!on(r2, c2)) continue;
                        if (k >= 2 && (on(r + nb[k, 0], c) || on(r, c2))) continue;   // diagonal only where there's no corner already
                        Vector3 q = new Vector3(c2 * cell, (6 - r2) * cell, 0f);
                        Vector3 mid = (p + q) * 0.5f, d = q - p;
                        combine.Add(new CombineInstance { mesh = bar, transform = Matrix4x4.TRS(mid, Quaternion.FromToRotation(Vector3.up, d), new Vector3(thick, d.magnitude * 0.5f, thick)) });
                    }
                }
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.CombineMeshes(combine.ToArray(), true, true);
            m.RecalculateBounds();
            return m;
        }

        public static void MakeNeon(string text, Color colour, float height, bool spell, float broken)
        {
            MakeNeon(text, colour, height, spell, broken, 2.2f, 1f, true, new Color(0.086f, 0.047f, 0.07f), RBINeonSign.JustMe, false);
        }

        public static void MakeNeon(string text, Color colour, float height, bool spell, float broken, float glow, float thickness,
            bool backboard, Color boardColour, int who, bool onSurface)
        {
            EDXUIKit.WhenReady("the neon sign", new Type[] { typeof(RBINeonSign) }, () =>
            {
                var root = new GameObject("RBI Neon Sign (" + text + ")");
                Undo.RegisterCreatedObjectUndo(root, "Neon sign");
                root.transform.position = Here();
                if (onSurface) OnSurface(root.transform);
                float cell = height / 6f, thick = cell * 0.35f * thickness;
                string key = ColorUtility.ToHtmlStringRGB(colour) + (broken > 0f ? "_b" : "") + "_g" + Mathf.RoundToInt(glow * 10);
                Material m = Mat("RBI Neon " + key, "RBI/Punked/Neon");
                m.SetColor("_Colour", colour);
                m.SetFloat("_Broken", broken);
                m.SetFloat("_Intensity", glow);
                var tubes = new List<Renderer>();
                float x = -(text.Length * 6f * cell) / 2f;
                foreach (char ch in text.ToUpperInvariant())
                {
                    if (ch != ' ')
                    {
                        Mesh mesh = LetterTube(ch, cell, thick, "RBI Neon " + (int)ch + " " + Mathf.RoundToInt(height * 100) + "_" + Mathf.RoundToInt(thickness * 100));
                        if (mesh != null)
                        {
                            var go = new GameObject("Letter " + ch);
                            go.transform.SetParent(root.transform, false);
                            go.transform.localPosition = new Vector3(x, 0f, 0f);
                            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh);
                            var r = go.AddComponent<MeshRenderer>();
                            r.sharedMaterial = m;
                            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            tubes.Add(r);
                        }
                    }
                    x += 6f * cell;
                }
                var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
                back.name = "Backboard";
                back.transform.SetParent(root.transform, false);
                back.transform.localPosition = new Vector3(-cell * 0.5f, height * 0.5f, cell * 0.6f);
                back.transform.localScale = new Vector3(text.Length * 6f * cell + cell * 2f, height + cell * 3f, cell * 0.3f);
                Material boardMat = Mat("RBI Neon Backboard " + ColorUtility.ToHtmlStringRGB(boardColour), "Standard");
                boardMat.color = boardColour;
                boardMat.SetFloat("_Glossiness", 0.35f);
                back.GetComponent<Renderer>().sharedMaterial = boardMat;
                if (!backboard)
                {
                    // no board to see, but keep a collider to click
                    back.GetComponent<Renderer>().enabled = false;
                }
                else
                {
                    // A finished sign, as in Harborlight Loft: an aluminium frame round the board and stand-offs to the wall.
                    Vector3 bs = back.transform.localScale;
                    var trim = new GameObject("Board Trim");
                    trim.transform.SetParent(root.transform, false);
                    trim.transform.localPosition = new Vector3(back.transform.localPosition.x, back.transform.localPosition.y, 0f);
                    trim.AddComponent<MeshFilter>().sharedMesh = SaveMesh(BoardTrimMesh(bs.x, bs.y, back.transform.localPosition.z, bs.z));
                    Material alu = Mat("RBI Sign Aluminium", "Standard");
                    alu.color = new Color(0.7f, 0.71f, 0.73f); alu.SetFloat("_Glossiness", 0.55f); alu.SetFloat("_Metallic", 0.85f);
                    trim.AddComponent<MeshRenderer>().sharedMaterial = alu;
                }
                var light = new GameObject("Glow").AddComponent<Light>();
                light.transform.SetParent(root.transform, false);
                light.transform.localPosition = new Vector3(0f, height * 0.5f, -height * 0.6f);
                light.type = LightType.Point; light.color = colour; light.range = height * 3f; light.intensity = 1.2f;
                // Realtime: the sign dims and switches it, and a baked light would stay lit on the walls when it's off.
                light.lightmapBakeType = LightmapBakeType.Realtime;
                light.shadows = LightShadows.None;
                var sign = back.AddUdonSharpComponent<RBINeonSign>();
                sign.whoCanSwitch = who;
                sign.tubes = tubes.ToArray();
                sign.spellOut = spell;
                sign.glowLight = light;
                EditorUtility.SetDirty(sign);
                Done(root, "Neon sign made: click it in VRChat to switch it (" + (who == RBINeonSign.JustMe ? "just for whoever clicks" : who == RBINeonSign.Keepers ? "keepers only, for everyone" : "for everyone") + "). Letters it can't draw (only A–Z, 0–9 and - . ' : ! / + &) are left as gaps.");
            });
        }

        // ---------------------------------------------------------------- buildings, lamps, streets

        [MenuItem(Menu + "Make Selected Buildings Lit", false, 22)]
        public static void LitBuildings()
        {
            int n = 0;
            foreach (GameObject go in Selection.gameObjects)
            {
                var r = go.GetComponent<Renderer>();
                if (r == null) continue;
                Vector3 size = r.bounds.size;
                int across = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(size.x, size.z) / 3.2f));
                int up = Mathf.Max(1, Mathf.RoundToInt(size.y / 3.2f));
                Material m = Mat("RBI Lit Windows " + across + "x" + up + " " + (n % 6), "RBI/Punked/Lit Windows");
                m.SetVector("_Grid", new Vector4(across, up, 0, 0));
                m.SetFloat("_Seed", n % 6 + 1);
                Undo.RecordObject(r, "Lit windows");
                r.sharedMaterial = m;
                n++;
            }
            Debug.Log("[RBI Punked] " + n + " building(s) given lit windows, one window about every 3.2 m. Each face of a cube shows its own grid; a box UV'd 0 to 1 per face works best. With an RBI City Clock in the world they follow the time by themselves; without one they keep the material's share of lit rooms.");
        }

        [MenuItem(Menu + "Create Street Lamp with Haze", false, 23)]
        public static void StreetLamp()
        {
            var root = new GameObject("RBI Street Lamp");
            Undo.RegisterCreatedObjectUndo(root, "Street lamp");
            root.transform.position = Here();
            // A modelled lamp, as in Harborlight Loft: a fluted cast plinth, a tapering pole, a curved arm and a lantern with a
            // glowing glass underneath. One mesh, two materials (metal and bulb).
            var lamp = new GameObject("Lamp");
            lamp.transform.SetParent(root.transform, false);
            lamp.AddComponent<MeshFilter>().sharedMesh = SaveMesh(LampMesh());
            Material metal = Mat("RBI Lamp Metal", "Standard");
            metal.color = new Color(0.11f, 0.11f, 0.13f); metal.SetFloat("_Glossiness", 0.45f); metal.SetFloat("_Metallic", 0.6f);
            Material bulb = Mat("RBI Lamp Bulb", "RBI/Punked/Neon");
            bulb.SetColor("_Colour", new Color(1f, 0.72f, 0.4f));
            bulb.SetFloat("_Intensity", 4f);
            lamp.AddComponent<MeshRenderer>().sharedMaterials = new[] { metal, bulb };
            GameObjectUtility.SetStaticEditorFlags(lamp, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            var poleCol = lamp.AddComponent<CapsuleCollider>();
            poleCol.center = new Vector3(0f, 2.45f, 0f); poleCol.height = 4.9f; poleCol.radius = 0.12f;
            var spot = new GameObject("Light").AddComponent<Light>();
            spot.transform.SetParent(root.transform, false);
            spot.transform.localPosition = new Vector3(0.62f, 4.62f, 0f);
            spot.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            spot.type = LightType.Spot; spot.spotAngle = 80f; spot.range = 9f; spot.intensity = 2.2f;
            spot.color = new Color(1f, 0.75f, 0.45f);
            spot.lightmapBakeType = LightmapBakeType.Baked;
            var haze = new GameObject("Haze");
            haze.transform.SetParent(root.transform, false);
            haze.transform.localPosition = new Vector3(0.62f, 4.62f, 0f);
            haze.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
            haze.AddComponent<MeshFilter>().sharedMesh = SaveMesh(Cylinder("RBI Haze Cone", 0.12f, 4.62f, 24, true, 2.4f));
            var hr = haze.AddComponent<MeshRenderer>();
            hr.sharedMaterial = Mat("RBI Lamp Haze", "RBI/Punked/Haze");
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Done(root, "Street lamp made. The haze shows rain falling through the light while RBI Atmos says it's raining.");
        }

        [MenuItem(Menu + "Make Wet Street Material", false, 24)]
        public static void WetStreet()
        {
            Material m = Mat("RBI Wet Street", "RBI/Punked/Wet Street");
            Selection.activeObject = m;
            EditorGUIUtility.PingObject(m);
            Debug.Log("[RBI Punked] Wet Street material made. Put a box-projected reflection probe over the street so the neon shows in the puddles.");
        }

        [MenuItem(Menu + "Create City Clock", false, 25)]
        public static void CityClock()
        {
            EDXUIKit.WhenReady("the city clock", new Type[] { typeof(RBICityWindows) }, () =>
            {
                var go = new GameObject("RBI City Clock");
                Undo.RegisterCreatedObjectUndo(go, "City clock");
                var cw = go.AddUdonSharpComponent<RBICityWindows>();
                var list = new List<Renderer>();
                foreach (Renderer r in Object.FindObjectsOfType<Renderer>())
                    if (r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "RBI/Punked/Lit Windows") list.Add(r);
                cw.buildings = list.ToArray();
                EditorUtility.SetDirty(cw);
                Done(go, "City clock made. Every Lit Windows building follows it, including ones you make later (" + list.Count + " in the scene now).");
            });
        }

        private static void Done(GameObject go, string message)
        {
            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
            Debug.Log("[RBI Punked] " + message);
        }

        [MenuItem(Menu + "Help and Source (GitHub)", false, 60)]
        private static void Help() { Application.OpenURL("https://github.com/Edx-X11/RBI-Seedgen/wiki/Punked"); }
    }
}
#endif
