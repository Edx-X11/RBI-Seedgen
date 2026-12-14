// RBI World Tools: VCC package installer. By Maddie/Matta (E_DX), MIT licence.
//
// The package's world files are copied into Assets/EDX Assets/World Tools/ when VCC adds or updates the package.
// Under Assets they compile in Unity's default assembly, which UdonSharp handles with no extra assembly setup,
// and they keep the same file GUIDs as the .unitypackage, so scenes stay linked whichever way it was installed.
// Your own edits to those files are backed up to Assets/EDX Assets/World Tools/Backup~/ before an update replaces them.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace RBI.WorldTools
{
    [InitializeOnLoad]
    internal static class RBIWorldToolsInstaller
    {
        private const string Folder = "World Tools";
        private const string Title = "RBI World Tools";

        static RBIWorldToolsInstaller()
        {
            EditorApplication.delayCall += () => Install(false);
        }

        [MenuItem("EDX Assets/World Tools/Reinstall Scripts", false, 90)]
        private static void Reinstall()
        {
            Install(true);
        }

        private static void Install(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            PackageInfo info = PackageInfo.FindForAssembly(typeof(RBIWorldToolsInstaller).Assembly);
            if (info == null) return;

            string source = Path.Combine(info.resolvedPath, "Installer~", "Assets");
            if (!Directory.Exists(source))
            {
                Debug.LogError("[EDX Assets] " + Title + " is incomplete (Installer~ is missing). Reinstall it from VCC.");
                return;
            }

            string home = Path.Combine(Application.dataPath, "EDX Assets", Folder);
            string marker = Path.Combine(home, ".installed-version");   // dot files are ignored by Unity
            string installed = File.Exists(marker) ? File.ReadAllText(marker).Trim() : null;
            if (!force && installed == info.version) return;

            string backupRoot = Path.Combine(home, "Backup~", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            int copied = 0, backedUp = 0;
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                string relative = file.Substring(source.Length).TrimStart('/', '\\');
                string destination = Path.Combine(Application.dataPath, relative);
                // The EDX Assets folder is shared with other E_DX packages: keep whichever .meta is already there
                if (relative == "EDX Assets.meta" && File.Exists(destination)) continue;
                byte[] bytes = File.ReadAllBytes(file);
                if (File.Exists(destination))
                {
                    byte[] current = File.ReadAllBytes(destination);
                    if (current.SequenceEqual(bytes)) continue;
                    if (!destination.EndsWith(".meta", StringComparison.Ordinal))
                    {
                        string backup = Path.Combine(backupRoot, relative);
                        Directory.CreateDirectory(Path.GetDirectoryName(backup));
                        File.WriteAllBytes(backup, current);
                        backedUp++;
                    }
                }
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.WriteAllBytes(destination, bytes);
                copied++;
            }

            Directory.CreateDirectory(home);
            File.WriteAllText(marker, info.version);
            AssetDatabase.Refresh();

            string what = installed == null ? "installed" : (installed == info.version ? "reinstalled" : "updated from " + installed);
            Debug.Log("[EDX Assets] " + Title + " " + info.version + " " + what + ": " + copied + " file(s) copied to Assets/EDX Assets/" + Folder +
                      (backedUp > 0 ? ", " + backedUp + " edited file(s) backed up to Assets/EDX Assets/" + Folder + "/Backup~" : "") + ".");
        }
    }
}
#endif
