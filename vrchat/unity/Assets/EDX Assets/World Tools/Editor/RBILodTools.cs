// RBI World Tools, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// LOD generator and fixer.
//   Generate LODs for Selected: every selected object with meshes gets a LOD Group: LOD0 is the original, LOD1 and LOD2
//     are simplified copies (about 50% and 20% of the triangles, by vertex clustering), then culled when it's small on
//     screen. Meshes are saved under Assets/EDX Assets/World Tools/LOD Meshes. The originals are never edited.
//   Fix LOD Groups in Scene: checks every LOD Group: missing renderers, levels out of order, no cull level, a renderer in
//     two levels, bounds out of date; fixes what's safe (one Undo step) and reports the rest.
//   Report Heavy Meshes: lists renderers over a triangle budget without a LOD Group (Quest-heavy objects first).
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RBI.WorldTools
{
    public static class RBILodTools
    {
        public const string MeshDir = "Assets/EDX Assets/World Tools/LOD Meshes";
        private static readonly float[] Keep = { 1f, 0.5f, 0.2f };

        [MenuItem("EDX Assets/World Tools/LOD - Generate for Selected", false, 30)]
        public static void GenerateForSelected()
        {
            GameObject[] sel = Selection.gameObjects;
            if (sel.Length == 0) { EditorUtility.DisplayDialog("RBI LOD", "Select the objects to give LODs first.", "OK"); return; }
            Undo.SetCurrentGroupName("RBI Generate LODs");
            int group = Undo.GetCurrentGroup();
            StringBuilder log = new StringBuilder("[RBI LOD] Generate\n");
            for (int i = 0; i < sel.Length; i++) log.AppendLine(Generate(sel[i]));
            Undo.CollapseUndoOperations(group);
            Debug.Log(log.ToString());
        }

        [MenuItem("EDX Assets/World Tools/LOD - Generate for Selected", true)]
        private static bool CanGenerate() { return Selection.gameObjects.Length > 0; }

        /// One object: a LOD Group on it, with simplified copies of its meshes as children "LOD1" and "LOD2".
        public static string Generate(GameObject go)
        {
            if (go.GetComponent<LODGroup>() != null) return go.name + ": already has a LOD Group (use Fix LOD Groups)";
            if (PrefabUtility.IsPartOfPrefabInstance(go) && !PrefabUtility.IsOutermostPrefabInstanceRoot(go))
                return go.name + ": inside a prefab, select the prefab's root";
            MeshRenderer[] renderers = go.GetComponentsInChildren<MeshRenderer>(true);
            List<MeshRenderer> lod0 = new List<MeshRenderer>();
            int tris = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshFilter mf = renderers[i].GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || renderers[i].GetComponentInParent<LODGroup>() != null) continue;
                lod0.Add(renderers[i]);
                tris += mf.sharedMesh.triangles.Length / 3;
            }
            if (lod0.Count == 0) return go.name + ": no meshes";
            if (tris < 300) return go.name + ": only " + tris + " triangles, a LOD wouldn't help (skipped)";

            List<LOD> lods = new List<LOD>();
            lods.Add(new LOD(0f, lod0.ToArray()));
            int[] made = new int[Keep.Length];
            made[0] = tris;
            for (int level = 1; level < Keep.Length; level++)
            {
                GameObject holder = new GameObject("LOD" + level);
                Undo.RegisterCreatedObjectUndo(holder, "LOD");
                holder.transform.SetParent(go.transform, false);
                List<Renderer> rs = new List<Renderer>();
                for (int r = 0; r < lod0.Count; r++)
                {
                    MeshRenderer src = lod0[r];
                    Mesh simple = Simplified(src.GetComponent<MeshFilter>().sharedMesh, Keep[level]);
                    if (simple == null) continue;
                    made[level] += simple.triangles.Length / 3;
                    GameObject copy = new GameObject(src.name + "_LOD" + level);
                    copy.transform.SetParent(holder.transform, false);
                    copy.transform.position = src.transform.position;
                    copy.transform.rotation = src.transform.rotation;
                    copy.transform.localScale = Vector3.Scale(src.transform.lossyScale, Inverse(go.transform.lossyScale));
                    copy.layer = src.gameObject.layer;
                    copy.AddComponent<MeshFilter>().sharedMesh = simple;
                    MeshRenderer mr = copy.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = src.sharedMaterials;
                    mr.shadowCastingMode = src.shadowCastingMode;
                    mr.receiveShadows = src.receiveShadows;
                    mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;   // LOD copies stay probe-lit (no lightmap UVs)
                    GameObjectUtility.SetStaticEditorFlags(copy, GameObjectUtility.GetStaticEditorFlags(src.gameObject) & ~StaticEditorFlags.ContributeGI);
                    rs.Add(mr);
                }
                lods.Add(new LOD(0f, rs.ToArray()));
            }
            float[] h = LodRules.Heights(lods.Count, 0.5f, 0.015f);
            LOD[] arr = lods.ToArray();
            for (int i = 0; i < arr.Length; i++) arr[i].screenRelativeTransitionHeight = h[i];
            LODGroup lg = Undo.AddComponent<LODGroup>(go);
            lg.fadeMode = LODFadeMode.None;
            lg.SetLODs(arr);
            lg.RecalculateBounds();
            EditorSceneManager.MarkSceneDirty(go.scene);
            return go.name + ": LOD0 " + made[0] + " → LOD1 " + made[1] + " → LOD2 " + made[2] + " triangles, culled below " + Mathf.RoundToInt(h[h.Length - 1] * 1000f) / 10f + "% of the screen";
        }

        private static Vector3 Inverse(Vector3 s)
        {
            return new Vector3(s.x == 0f ? 1f : 1f / s.x, s.y == 0f ? 1f : 1f / s.y, s.z == 0f ? 1f : 1f / s.z);
        }

        /// A simplified copy of a mesh keeping about 'keep' of its triangles, saved as an asset (reused if already made).
        public static Mesh Simplified(Mesh src, float keep)
        {
            string key = Sanitize(src.name) + "_" + Mathf.RoundToInt(keep * 100f) + "_" + Mathf.Abs(src.vertexCount * 31 + src.triangles.Length);
            string path = MeshDir + "/" + key + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            if (!src.isReadable) { Debug.LogWarning("[RBI LOD] " + src.name + " isn't readable: tick Read/Write in its model's import settings."); return null; }

            Vector3[] v = src.vertices;
            float[] xyz = new float[v.Length * 3];
            for (int i = 0; i < v.Length; i++) { xyz[i * 3] = v[i].x; xyz[i * 3 + 1] = v[i].y; xyz[i * 3 + 2] = v[i].z; }
            int total = src.triangles.Length / 3;
            int cells = LodRules.CellsFor(total, keep);

            int[] remap = null;
            int count = 0;
            int[][] subs = new int[src.subMeshCount][];
            // one shared clustering for every submesh, so seams between materials stay closed
            int[] all = src.triangles;
            LodRules.Simplify(xyz, all, cells, out remap, out count);
            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] t = src.GetTriangles(s);
                int[] r2;
                int c2;
                subs[s] = LodRules.Simplify(xyz, t, cells, out r2, out c2);   // same grid, same remap
            }

            Mesh m = new Mesh();
            m.name = key;
            m.indexFormat = count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            float[] pos = LodRules.Average(xyz, 3, remap, count);
            Vector3[] nv = new Vector3[count];
            for (int i = 0; i < count; i++) nv[i] = new Vector3(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]);
            m.vertices = nv;
            Vector2[] uv = src.uv;
            if (uv != null && uv.Length == v.Length)
            {
                float[] f = new float[uv.Length * 2];
                for (int i = 0; i < uv.Length; i++) { f[i * 2] = uv[i].x; f[i * 2 + 1] = uv[i].y; }
                float[] a = LodRules.Average(f, 2, remap, count);
                Vector2[] nuv = new Vector2[count];
                for (int i = 0; i < count; i++) nuv[i] = new Vector2(a[i * 2], a[i * 2 + 1]);
                m.uv = nuv;
            }
            Color[] col = src.colors;
            if (col != null && col.Length == v.Length)
            {
                float[] f = new float[col.Length * 4];
                for (int i = 0; i < col.Length; i++) { f[i * 4] = col[i].r; f[i * 4 + 1] = col[i].g; f[i * 4 + 2] = col[i].b; f[i * 4 + 3] = col[i].a; }
                float[] a = LodRules.Average(f, 4, remap, count);
                Color[] nc = new Color[count];
                for (int i = 0; i < count; i++) nc[i] = new Color(a[i * 4], a[i * 4 + 1], a[i * 4 + 2], a[i * 4 + 3]);
                m.colors = nc;
            }
            m.subMeshCount = src.subMeshCount;
            for (int s = 0; s < subs.Length; s++) m.SetTriangles(subs[s], s);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            EnsureFolder(MeshDir);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ------------------------------------------------------------------ fixer

        [MenuItem("EDX Assets/World Tools/LOD - Fix LOD Groups in Scene", false, 31)]
        public static void FixAll()
        {
            Undo.SetCurrentGroupName("RBI Fix LOD Groups");
            int undo = Undo.GetCurrentGroup();
            LODGroup[] groups = Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            StringBuilder log = new StringBuilder("[RBI LOD] Fix: " + groups.Length + " LOD Group(s)\n");
            int fixedCount = 0;
            for (int i = 0; i < groups.Length; i++)
            {
                string line = Fix(groups[i]);
                if (line != null) { log.AppendLine(line); fixedCount++; }
            }
            Undo.CollapseUndoOperations(undo);
            log.AppendLine(fixedCount == 0 ? "All good." : fixedCount + " changed or need a look.");
            Debug.Log(log.ToString());
        }

        /// Checks one LOD Group and fixes what's safe. Returns null when nothing needed doing.
        public static string Fix(LODGroup lg)
        {
            LOD[] lods = lg.GetLODs();
            List<string> notes = new List<string>();
            bool changed = false;
            HashSet<Renderer> used = new HashSet<Renderer>();
            for (int i = 0; i < lods.Length; i++)
            {
                List<Renderer> keep = new List<Renderer>();
                Renderer[] rs = lods[i].renderers ?? new Renderer[0];
                for (int r = 0; r < rs.Length; r++)
                {
                    if (rs[r] == null) { changed = true; notes.Add("removed a missing renderer from LOD" + i); continue; }
                    if (!rs[r].transform.IsChildOf(lg.transform)) notes.Add(rs[r].name + " in LOD" + i + " isn't under the LOD Group (works, but moves separately)");
                    if (!used.Add(rs[r]) && i > 0) notes.Add(rs[r].name + " is in more than one level (it never culls between them)");
                    keep.Add(rs[r]);
                }
                lods[i].renderers = keep.ToArray();
                if (keep.Count == 0 && i < lods.Length - 1) notes.Add("LOD" + i + " is empty: the object vanishes at that distance");
            }
            // heights must go strictly down; the last one is where it culls
            for (int i = 0; i < lods.Length; i++)
            {
                float h = lods[i].screenRelativeTransitionHeight;
                float limit = i == 0 ? 1f : lods[i - 1].screenRelativeTransitionHeight;
                if (h >= limit || h <= 0f)
                {
                    lods[i].screenRelativeTransitionHeight = Mathf.Max(0.001f, limit * 0.5f);
                    changed = true;
                    notes.Add("LOD" + i + " switch height was out of order, now " + lods[i].screenRelativeTransitionHeight.ToString("0.###"));
                }
            }
            if (lods.Length > 0 && lods[lods.Length - 1].screenRelativeTransitionHeight < 0.002f)
                notes.Add("culls only below " + (lods[lods.Length - 1].screenRelativeTransitionHeight * 100f).ToString("0.##") + "% of the screen: tiny far objects keep drawing (about 1-2% is usual)");
            Bounds before = new Bounds(lg.localReferencePoint, Vector3.one * lg.size);
            if (changed)
            {
                Undo.RecordObject(lg, "Fix LOD Group");
                lg.SetLODs(lods);
            }
            Undo.RecordObject(lg, "Fix LOD Group");
            lg.RecalculateBounds();
            if (Mathf.Abs(lg.size - before.size.x) > 0.05f * Mathf.Max(0.01f, before.size.x)) { changed = true; notes.Add("bounds were out of date (recalculated)"); }
            if (notes.Count == 0) return null;
            if (changed) EditorSceneManager.MarkSceneDirty(lg.gameObject.scene);
            return lg.name + ": " + string.Join("; ", notes.ToArray());
        }

        [MenuItem("EDX Assets/World Tools/LOD - Report Heavy Meshes", false, 32)]
        public static void ReportHeavy()
        {
            const int Budget = 5000;
            MeshRenderer[] all = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            List<KeyValuePair<int, MeshRenderer>> heavy = new List<KeyValuePair<int, MeshRenderer>>();
            for (int i = 0; i < all.Length; i++)
            {
                MeshFilter mf = all[i].GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || all[i].GetComponentInParent<LODGroup>() != null) continue;
                int t = mf.sharedMesh.triangles.Length / 3;
                if (t > Budget) heavy.Add(new KeyValuePair<int, MeshRenderer>(t, all[i]));
            }
            heavy.Sort((a, b) => b.Key.CompareTo(a.Key));
            StringBuilder log = new StringBuilder("[RBI LOD] Meshes over " + Budget + " triangles without a LOD Group: " + heavy.Count + "\n");
            for (int i = 0; i < heavy.Count && i < 60; i++) log.AppendLine(heavy[i].Key + "  " + Path(heavy[i].Value.transform));
            Debug.Log(log.ToString());
        }

        private static string Path(Transform t)
        {
            string p = t.name;
            for (Transform a = t.parent; a != null; a = a.parent) p = a.name + "/" + p;
            return p;
        }

        private static string Sanitize(string s)
        {
            StringBuilder b = new StringBuilder();
            foreach (char c in s) b.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
            return b.Length == 0 ? "Mesh" : b.ToString();
        }

        private static void EnsureFolder(string folder)
        {
            RBITextureCanvas.EnsureFolder(folder);
        }
    }
}
