// RBI Atmos: editor menus, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//   EDX Assets > Atmos > Create Weather              the weather (rain/snow rings, sounds, lightning) and its panel
//   EDX Assets > Atmos > Make Selected Indoor Zones  rain stops and sounds muffle inside the selected rooms
//   EDX Assets > Atmos > Make Wet Surface Material   a material that gets wet, puddles and takes snow with the weather
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;
using Object = UnityEngine.Object;
using RBI.Core;

namespace RBI.Atmos
{
    public static class RBIAtmosBuilder
    {
        private const string LayoutVersion = "1";
        private const string Folder = "Assets/EDX Assets/Atmos";
        private const string Generated = Folder + "/Generated";

        private static string PrefabPath()
        {
            string runtime = EDXUIKit.FolderOf(typeof(RBIWeather), Folder + "/Runtime");
            return System.IO.Path.GetDirectoryName(runtime).Replace('\\', '/') + "/RBI Weather.prefab";
        }

        [MenuItem("EDX Assets/Atmos/Create Weather", false, 20)]
        [MenuItem("GameObject/EDX Assets/Weather", false, 15)]
        public static void CreateWeather()
        {
            if (Object.FindObjectOfType<RBIWeather>() != null &&
                !EditorUtility.DisplayDialog("RBI Atmos", "This scene already has RBI Weather. Add another?", "Add", "Cancel")) return;
            Type[] types = { typeof(RBIWeather), typeof(RBIIndoorZone) };
            EDXUIKit.WhenReady("the weather", types, () =>
            {
                string path = PrefabPath();
                if (!EDXUIKit.PrefabIsCurrent(path, LayoutVersion) && !EDXUIKit.BuildPrefab(path, Build)) return;
                GameObject go = EDXUIKit.PlacePrefab(path, "Create Weather");
                if (go != null) UseSceneSun(go.GetComponentInChildren<RBIWeather>());
            });
        }

        /// Points the weather at the scene's brightest directional light (the sun), if it has none.
        private static void UseSceneSun(RBIWeather w)
        {
            if (w == null || w.sun != null) return;
            Light best = null;
            foreach (Light l in Object.FindObjectsOfType<Light>())
                if (l.type == LightType.Directional && (best == null || l.intensity > best.intensity)) best = l;
            if (best == null) return;
            Undo.RecordObject(w, "Weather sun");
            w.sun = best;
            EditorUtility.SetDirty(w);
            UdonSharpEditorUtility.CopyProxyToUdon(w);
            if (best.lightmapBakeType == LightmapBakeType.Baked)
                Debug.LogWarning("[RBI Atmos] The sun (" + best.name + ") is Baked: dimming it for clouds won't show. Set it to Mixed or Realtime if you want that.");
        }

        private static GameObject Build(UnityEngine.SceneManagement.Scene scene)
        {
            EDXUIKitFolders();
            var root = new GameObject("RBI Weather");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            EDXUIKit.MarkLayout(root, LayoutVersion);
            var weather = root.AddUdonSharpComponent<RBIWeather>();
            UdonBehaviour ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(weather);
            if (ub == null || ub.programSource == null) { Object.DestroyImmediate(root); return null; }

            // rain and snow rings: three nested open cylinders that follow the player's head
            var ring = new GameObject("Precipitation");
            ring.transform.SetParent(root.transform, false);
            ring.AddComponent<MeshFilter>().sharedMesh = RingMesh();
            var mr = ring.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat("RBI Precipitation", "RBI/Atmos/Precipitation");
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            weather.precipitation = mr;

            // sounds, made from scratch the first time
            weather.rainSound = Loop(root, "Rain Sound", AtmosSounds.Rain(Generated));
            weather.windSound = Loop(root, "Wind Sound", AtmosSounds.Wind(Generated));
            var thunder = new GameObject("Thunder Sound").AddComponent<AudioSource>();
            thunder.transform.SetParent(root.transform, false);
            thunder.playOnAwake = false;
            thunder.spatialBlend = 0f;
            thunder.volume = 0.9f;
            weather.thunderSound = thunder;
            weather.thunderClips = new AudioClip[] { AtmosSounds.Thunder(Generated, 0), AtmosSounds.Thunder(Generated, 1), AtmosSounds.Thunder(Generated, 2) };

            // the panel: pick the weather
            GameObject panel = EDXUIKit.Canvas(scene, "Weather Panel", 760, 420, 0.0012f);
            panel.transform.SetParent(root.transform, false);
            panel.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            EDXUIKit.Img(panel, "Background", 0, 0, 760, 420, EDXUIKit.Night, true, EDXUIKit.PanelMaterial("Board", 0.05f, 0.004f, 0.5f));
            EDXUIKit.Txt(panel, "Title", 36, 22, 600, 50, "RBI ATMOS: WEATHER", 32, EDXUIKit.Rose, TextAnchor.MiddleLeft, FontStyle.Bold);
            string[] labels = { "Clear", "Cloudy", "Drizzle", "Rain", "Storm", "Fog", "Snow", "Neon rain" };
            string[] events = { "_SetClear", "_SetCloudy", "_SetDrizzle", "_SetRain", "_SetStorm", "_SetFog", "_SetSnow", "_SetNeonRain" };
            for (int i = 0; i < labels.Length; i++)
            {
                Text t; Image img;
                EDXUIKit.Btn(panel, labels[i], 36 + (i % 4) * 176, 96 + (i / 4) * 120, 160, 100, labels[i], 26, ub, events[i], out t, out img);
            }
            EDXUIKit.Txt(panel, "Help", 36, 340, 690, 56, "Everyone sees the weather you pick. It fades over 20 seconds.", 20, EDXUIKit.Dim, TextAnchor.MiddleLeft);

            EditorUtility.SetDirty(weather);
            return root;
        }

