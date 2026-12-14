"""Builds this repository's VRChat packages (no Unity needed). Settings are in vrchat/tool.json.

    python3 vrchat/build.py check   -> every file has a .meta, GUIDs are unique, package.json files are consistent
    python3 vrchat/build.py vpm     -> dist/vpm.json + dist/vpm/<package>-<version>.zip  (VRChat Creator Companion listing)
    python3 vrchat/build.py unity   -> dist/<name>.unitypackage for each package         (drag into Unity)
    python3 vrchat/build.py all     -> all of them, plus dist/SHA256SUMS

Each package's world files live in vrchat/unity/Assets/EDX Assets/<folder>/. Its installer (vpm/<package>/Editor)
copies them into the same place in your project, where UdonSharp compiles them with no extra assembly setup.
"""
import hashlib
import io
import json
import os
import re
import shutil
import sys
import tarfile
import tempfile
import urllib.request
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
DIST = os.path.join(os.path.dirname(HERE), "dist")
TOOL = json.load(open(os.path.join(HERE, "tool.json"), encoding="utf-8"))
ASSETS = os.path.join(HERE, "unity", "Assets")
ROOT_FOLDER = os.path.join(ASSETS, "EDX Assets")
FIXED_TIME = 315532800   # 1980-01-01: same files in, same bytes out
VERSION = re.compile(r"^\d+\.\d+\.\d+$")


def package_dir(p):
    return os.path.join(HERE, "vpm", p["name"])


def manifest(p):
    return json.load(open(os.path.join(package_dir(p), "package.json"), encoding="utf-8"))


def _walk(root):
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames[:] = sorted(d for d in dirnames if not d.endswith("~") and not d.startswith("."))
        for name in dirnames + sorted(f for f in filenames if not f.endswith(".meta") and not f.startswith(".")):
            yield dirpath, name


def metas_ok():
    problems, seen = [], {}
    roots = [ASSETS] + [package_dir(p) for p in TOOL["packages"]]
    for root in roots:
        for dirpath, name in _walk(root):
            full = os.path.join(dirpath, name)
            rel = os.path.relpath(full, HERE)
            if not os.path.exists(full + ".meta"):
                problems.append("missing " + rel + ".meta")
                continue
            m = re.search(r"^guid: ([0-9a-f]{32})$", open(full + ".meta", encoding="utf-8").read(), re.M)
            if not m:
                problems.append("no guid in " + rel + ".meta")
            elif m.group(1) in seen:
                problems.append("same guid in " + rel + " and " + seen[m.group(1)])
            else:
                seen[m.group(1)] = rel
        for dirpath, dirnames, filenames in os.walk(root):
            for f in filenames:
                if f.endswith(".meta") and not os.path.exists(os.path.join(dirpath, f[:-5])):
                    problems.append("stray " + os.path.relpath(os.path.join(dirpath, f), HERE))
    names = {p["name"] for p in TOOL["packages"]}
    for p in TOOL["packages"]:
        m = manifest(p)
        if m.get("name") != p["name"]:
            problems.append(p["name"] + ": package.json name is " + str(m.get("name")))
        if not VERSION.match(m.get("version", "")):
            problems.append(p["name"] + ": odd version " + str(m.get("version")))
        want = "%s/vpm/%s-%s.zip" % (TOOL["pages"], m["name"], m["version"])
        if m.get("url") != want:
            problems.append(p["name"] + ": package.json url should be " + want)
        if not os.path.isdir(os.path.join(ROOT_FOLDER, p["folder"])):
            problems.append(p["name"] + ": no folder unity/Assets/EDX Assets/" + p["folder"])
        log = open(os.path.join(package_dir(p), "CHANGELOG.md"), encoding="utf-8").read()
        if "## " + m["version"] not in log:
            problems.append(p["name"] + ": CHANGELOG.md has no section for " + m["version"])
        for dep, rng in m.get("vpmDependencies", {}).items():
            if dep in names:
                dv = manifest(next(q for q in TOOL["packages"] if q["name"] == dep))["version"]
                if not rng.startswith(">=") or tuple(map(int, rng[2:].split("."))) > tuple(map(int, dv.split("."))):
                    problems.append("%s needs %s %s but this repo has %s" % (p["name"], dep, rng, dv))
    for x in problems:
        print("  " + x)
    return not problems


def _zip(src_dir, dst):
    with zipfile.ZipFile(dst, "w", zipfile.ZIP_DEFLATED) as z:
        for root, dirs, files in os.walk(src_dir):
            dirs.sort()
            for name in sorted(files):
                full = os.path.join(root, name)
                info = zipfile.ZipInfo(os.path.relpath(full, src_dir).replace(os.sep, "/"), date_time=(1980, 1, 1, 0, 0, 0))
                info.external_attr = 0o644 << 16
                info.compress_type = zipfile.ZIP_DEFLATED
                with open(full, "rb") as f:
                    z.writestr(info, f.read())


