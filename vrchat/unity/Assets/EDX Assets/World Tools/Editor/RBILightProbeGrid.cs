// RBI World Tools, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RBI.WorldTools
{
    /// <summary>
    /// Menu: EDX Assets > World Tools > Light Probe Grid (first written for Maddie's cozy world)
    /// Fills a room with a 3D grid of light probes (three heights by default), skips probes
    /// that sit inside colliders, and adds a tight cluster around every baked/mixed point or
    /// spot light so the light/shadow boundary gets denser probes.
    /// Editor-only: lives in an Editor folder and is never included in the uploaded world.
    /// </summary>
    public class RBILightProbeGrid : EditorWindow
    {
        private const string GroupName = "RBI Light Probes";

        [SerializeField] private Vector3 center = new Vector3(0f, 1.5f, 0f);
        [SerializeField] private Vector3 size = new Vector3(8f, 3f, 8f);
        [SerializeField] private float inset = 0.3f;
        [SerializeField] private float spacing = 1.5f;
        [SerializeField] private float heightLow = 0.4f;
        [SerializeField] private float heightMid = 1.2f;
        [SerializeField] private float heightHigh = 2.0f;
        [SerializeField] private bool skipInsideColliders = true;
        [SerializeField] private float colliderCheckRadius = 0.12f;
        [SerializeField] private bool clusterAroundLights = true;
        [SerializeField] private float lightRingRadius = 0.7f;
        [SerializeField] private int maxProbes = 1500;

        private List<Vector3> _preview = new List<Vector3>();
        private Vector2 _scroll;

        [MenuItem("EDX Assets/World Tools/Light Probe Grid", false, 10)]
        public static void Open()
        {
            GetWindow<RBILightProbeGrid>("RBI Light Probes");
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGUI;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.LabelField("Area", EditorStyles.boldLabel);
            center = EditorGUILayout.Vector3Field("Center (world)", center);
            size = EditorGUILayout.Vector3Field("Size", size);
            inset = EditorGUILayout.Slider("Inset from walls", inset, 0f, 1f);
            if (GUILayout.Button("Use bounds of selected objects (select your room)"))
            {
                FromSelection();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Density", EditorStyles.boldLabel);
            spacing = EditorGUILayout.Slider("Spacing (m)", spacing, 0.75f, 5f);
            heightLow = EditorGUILayout.FloatField("Height: low (above floor)", heightLow);
            heightMid = EditorGUILayout.FloatField("Height: mid", heightMid);
            heightHigh = EditorGUILayout.FloatField("Height: high", heightHigh);
            EditorGUILayout.HelpBox(
                "Cosy interiors: 1.5 m is a good start. Quest: use 2-3 m. Heights are measured from the bottom of the area.",
                MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Filtering and boosts", EditorStyles.boldLabel);
            skipInsideColliders = EditorGUILayout.Toggle("Skip probes inside colliders", skipInsideColliders);
            colliderCheckRadius = EditorGUILayout.Slider("Collider check radius", colliderCheckRadius, 0.02f, 0.4f);
            clusterAroundLights = EditorGUILayout.Toggle("Extra probes around lights", clusterAroundLights);
            lightRingRadius = EditorGUILayout.Slider("Light ring radius", lightRingRadius, 0.3f, 2f);
            maxProbes = EditorGUILayout.IntSlider("Max probes (safety cap)", maxProbes, 50, 4000);

            EditorGUILayout.Space();
            if (GUILayout.Button("Preview (count + scene dots)"))
            {
                _preview = BuildPoints();
                SceneView.RepaintAll();
            }
            EditorGUILayout.LabelField("Probes in preview: " + _preview.Count);

            EditorGUILayout.Space();
            if (GUILayout.Button("Generate / Replace '" + GroupName + "'", GUILayout.Height(30)))
            {
                Generate();
            }
            if (GUILayout.Button("Remove '" + GroupName + "'"))
            {
                Remove();
            }

            EditorGUILayout.HelpBox(
                "After generating: select your static room objects, set Contribute GI, then Window > Rendering > Lighting > Generate Lighting. " +
                "Dynamic objects (players, pickups) then pick up baked light from the probes.",
                MessageType.Info);

            EditorGUILayout.EndScrollView();
        }

        private void OnSceneGUI(SceneView view)
        {
            Handles.color = new Color(1f, 0.8f, 0.3f, 0.9f);
            Handles.DrawWireCube(center, size);

            Handles.color = new Color(0.4f, 1f, 0.6f, 0.9f);
            for (int i = 0; i < _preview.Count; i++)
            {
                Handles.SphereHandleCap(0, _preview[i], Quaternion.identity, 0.07f, EventType.Repaint);
            }
        }

        private void FromSelection()
        {
            List<Renderer> renderers = new List<Renderer>();
            GameObject[] selected = Selection.gameObjects;
            for (int i = 0; i < selected.Length; i++)
            {
                renderers.AddRange(selected[i].GetComponentsInChildren<Renderer>());
            }

            if (renderers.Count == 0)
            {
                ShowNotification(new GUIContent("Select your room object(s) first"));
                return;
            }

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Count; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }

            center = b.center;
            size = b.size;
            Repaint();
        }

        private List<Vector3> BuildPoints()
        {
            List<Vector3> points = new List<Vector3>();

            Vector3 usable = new Vector3(
                Mathf.Max(0.5f, size.x - inset * 2f),
                Mathf.Max(0.5f, size.y),
                Mathf.Max(0.5f, size.z - inset * 2f));
            Vector3 min = center - usable * 0.5f;
            Vector3 max = center + usable * 0.5f;
            float floorY = center.y - size.y * 0.5f;

            int nx = Mathf.Max(1, Mathf.CeilToInt(usable.x / spacing));
            int nz = Mathf.Max(1, Mathf.CeilToInt(usable.z / spacing));
            float[] heights = new float[] { heightLow, heightMid, heightHigh };

            if (skipInsideColliders) Physics.SyncTransforms();

            for (int ix = 0; ix <= nx; ix++)
            {
                float x = Mathf.Lerp(min.x, max.x, (float)ix / nx);
                for (int iz = 0; iz <= nz; iz++)
                {
                    float z = Mathf.Lerp(min.z, max.z, (float)iz / nz);
                    for (int ih = 0; ih < heights.Length; ih++)
                    {
                        float y = floorY + heights[ih];
                        if (y > center.y + size.y * 0.5f) continue;
                        TryAdd(points, new Vector3(x, y, z));
                    }
                }
            }

            if (clusterAroundLights)
            {
                Light[] lights = Object.FindObjectsOfType<Light>();
                for (int i = 0; i < lights.Length; i++)
                {
                    Light l = lights[i];
                    if (!l.enabled || !l.gameObject.activeInHierarchy) continue;
                    if (l.type != LightType.Point && l.type != LightType.Spot) continue;
                    if (l.lightmapBakeType == LightmapBakeType.Realtime) continue;

                    Vector3 p = l.transform.position;
                    float[] ringHeights = new float[] { p.y, Mathf.Max(floorY + 0.5f, p.y - 0.8f) };
                    for (int h = 0; h < ringHeights.Length; h++)
                    {
                        for (int k = 0; k < 6; k++)
                        {
                            float a = Mathf.PI * 2f * k / 6f;
                            TryAdd(points, new Vector3(
                                p.x + Mathf.Cos(a) * lightRingRadius,
                                ringHeights[h],
                                p.z + Mathf.Sin(a) * lightRingRadius));
                        }
                    }
                }
            }

            return points;
        }

        private void TryAdd(List<Vector3> points, Vector3 p)
        {
            if (skipInsideColliders &&
                Physics.CheckSphere(p, colliderCheckRadius, ~0, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            for (int i = 0; i < points.Count; i++)
            {
                if ((points[i] - p).sqrMagnitude < 0.25f * 0.25f) return;
            }

            points.Add(p);
        }

        private void Generate()
        {
            List<Vector3> points = BuildPoints();
            _preview = points;

            if (points.Count == 0)
            {
                EditorUtility.DisplayDialog("RBI Light Probes",
                    "No probes were placed. Check the area size, or turn off 'Skip probes inside colliders'.", "OK");
                return;
            }

            if (points.Count > maxProbes)
            {
                EditorUtility.DisplayDialog("RBI Light Probes",
                    "That would create " + points.Count + " probes (cap is " + maxProbes + ").\n" +
                    "Increase the spacing, or raise the cap if you really want that many.", "OK");
                return;
            }

            GameObject go = GameObject.Find(GroupName);
            LightProbeGroup group = null;
            if (go != null) group = go.GetComponent<LightProbeGroup>();

            if (go == null || group == null)
            {
                go = new GameObject(GroupName);
                Undo.RegisterCreatedObjectUndo(go, "Create RBI Light Probes");
                group = go.AddComponent<LightProbeGroup>();
            }
            else
            {
                Undo.RecordObject(group, "Update RBI Light Probes");
            }

            Vector3[] local = new Vector3[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                local[i] = go.transform.InverseTransformPoint(points[i]);
            }

            group.probePositions = local;
            EditorUtility.SetDirty(group);
            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;

            Debug.Log("[RBI Light Probes] Placed " + points.Count + " probes.");
        }

        private void Remove()
        {
            GameObject go = GameObject.Find(GroupName);
            if (go == null) return;
            Undo.DestroyObjectImmediate(go);
            _preview.Clear();
        }
    }
}
#endif
