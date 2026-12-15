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
    problems += shaders_ok()
    for x in problems:
        print("  " + x)
    return not problems


# Words HLSL keeps for itself: a variable with one of these names stops the shader compiling, and Unity then draws
# the material plain white (Peeling Plaster's "unexpected token 'line'").
HLSL_RESERVED = set("""asm bool break buffer cbuffer centroid class column_major compile const continue discard do double
else export extern false float for groupshared half if in inline inout int interface line lineadj linear matrix
namespace nointerpolation noperspective null out packoffset pass point precise register return row_major sample
sampler shared snorm static string struct switch tbuffer technique texture triangle triangleadj true typedef uint
uniform unorm unsigned vector void volatile while""".split())


def shaders_ok():
    """Catches the shader mistakes that compile on one machine's eye but not in Unity."""
    problems = []
    decl = re.compile(r"\b(?:float|half|fixed|int|uint|bool)[1-4]?(?:x[1-4])?\s+([A-Za-z_]\w*)\s*[=;,)]")
    for dirpath, name in _walk(ASSETS):
        if not name.endswith((".shader", ".cginc", ".hlsl")):
            continue
        full = os.path.join(dirpath, name)
        rel = os.path.relpath(full, HERE)
        text = open(full, encoding="utf-8", errors="replace").read()
        code = re.sub(r"//[^\n]*", "", text)
        for m in decl.finditer(code):
            if m.group(1).lower() in HLSL_RESERVED:
                problems.append("%s: a variable is called '%s', a word shaders keep for themselves" % (rel, m.group(1)))
        inp = re.search(r"struct Input\s*\{(.*?)\};", code, re.S)
        if inp and "#pragma surface" in code:
            for u in re.findall(r"\buv_(\w+)", inp.group(1)):
                if re.search(r"float4\s+[^;]*\b_" + re.escape(u) + r"_ST\b", code):
                    problems.append("%s: declares _%s_ST, which the surface shader already makes for uv_%s" % (rel, u, u))
    return problems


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


# ---- Older versions from GitHub releases --------------------------------------------------------------------------
# The site only hosts the newest zip of each package, so the listing would otherwise lose every older version the
# moment a new one is released, and VCC would refuse any project that still pins it ("Packages Missing").
# Every release keeps its zip as a release file, so each older version is listed with that permanent link.

def _github_json(url):
    """One GitHub API call. Uses GITHUB_TOKEN when the workflow provides it (a higher rate limit)."""
    request = urllib.request.Request(url, headers={"Accept": "application/vnd.github+json",
                                                   "User-Agent": "edx-vpm-listing"})
    token = os.environ.get("GITHUB_TOKEN")
    if token:
        request.add_header("Authorization", "Bearer " + token)
    with urllib.request.urlopen(request, timeout=30) as response:
        return json.load(response)


def _download(url):
    # No token here: release downloads redirect to a storage host that refuses a second sign-in.
    request = urllib.request.Request(url, headers={"User-Agent": "edx-vpm-listing"})
    with urllib.request.urlopen(request, timeout=120) as response:
        return response.read()


def _add_released_versions(packages, repo):
    """Adds every released version of these packages that isn't listed yet, linked to its GitHub release zip."""
    repo = os.environ.get("GITHUB_REPOSITORY", repo)
    names = set(packages)
    added = 0
    try:
        releases, page = [], 1
        while True:
            batch = _github_json("https://api.github.com/repos/%s/releases?per_page=100&page=%d" % (repo, page))
            releases += batch
            if len(batch) < 100:
                break
            page += 1
    except Exception as e:   # the newest versions are still listed; only the older ones are missing this time
        print("  note: couldn't read %s's releases (%s); listing the newest versions only" % (repo, e))
        return 0
    zip_name = re.compile(r"^(?P<name>[a-z0-9_.-]+)-(?P<version>\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?)\.zip$")
    for release in releases:
        if release.get("draft"):
            continue
        for asset in release.get("assets", []):
            m = zip_name.match(asset.get("name", ""))
            if not m or m.group("name") not in names:
                continue
            versions = packages[m.group("name")]["versions"]
            if m.group("version") in versions:
                continue
            try:
                data = _download(asset["browser_download_url"])
                with zipfile.ZipFile(io.BytesIO(data)) as z:
                    manifest = json.loads(z.read("package.json").decode("utf-8-sig"))
            except Exception as e:
                print("  note: skipped %s (%s)" % (asset["name"], e))
                continue
            if manifest.get("name") != m.group("name") or manifest.get("version") != m.group("version"):
                print("  note: skipped %s (its package.json says %s %s)" % (asset["name"], manifest.get("name"),
                                                                            manifest.get("version")))
                continue
            versions[m.group("version")] = dict(manifest, url=asset["browser_download_url"],
                                                zipSHA256=hashlib.sha256(data).hexdigest())
            added += 1
    print("  older versions listed from GitHub releases: %d" % added)
    return added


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
    _add_released_versions(packages, "Edx-X11/RBI-Seedgen")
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