def _other_listing_packages(wanted):
    """Packages this repo's packages depend on but another E_DX repo publishes (E_DX Udon Core), so one listing is enough."""
    found = {}
    for url in TOOL.get("alsoList", []):
        try:
            with urllib.request.urlopen(url, timeout=30) as r:
                other = json.load(r)
        except Exception as e:   # the listing still works without them; VCC then asks for the other listing
            print("  note: couldn't read %s (%s); listing only this repo's packages" % (url, e))
            continue
        for name, entry in other.get("packages", {}).items():
            if name in wanted:
                found[name] = entry
    return found


def build_vpm():
    out_dir = os.path.join(DIST, "vpm")
    os.makedirs(out_dir, exist_ok=True)
    packages, made, deps = {}, [], set()
    for p in TOOL["packages"]:
        m = manifest(p)
        deps.update(m.get("vpmDependencies", {}))
        with tempfile.TemporaryDirectory() as tmp:
            pkg = os.path.join(tmp, m["name"])
            shutil.copytree(package_dir(p), pkg)
            dest = os.path.join(pkg, "Installer~", "Assets")
            os.makedirs(os.path.join(dest, "EDX Assets"))
            shutil.copy(ROOT_FOLDER + ".meta", dest)
            shutil.copytree(os.path.join(ROOT_FOLDER, p["folder"]), os.path.join(dest, "EDX Assets", p["folder"]))
            shutil.copy(os.path.join(ROOT_FOLDER, p["folder"] + ".meta"), os.path.join(dest, "EDX Assets"))
            zip_path = os.path.join(out_dir, "%s-%s.zip" % (m["name"], m["version"]))
            _zip(pkg, zip_path)
        entry = dict(m, zipSHA256=hashlib.sha256(open(zip_path, "rb").read()).hexdigest())
        packages[m["name"]] = {"versions": {m["version"]: entry}}
        made.append(zip_path)
    for name, entry in _other_listing_packages(deps - set(packages)).items():
        packages[name] = entry
        print("  also listed: " + name + " (from another E_DX listing)")
    listing = {"name": TOOL["listingName"], "id": TOOL["listingId"], "author": "Maddie/Matta (E_DX)",
               "url": TOOL["pages"] + "/vpm.json", "packages": packages}
    with open(os.path.join(DIST, "vpm.json"), "w", encoding="utf-8") as f:
        json.dump(listing, f, indent=2, ensure_ascii=False)
    print("  VCC listing: " + listing["url"])
    return made


def build_unity():
    made = []
    for p in TOOL["packages"]:
        files = [ROOT_FOLDER]
        for dirpath, name in _walk(os.path.join(ROOT_FOLDER, p["folder"])):
            files.append(os.path.join(dirpath, name))
        files.insert(1, os.path.join(ROOT_FOLDER, p["folder"]))
        dst = os.path.join(DIST, p["unitypackage"])

        def add(tar, name, data=None):
            info = tarfile.TarInfo(name)
            info.mtime = FIXED_TIME
            if data is None:
                info.type, info.mode = tarfile.DIRTYPE, 0o755
                tar.addfile(info)
            else:
                info.size, info.mode = len(data), 0o644
                tar.addfile(info, io.BytesIO(data))

        with tarfile.open(dst, "w:gz", format=tarfile.GNU_FORMAT) as tar:
            for full in files:
                rel = os.path.relpath(full, os.path.dirname(ASSETS)).replace(os.sep, "/")
                guid = re.search(r"^guid: ([0-9a-f]{32})$", open(full + ".meta", encoding="utf-8").read(), re.M).group(1)
                add(tar, guid + "/")
                if os.path.isfile(full):
                    add(tar, guid + "/asset", open(full, "rb").read())
                add(tar, guid + "/asset.meta", open(full + ".meta", "rb").read())
                add(tar, guid + "/pathname", rel.encode())
        made.append(dst)
    return made


def main():
    target = sys.argv[1] if len(sys.argv) > 1 else "all"
    if target not in ("check", "vpm", "unity", "all"):
        sys.exit(__doc__)
    print("Checking the Unity files...")
    if not metas_ok():
        sys.exit("Fix the files above first (python3 vrchat/make_metas.py adds missing .meta files).")
    if target == "check":
        print("  all good")
        return
    os.makedirs(DIST, exist_ok=True)
    made = []
    if target in ("vpm", "all"):
        made += build_vpm()
    if target in ("unity", "all"):
        made += build_unity()
    with open(os.path.join(DIST, "SHA256SUMS"), "w") as sums:
        for root, _, files in os.walk(DIST):
            for name in sorted(files):
                rel = os.path.relpath(os.path.join(root, name), DIST).replace(os.sep, "/")
                if rel != "SHA256SUMS":
                    sums.write("%s  %s\n" % (hashlib.sha256(open(os.path.join(root, name), "rb").read()).hexdigest(), rel))
    for path in made:
        print("  built %s (%s bytes)" % (os.path.relpath(path, os.path.dirname(HERE)), format(os.path.getsize(path), ",")))


if __name__ == "__main__":
    main()