        private static AudioSource Loop(GameObject root, string name, AudioClip clip)
        {
            var a = new GameObject(name).AddComponent<AudioSource>();
            a.transform.SetParent(root.transform, false);
            a.clip = clip;
            a.loop = true;
            a.playOnAwake = true;
            a.volume = 0f;          // RBI Weather fades it in
            a.spatialBlend = 0f;    // weather is all around you
            return a;
        }

        private static void EDXUIKitFolders()
        {
            if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder(Folder, "Generated");
        }

        private static Material Mat(string name, string shader)
        {
            EDXUIKitFolders();
            string path = Generated + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var s = Shader.Find(shader);
            if (s == null) { Debug.LogWarning("[RBI Atmos] " + shader + " didn't compile: check the Console for shader errors."); s = Shader.Find("Unlit/Transparent"); }
            m = new Material(s);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// Three open cylinders (radius 2.5, 6 and 12 m, 18 m tall, centred on the head). Vertex colour red = which layer.
        private static Mesh RingMesh()
        {
            string path = Generated + "/RBI Precipitation Rings.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            float[] radii = { 2.5f, 6f, 12f };
            const int Sides = 32;
            const float Half = 9f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var tri = new List<int>();
            for (int l = 0; l < radii.Length; l++)
            {
                int start = v.Count;
                float layer = l / (float)(radii.Length - 1);
                for (int s = 0; s <= Sides; s++)
                {
                    float a = s / (float)Sides * Mathf.PI * 2f;
                    Vector3 p = new Vector3(Mathf.Cos(a) * radii[l], 0f, Mathf.Sin(a) * radii[l]);
                    // u repeats more on the bigger rings so streak spacing stays even
                    float u = s / (float)Sides * radii[l] / 2.5f;
                    v.Add(p + Vector3.down * Half); uv.Add(new Vector2(u, 0f)); col.Add(new Color(layer, 0, 0, 1));
                    v.Add(p + Vector3.up * Half); uv.Add(new Vector2(u, 1f)); col.Add(new Color(layer, 0, 0, 1));
                }
                for (int s = 0; s < Sides; s++)
                {
                    int i = start + s * 2;
                    tri.Add(i); tri.Add(i + 1); tri.Add(i + 2);
                    tri.Add(i + 2); tri.Add(i + 1); tri.Add(i + 3);
                }
            }
            var m = new Mesh { name = "RBI Precipitation Rings" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(col); m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.bounds = new Bounds(Vector3.zero, new Vector3(30f, 30f, 30f));   // never culled while you stand inside it
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        [MenuItem("EDX Assets/Atmos/Make Selected Indoor Zones", false, 21)]
        public static void MakeIndoor()
        {
            var weather = Object.FindObjectOfType<RBIWeather>();
            if (weather == null) { EditorUtility.DisplayDialog("RBI Atmos", "Add the weather first (EDX Assets > Atmos > Create Weather).", "OK"); return; }
            if (Selection.gameObjects.Length == 0) { EditorUtility.DisplayDialog("RBI Atmos", "Select your rooms (their walls and floors) first.", "OK"); return; }
            EDXUIKit.WhenReady("indoor zones", new Type[] { typeof(RBIIndoorZone) }, () =>
            {
                int made = 0;
                foreach (GameObject sel in Selection.gameObjects)
                {
                    Renderer[] rs = sel.GetComponentsInChildren<Renderer>();
                    if (rs.Length == 0) continue;
                    Bounds b = rs[0].bounds;
                    foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                    var zone = new GameObject("Indoor Zone (" + sel.name + ")");
                    Undo.RegisterCreatedObjectUndo(zone, "Indoor zone");
                    zone.transform.position = b.center;
                    var box = zone.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = b.size - new Vector3(0.2f, 0f, 0.2f);   // a little inside the walls
                    var z = zone.AddUdonSharpComponent<RBIIndoorZone>();
                    z.weather = weather;
                    EditorUtility.SetDirty(z);
                    made++;
                }
                Debug.Log("[RBI Atmos] " + made + " indoor zone(s) made. Check each box covers the room (it's a trigger: players walk through it).");
            });
        }

        [MenuItem("EDX Assets/Atmos/Make Wet Surface Material", false, 22)]
        public static void WetMaterial()
        {
            var m = Mat("RBI Wet Surface", "RBI/Atmos/Wet Surface");
            Selection.activeObject = m;
            EditorGUIUtility.PingObject(m);
        }

        [MenuItem("EDX Assets/Atmos/Help and Source (GitHub)", false, 50)]
        private static void Help()
        {
            Application.OpenURL("https://github.com/Edx-X11/RBI-Seedgen/wiki/Atmos");
        }
    }
}
#endif
