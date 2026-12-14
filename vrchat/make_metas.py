"""Adds a .meta file to every Unity file and folder under vrchat/unity/Assets and the VCC package that lacks one.
GUIDs come from the file's path, so running it again gives the same GUIDs; existing .meta files are never changed."""
import hashlib
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
TOOL = json.load(open(os.path.join(HERE, "tool.json"), encoding="utf-8"))
ROOTS = [os.path.join(HERE, "unity", "Assets")] + [os.path.join(HERE, "vpm", p["name"]) for p in TOOL["packages"]]
# The EDX Assets folder is shared by every E_DX package (the weather board too), so it keeps one GUID everywhere
SHARED = {"unity/Assets/EDX Assets": "8f95c09472a0dcbdf5d5bf0fc4578de4"}

FOLDER = "fileFormatVersion: 2\nguid: {g}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
SCRIPT = "fileFormatVersion: 2\nguid: {g}\nMonoImporter:\n  externalObjects: {{}}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {{instanceID: 0}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
TEXT = "fileFormatVersion: 2\nguid: {g}\nTextScriptImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
PACKAGE_JSON = "fileFormatVersion: 2\nguid: {g}\nPackageManifestImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
SHADER = "fileFormatVersion: 2\nguid: {g}\nShaderImporter:\n  externalObjects: {{}}\n  defaultTextures: []\n  nonModifiableTextures: []\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
CGINC = "fileFormatVersion: 2\nguid: {g}\nShaderIncludeImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
ASMDEF = "fileFormatVersion: 2\nguid: {g}\nAssemblyDefinitionImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"


def guid(rel):
    return SHARED.get(rel) or hashlib.md5(("edx-x11-vrchat:" + rel).encode()).hexdigest()


def main():
    made = 0
    for root in ROOTS:
        for dirpath, dirnames, filenames in os.walk(root):
            dirnames[:] = [d for d in dirnames if not d.endswith("~") and not d.startswith(".")]
            items = [(d, True) for d in dirnames] + [(f, False) for f in filenames if not f.endswith(".meta") and not f.startswith(".")]
            for name, is_dir in items:
                full = os.path.join(dirpath, name)
                if os.path.exists(full + ".meta"):
                    continue
                rel = os.path.relpath(full, HERE).replace(os.sep, "/")
                if is_dir:
                    tpl = FOLDER
                elif name.endswith(".cs"):
                    tpl = SCRIPT
                elif name == "package.json":
                    tpl = PACKAGE_JSON
                elif name.endswith(".cginc"):
                    tpl = CGINC
                elif name.endswith(".shader"):
                    tpl = SHADER
                elif name.endswith(".asmdef"):
                    tpl = ASMDEF
                else:
                    tpl = TEXT
                with open(full + ".meta", "w", encoding="utf-8", newline="\n") as f:
                    f.write(tpl.format(g=guid(rel)))
                print("  added " + rel + ".meta")
                made += 1
    print("%d .meta file(s) added" % made)


if __name__ == "__main__":
    main()
