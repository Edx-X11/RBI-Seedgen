// E_DX Udon Core: RBI Persistence editor menu, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//   EDX Assets > Udon Core > Persistence > Create Data Broker
//   EDX Assets > Udon Core > Persistence > Make Selected Saved      remembers where the selected objects are left
//   EDX Assets > Udon Core > Persistence > Gather Saved Items        connects every saved item in the scene and
//                                                                    checks the keys (missing ones are filled in)
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RBI.Core
{
    public static class RBIPersistenceMenu
    {
        [MenuItem("EDX Assets/Udon Core/Persistence/Create Data Broker", false, 60)]
        public static void CreateBroker()
        {
            if (UnityEngine.Object.FindObjectOfType<RBIDataBroker>() != null && !EditorUtility.DisplayDialog("RBI Persistence",
                "This scene already has a Data Broker. One is usually enough (give each its own Save Name if you want two).", "Add another", "Cancel")) return;
            EDXUIKit.WhenReady("the Data Broker", new Type[] { typeof(RBIDataBroker) }, () =>
            {
                var go = new GameObject("RBI Data Broker");
                Undo.RegisterCreatedObjectUndo(go, "Create Data Broker");
                go.AddUdonSharpComponent<RBIDataBroker>();
                Selection.activeGameObject = go;
                EditorSceneManager.MarkSceneDirty(go.scene);
                Debug.Log("[EDX Assets] Added an RBI Data Broker. Choose who keeps the save (Keeper Rule), then use Make Selected Saved or Gather Saved Items.");
            });
        }

        [MenuItem("EDX Assets/Udon Core/Persistence/Make Selected Saved", false, 61)]
        public static void MakeSaved()
        {
            var broker = UnityEngine.Object.FindObjectOfType<RBIDataBroker>();
            if (broker == null) { EditorUtility.DisplayDialog("RBI Persistence", "Create a Data Broker first.", "OK"); return; }
            GameObject[] chosen = Selection.gameObjects;
            EDXUIKit.WhenReady("saved objects", new Type[] { typeof(RBIPersistentTransform) }, () =>
            {
                int added = 0;
                foreach (GameObject go in chosen)
                {
                    if (go.GetComponent<RBIPersistentTransform>() != null) continue;
                    var item = go.AddUdonSharpComponent<RBIPersistentTransform>();
                    Undo.RegisterCreatedObjectUndo(UdonSharpEditorUtility.GetBackingUdonBehaviour(item), "Make saved");
                    item.broker = broker;
                    item.key = KeyFor(go);
                    EditorUtility.SetDirty(item);
                    added++;
                }
                Gather();
                Debug.Log("[EDX Assets] " + added + " object(s) will be remembered where they're left.");
            });
        }

        [MenuItem("EDX Assets/Udon Core/Persistence/Gather Saved Items", false, 62)]
        public static void Gather()
        {
            var broker = UnityEngine.Object.FindObjectOfType<RBIDataBroker>();
            if (broker == null) { EditorUtility.DisplayDialog("RBI Persistence", "Create a Data Broker first.", "OK"); return; }
            var items = UnityEngine.Object.FindObjectsOfType<RBIPersistentItem>(true);
            var keys = new HashSet<string>();
            int filled = 0, renamed = 0;
            foreach (var item in items.OrderBy(i => KeyFor(i.gameObject)))
            {
                Undo.RecordObject(item, "Gather saved items");
                if (item.broker == null) item.broker = broker;
                if (string.IsNullOrEmpty(item.key)) { item.key = KeyFor(item.gameObject); filled++; }
                string k = item.key;
                int n = 2;
                while (keys.Contains(item.key)) { item.key = k + "-" + n++; renamed++; }
                keys.Add(item.key);
                EditorUtility.SetDirty(item);
            }
            Undo.RecordObject(broker, "Gather saved items");
            broker.items = items.Where(i => i.broker == broker).ToArray();
            EditorUtility.SetDirty(broker);
            Debug.Log("[EDX Assets] The Data Broker saves " + broker.items.Length + " item(s)." +
                      (filled > 0 ? " Filled in " + filled + " missing key(s)." : "") +
                      (renamed > 0 ? " Renamed " + renamed + " duplicate key(s): keep keys the same between uploads, or saves won't find them." : ""));
        }

        /// A key from the object's place in the hierarchy, e.g. "Room/Shelf/Lamp".
        private static string KeyFor(GameObject go)
        {
            var parts = new List<string>();
            for (Transform t = go.transform; t != null; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }
    }
}
#endif
