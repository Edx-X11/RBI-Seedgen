"""Compiles this repository's VRChat packages the way Unity does, without Unity: against the real UnityEngine and
UnityEditor assemblies of the Unity version VRChat uses, the VRChat SDK (with UdonSharp), uGUI and TextMeshPro.
Catches the errors a creator would otherwise meet first: missing usings, wrong names, wrong signatures.

    python3 vrchat/compile_check.py            -> compiles, prints errors as path(line,col), exits 1 on any

Downloads are cached in ~/.cache/rbi-unity-ref (CI keeps that folder between runs). Settings are in tool.json:
"unity" (the editor version) and "compileWith" (other E_DX repositories whose world files these packages use).
UdonSharp's own rules (what Udon can run) are not checked here: vrchat/udon_lint.py does that.
"""
import glob
import io
import json
import os
import re
import shutil
import subprocess
import sys
import tarfile
import urllib.request
import xml.sax.saxutils as sx
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(HERE)
TOOL = json.load(open(os.path.join(HERE, "tool.json"), encoding="utf-8"))
UNITY = TOOL.get("unity", "2022.3.22f1")
CACHE = os.path.expanduser(os.environ.get("RBI_UNITY_REF", "~/.cache/rbi-unity-ref"))
WORK = os.path.join(REPO, "build", "compile-check")
UA = {"User-Agent": "Mozilla/5.0 (rbi compile check; +https://github.com/Edx-X11)"}

def _version_defines(version):
    """UNITY_2022_3, UNITY_2019_3_OR_NEWER and the rest, as Unity sets them for this editor version."""
    year, minor = (int(x) for x in version.split(".")[:2])
    out = ["UNITY_%d" % year, "UNITY_%d_%d" % (year, minor), "UNITY_%d_%d_%s" % (year, minor, re.match(r"\d+", version.split(".")[2]).group())]
    out += ["UNITY_5_%d_OR_NEWER" % m for m in range(3, 7)]
    for y in range(2017, year + 1):
        for m in range(1, 5):
            if (y, m) <= (year, minor):
                out.append("UNITY_%d_%d_OR_NEWER" % (y, m))
    return out


DEFINES = _version_defines(UNITY) + [
           "UNITY_EDITOR", "UNITY_EDITOR_64", "UNITY_EDITOR_WIN", "UNITY_STANDALONE_WIN", "UNITY_STANDALONE",
           "PLATFORM_STANDALONE_WIN", "PLATFORM_STANDALONE", "UNITY_64", "ENABLE_MONO", "NET_STANDARD_2_1", "NET_STANDARD",
           "NETSTANDARD2_1", "NETSTANDARD", "CSHARP_7_3_OR_NEWER", "CSHARP_7_OR_LATER",
           "UDONSHARP", "VRC_SDK_VRCSDK3", "VRC_SDK_WORLDS"]


def log(*a):
    print(*a, flush=True)


def fetch(url, dest=None):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=300) as r:
        if dest is None:
            return r.read()
        with open(dest, "wb") as f:
            shutil.copyfileobj(r, f, 1 << 20)


# ------------------------------------------------------------------ references

def unity_refs():
    out = os.path.join(CACHE, "unity-" + UNITY + "-2")
    if os.path.exists(os.path.join(out, ".ready")):
        return out
    shutil.rmtree(out, ignore_errors=True)
    os.makedirs(out)
    info = json.loads(fetch("https://services.api.unity.com/unity/editor/release/v1/releases?version=%s&platform=LINUX&architecture=X86_64" % UNITY))
    rel = info["results"][0] if "results" in info else info
    url = [d["url"] for d in rel["downloads"] if d.get("type") == "TAR_XZ"][0]
    log("Unity %s: streaming the editor archive (about 3 GB) and keeping only its assemblies..." % UNITY)
    wanted = ("Editor/Data/Managed/", "Editor/Data/MonoBleedingEdge/lib/mono/unityjit-linux/", "Editor/Data/NetStandard/",
              "Editor/Data/Resources/PackageManager/BuiltInPackages/com.unity.ugui/")
    # curl | xz | tar keeps memory low; tar's wildcards select what we keep.
    cmd = "curl -sSfL '%s' | tar -xJ -C '%s' --wildcards %s" % (url, out, " ".join("'*%s*'" % w for w in wanted))
    subprocess.run(["bash", "-o", "pipefail", "-c", cmd], check=True)
    open(os.path.join(out, ".ready"), "w").write(url)
    return out


def vrchat_refs():
    out = os.path.join(CACHE, "vrchat")
    listing = json.loads(fetch("https://packages.vrchat.com/official?download"))
    chosen = {}
    for name in ("com.vrchat.base", "com.vrchat.worlds"):
        versions = [v for v in listing["packages"][name]["versions"] if re.match(r"^\d+\.\d+\.\d+$", v)]
        versions.sort(key=lambda v: tuple(int(x) for x in v.split(".")))
        chosen[name] = (versions[-1], listing["packages"][name]["versions"][versions[-1]]["url"])
    for name, (ver, url) in chosen.items():
        dest = os.path.join(out, name + "-" + ver)
        if os.path.exists(os.path.join(dest, ".ready")):
            continue
        log("VRChat SDK: %s %s" % (name, ver))
        shutil.rmtree(dest, ignore_errors=True)
        zipfile.ZipFile(io.BytesIO(fetch(url))).extractall(dest)
        open(os.path.join(dest, ".ready"), "w").write(url)
    return [os.path.join(out, n + "-" + v) for n, (v, _) in chosen.items()], {n: v for n, (v, _) in chosen.items()}


def registry_package(name, version):
    dest = os.path.join(CACHE, name + "-" + version)
    if not os.path.exists(os.path.join(dest, ".ready")):
        log("Unity package: %s %s" % (name, version))
        shutil.rmtree(dest, ignore_errors=True)
        data = fetch("https://download.packages.unity.com/%s/-/%s-%s.tgz" % (name, name, version))
        with tarfile.open(fileobj=io.BytesIO(data), mode="r:gz") as t:
            t.extractall(dest)
        open(os.path.join(dest, ".ready"), "w").write(version)
    return dest


def unity_dependencies(roots, builtin_dir):
    """The Unity registry packages the SDK asks for (Timeline, Cinemachine, Post Processing, XR Management...),
    and theirs in turn. Built-in modules and packages Unity ships inside the editor are skipped."""
    builtin = set(os.listdir(builtin_dir)) if os.path.isdir(builtin_dir) else set()
    queue, done, dirs = list(roots), set(), []
    while queue:
        root = queue.pop()
        for pj in glob.glob(os.path.join(root, "**", "package.json"), recursive=True)[:20]:
            try:
                deps = json.load(open(pj, encoding="utf-8")).get("dependencies", {})
            except Exception:
                continue
            for name, ver in deps.items():
                if not name.startswith("com.unity.") or name.startswith("com.unity.modules.") or name in builtin:
                    continue
                if name in done:
                    continue
                done.add(name)
                try:
                    d = registry_package(name, ver)
                except Exception as e:
                    log("  note: couldn't fetch %s %s (%s)" % (name, ver, e))
                    continue
                dirs.append(d)
                queue.append(d)
    return dirs


def other_repos():
    roots = []
    for url in TOOL.get("compileWith", []):
        name = url.rstrip("/").split("/")[-1].replace(".git", "")
        dest = os.path.join(WORK, "with", name)
        if not os.path.exists(dest):
            subprocess.run(["git", "clone", "-q", "--depth", "1", url, dest], check=True)
        roots.append(os.path.join(dest, "vrchat", "unity", "Assets"))
    return roots


# ------------------------------------------------------------------ assemblies

class Asm:
    def __init__(self, name, folder, sources, refs, editor, unsafe, auto, constraints, ours):
        self.name, self.folder, self.sources, self.refs = name, folder, sources, refs
        self.editor, self.unsafe, self.auto, self.constraints, self.ours = editor, unsafe, auto, constraints, ours


def read_asmdef(path):
    text = re.sub(r",\s*([}\]])", r"\1", open(path, encoding="utf-8-sig").read())
    return json.loads(text)


def guid_of(path):
    meta = path + ".meta"
    if os.path.exists(meta):
        m = re.search(r"^guid: ([0-9a-f]{32})", open(meta, encoding="utf-8", errors="replace").read(), re.M)
        if m:
            return m.group(1)
    return None


def collect(roots, ours):
    """Every .asmdef under the roots, with the .cs files that belong to it (not to a deeper .asmdef)."""
    asmdefs = []
    for root in roots:
        for p in glob.glob(os.path.join(root, "**", "*.asmdef"), recursive=True):
            if "~" in os.path.relpath(p, root).split(os.sep)[0]:
                continue
            asmdefs.append(p)
    owners = sorted([os.path.dirname(p) for p in asmdefs], key=len, reverse=True)
    sources = {d: [] for d in owners}
    loose = []
    for root in roots:
        for p in glob.glob(os.path.join(root, "**", "*.cs"), recursive=True):
            parts = os.path.relpath(p, root).split(os.sep)
            if any(x.endswith("~") or x.startswith(".") for x in parts) or "Tests" in parts or "Samples~" in parts:
                continue
            owner = next((d for d in owners if p.startswith(d + os.sep)), None)
            (sources[owner] if owner else loose).append(p)
    asms, by_guid = [], {}
    for p in asmdefs:
        j = read_asmdef(p)
        plats = j.get("includePlatforms", [])
        a = Asm(j["name"], os.path.dirname(p), sources[os.path.dirname(p)], j.get("references", []),
                plats == ["Editor"], j.get("allowUnsafeCode", False), j.get("autoReferenced", True),
                j.get("defineConstraints", []), ours)
        a.precompiled = j.get("precompiledReferences", [])
        a.override = j.get("overrideReferences", False)
        a.version_defines = j.get("versionDefines", [])
        asms.append(a)
        g = guid_of(p)
        if g:
            by_guid[g] = a.name
    return asms, by_guid, loose


def plugin_dlls(roots):
    """Precompiled assemblies shipped in packages (VRChat's SDK DLLs, Roslyn for UdonSharp, Harmony...)."""
    dlls = []
    for root in roots:
        for p in glob.glob(os.path.join(root, "**", "*.dll"), recursive=True):
            low = p.lower().replace(os.sep, "/")
            if any(x in low for x in ("/native/", "/x86/", "/arm", "/android/", "/ios/", "/macos/", "/linux/", "~/", "/tests/")):
                continue
            dlls.append(p)
    return dlls


def explicit_only(path):
    """True for a precompiled DLL whose import settings say 'Auto Reference' is off: only asmdefs naming it get it."""
    try:
        return "isExplicitlyReferenced: 1" in open(path + ".meta", encoding="utf-8", errors="replace").read()
    except OSError:
        return False


def is_managed(path):
    """True for .NET assemblies (they have a CLR header); native DLLs can't be referenced."""
    try:
        data = open(path, "rb").read()
        pe = int.from_bytes(data[0x3C:0x40], "little")
        magic = int.from_bytes(data[pe + 24:pe + 26], "little")
        dirs = pe + 24 + (96 if magic == 0x10B else 112)
        clr = dirs + 14 * 8
        return int.from_bytes(data[clr:clr + 4], "little") != 0
    except Exception:
        return False


def csproj(name, sources, refs, defines, unsafe, out):
    items = "\n".join('    <Compile Include="%s" />' % sx.escape(s) for s in sources)
    refx = "\n".join('    <Reference Include="%s"><HintPath>%s</HintPath><Private>false</Private></Reference>'
                     % (sx.escape(os.path.splitext(os.path.basename(r))[0]), sx.escape(r)) for r in refs)
    return """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <AssemblyName>%s</AssemblyName>
    <LangVersion>9.0</LangVersion>
    <NoStdLib>true</NoStdLib>
    <DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
    <AllowUnsafeBlocks>%s</AllowUnsafeBlocks>
    <DefineConstants>%s</DefineConstants>
    <Nullable>disable</Nullable>
    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
    <NoWarn>$(NoWarn);CS0108;CS0114;CS0162;CS0168;CS0169;CS0219;CS0414;CS0618;CS0649;CS0672;CS1701;CS1702;CS8632;MSB3277;MSB3243</NoWarn>
    <OutputPath>%s</OutputPath>
    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
    <ProduceReferenceAssembly>false</ProduceReferenceAssembly>
  </PropertyGroup>
  <ItemGroup>
%s
  </ItemGroup>
  <ItemGroup>
%s
  </ItemGroup>
</Project>
""" % (sx.escape(name), "true" if unsafe else "false", ";".join(defines), sx.escape(out), items, refx)


ERROR = re.compile(r"^(?P<file>[^(]+\.cs)\((?P<line>\d+),(?P<col>\d+)\): error (?P<code>CS\d+): (?P<msg>.*?)(?: \[.*\])?$")


def build(name, sources, refs, defines, unsafe):
    folder = os.path.join(WORK, "proj", re.sub(r"[^\w.-]", "_", name))
    os.makedirs(folder, exist_ok=True)
    out = os.path.join(WORK, "bin")
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(folder, name + ".csproj"), "w", encoding="utf-8") as f:
        f.write(csproj(name, sources, refs, defines, unsafe, out + os.sep))
    r = subprocess.run(["dotnet", "build", folder, "-nologo", "-v:q", "-clp:NoSummary;ErrorsOnly", "/p:UseSharedCompilation=false"],
                       capture_output=True, text=True)
    errors = []
    for line in (r.stdout + r.stderr).splitlines():
        m = ERROR.match(line.strip())
        if m:
            errors.append(m)
    dll = os.path.join(out, name + ".dll")
    return (dll if r.returncode == 0 and os.path.exists(dll) else None), errors, r.stdout + r.stderr


def main():
    if os.path.exists(os.path.join(WORK, "bin")):
        shutil.rmtree(os.path.join(WORK, "bin"))
    unity = unity_refs()
    data = glob.glob(os.path.join(unity, "**", "Editor", "Data"), recursive=True)[0]
    sdk_dirs, sdk_versions = vrchat_refs()
    tmp = registry_package("com.unity.textmeshpro", "3.0.6")
    nunit = registry_package("com.unity.ext.nunit", "2.0.3")
    deps = unity_dependencies(sdk_dirs, os.path.join(data, "Resources", "PackageManager", "BuiltInPackages"))
    if deps:
        log("Unity packages the SDK needs: %s" % ", ".join(sorted(os.path.basename(d) for d in deps)))
    ugui = os.path.join(data, "Resources", "PackageManager", "BuiltInPackages", "com.unity.ugui")
    log("VRChat SDK %s, Unity %s" % (sdk_versions.get("com.vrchat.worlds"), UNITY))

    # The framework (what Unity compiles against for .NET Framework 4.x) and Unity's own assemblies.
    # .NET Standard 2.1, Unity 2022's default API level: netstandard.dll plus the shims that let assemblies built for
    # .NET Framework (most precompiled plugins) resolve mscorlib, System and friends.
    netstd = glob.glob(os.path.join(data, "NetStandard", "ref", "2.1.0", "netstandard.dll"))
    framework = netstd + sorted(glob.glob(os.path.join(data, "NetStandard", "compat", "2.1.0", "shims", "netfx", "*.dll")))
    # System.Memory and friends: Roslyn (UdonSharp's compiler) was built against these separate assemblies.
    framework += sorted(glob.glob(os.path.join(data, "NetStandard", "compat", "2.1.0", "shims", "netstandard", "*.dll")))
    framework += [p for p in glob.glob(os.path.join(data, "NetStandard", "Extensions", "2.0.0", "*.dll"))
                  if os.path.basename(p) not in {os.path.basename(f) for f in framework}]
    if not netstd:
        sys.exit("netstandard.dll for .NET Standard 2.1 isn't in the Unity download")
    # Editor-only assemblies always compile against the full .NET Framework profile the editor runs on.
    jit = os.path.join(data, "MonoBleedingEdge", "lib", "mono", "unityjit-linux")
    # Only the ones Unity's own editor project files list: the others (Accessibility, System.Net.Http.Formatting...)
    # bring names that clash with packages'.
    core = ("mscorlib", "System", "System.Core", "System.Runtime.Serialization", "System.Xml", "System.Xml.Linq",
            "System.Numerics", "System.Numerics.Vectors", "System.Net.Http", "System.IO.Compression", "Microsoft.CSharp",
            "System.Data", "System.Drawing", "System.Transactions", "System.ComponentModel.Composition")
    framework_editor = [os.path.join(jit, n + ".dll") for n in core if os.path.exists(os.path.join(jit, n + ".dll"))]
    framework_editor += sorted(p for p in glob.glob(os.path.join(jit, "Facades", "*.dll")) if is_managed(p))
    if not framework_editor:
        sys.exit("the editor's .NET Framework profile isn't in the Unity download")
    managed = os.path.join(data, "Managed")
    # The per-module assemblies, as Unity's own project files reference them. UnityEngine.dll and UnityEditor.dll
    # repeat every type the modules have, so referencing them too makes every type ambiguous.
    # Keep the small copies (type forwarders, which precompiled plugins need to resolve UnityEngine) and leave out the
    # large ones (full copies of every module type).
    facades = ("UnityEngine.dll", "UnityEditor.dll")
    big = lambda p: os.path.basename(p) in facades and os.path.getsize(p) > 2_000_000
    engine = sorted(p for p in glob.glob(os.path.join(managed, "UnityEngine", "*.dll")) if not big(p))
    # Of the editor's other assemblies, only the ones Unity's own project files reference.
    editor_extra = [p for p in (os.path.join(managed, n) for n in ("UnityEditor.Graphs.dll", "Unity.CompilationPipeline.Common.dll"))
                    if os.path.exists(p)]
    for p in glob.glob(os.path.join(managed, "*.dll")) + glob.glob(os.path.join(managed, "UnityEngine", "*.dll")):
        if os.path.basename(p) in facades:
            log("  %s: %d KB (%s)" % (os.path.relpath(p, data), os.path.getsize(p) // 1024, "left out" if big(p) else "used"))

    upstream_roots = sdk_dirs + [tmp, ugui] + deps
    # The project-wide defines the SDK sets in Player Settings when it loads (VRC_ENABLE_PLAYER_PERSISTENCE and the like).
    sdk_defines = set()
    for f in glob.glob(os.path.join(sdk_dirs[0], "**", "EnvConfig.cs"), recursive=True) + \
             glob.glob(os.path.join(sdk_dirs[-1], "**", "EnvConfig.cs"), recursive=True):
        sdk_defines |= set(re.findall(r'defines\.Add\("([A-Z0-9_]+)"\)', open(f, encoding="utf-8", errors="replace").read()))
    if os.environ.get("RBI_DUMP"):
        names = set()
        for f in glob.glob(os.path.join(sdk_dirs[0], "**", "*.dll"), recursive=True) + glob.glob(os.path.join(sdk_dirs[-1], "**", "*.dll"), recursive=True):
            data = open(f, "rb").read()
            for m in re.finditer(rb"(?:System(?:Int64|UInt64|UInt32|Int32|Double|Single|Int16|UInt16|Byte|SByte))\.__op_[A-Za-z]+__[A-Za-z0-9_]+", data):
                names.add(m.group().decode() + "  <" + os.path.basename(f))
            for m in re.finditer(rb"(?:UnityEngineRenderSettings\.__[a-z]+_fog[A-Za-z]*__[A-Za-z0-9_]*|__Immobilize__[A-Za-z0-9_]*|UnityEngineUIInputField\.__get_isFocused[A-Za-z0-9_]*|__[gs]et_fogMode__[A-Za-z0-9_]*|RenderSettings\.__[gs]et_ambient[A-Za-z]*__[A-Za-z0-9_]*|DynamicGI\.__UpdateEnvironment[A-Za-z0-9_]*)", data):
                names.add(m.group().decode() + "  <" + os.path.basename(f))
        for n in sorted(names):
            log("EXPOSED " + n)
        log("EXPOSED count %d" % len(names))
    sdk_defines.discard("VRC_SDK_VRCSDK2")  # only set for the retired SDK2
    if sdk_defines:
        log("SDK defines: %s" % ", ".join(sorted(sdk_defines)))
    DEFINES.extend(d for d in sorted(sdk_defines) if d not in DEFINES)
    up_asms, up_guids, _ = collect(upstream_roots, False)
    plugins = [p for p in plugin_dlls(sdk_dirs + [nunit] + deps) if is_managed(p)]
    # VRChat ships editor and player builds of some DLLs (VRCCore-Editor, VRCCore-Standalone): the editor sees only one.
    stems = {os.path.basename(p) for p in plugins}
    plugins = [p for p in plugins if not (os.path.basename(p).endswith("-Standalone.dll")
                                          and os.path.basename(p).replace("-Standalone", "-Editor") in stems)]

    ours_roots = [os.path.join(HERE, "unity", "Assets"), os.path.join(HERE, "vpm")] + other_repos()
    our_asms, our_guids, loose = collect(ours_roots, True)
    by_guid = dict(up_guids, **our_guids)
    all_asms = {a.name: a for a in up_asms + our_asms}

    built, failed = {}, {}
    defines_rt = DEFINES

    def ref_name(r):
        if r.startswith("GUID:"):
            return by_guid.get(r[5:])
        return r

    order, seen = [], set()

    def visit(a, stack=()):
        if a.name in seen or a.name in stack:
            return
        for r in a.refs:
            n = ref_name(r)
            if n in all_asms:
                visit(all_asms[n], stack + (a.name,))
        seen.add(a.name)
        order.append(a)

    for a in all_asms.values():
        visit(a)

    present = {"com.unity.ugui", "com.unity.textmeshpro", "com.vrchat.base", "com.vrchat.worlds", "Unity"}
    present |= {os.path.basename(d).rsplit("-", 1)[0] for d in deps}

    def wanted(a):
        if not a.sources or "Test" in a.name or "UNITY_INCLUDE_TESTS" in a.constraints:
            return False
        return all((c[1:] not in DEFINES) if c.startswith("!") else (c in DEFINES) for c in a.constraints)

    def compile_asm(a):
        refs = (framework_editor if a.editor else framework) + engine + editor_extra
        for r in a.refs:
            n = ref_name(r)
            if n in built:
                refs.append(built[n])
        if not a.ours:
            # Upstream packages: let them see everything built so far too, so a reference we couldn't resolve by
            # GUID doesn't turn into hundreds of false errors.
            refs += [d for n, d in built.items() if not all_asms[n].ours and d not in refs]
        named = set(a.precompiled)
        refs += [p for p in plugins if os.path.basename(p) in named
                 or (not a.override and not explicit_only(p))]
        defines = defines_rt + [v["define"] for v in a.version_defines if v.get("name") in present and v.get("define")]
        return build(a.name, a.sources, refs, defines, a.unsafe)

    # Upstream first, retrying the ones that failed until a pass builds nothing new.
    pending = [a for a in order if not a.ours and wanted(a)]
    last = {}
    while pending:
        still = []
        for a in pending:
            dll, errors, text = compile_asm(a)
            if dll:
                built[a.name] = dll
            else:
                still.append(a)
                last[a.name] = (errors, text)
        if len(still) == len(pending):
            break
        pending = still
    for a in pending:
        errors, text = last[a.name]
        failed[a.name] = errors
        log("  note: couldn't build %s (%d errors): %s" % (a.name, len(errors), errors[0].group("msg") if errors else text.strip()[-300:]))
    log("  built %d of the SDK's and Unity packages' assemblies" % sum(1 for n in built if not all_asms[n].ours))

    problems = []
    for a in order:
        if not a.ours or not wanted(a):
            continue
        dll, errors, text = compile_asm(a)
        if dll:
            built[a.name] = dll
        else:
            failed[a.name] = errors
            problems += errors
            if not errors:
                log(text[-3000:])

    # Assembly-CSharp and Assembly-CSharp-Editor: every loose script, split by Editor folders.
    auto = [built[n] for n, a in all_asms.items() if n in built and a.auto]
    runtime = [p for p in loose if "Editor" not in p.split(os.sep)]
    editor = [p for p in loose if "Editor" in p.split(os.sep)]
    auto_plugins = [p for p in plugins if not explicit_only(p)]
    refs = framework + engine + editor_extra + auto + auto_plugins
    dll, errors, text = build("Assembly-CSharp", runtime, refs, defines_rt, True)
    problems += errors
    if dll:
        refs_editor = framework_editor + engine + editor_extra + auto + auto_plugins + [dll]
        dll2, errors2, text2 = build("Assembly-CSharp-Editor", editor, refs_editor, defines_rt, True)
        problems += errors2
        if not dll2 and not errors2:
            log(text2[-3000:])
    elif not errors:
        log(text[-3000:])

    for n, errs in failed.items():
        if n in ("UdonSharp.Runtime", "UnityEngine.UI", "Unity.TextMeshPro", "VRC.Udon") and not all_asms[n].ours:
            log("  note: %s didn't build here, so errors about its types below may not be real" % n)

    if problems:
        log("")
        seen_lines = set()
        for m in problems:
            f = os.path.relpath(m.group("file"), REPO) if m.group("file").startswith(REPO) else m.group("file")
            key = (f, m.group("line"), m.group("code"))
            if key in seen_lines:
                continue
            seen_lines.add(key)
            log("%s(%s,%s): error %s: %s" % (f, m.group("line"), m.group("col"), m.group("code"), m.group("msg")))
            if os.environ.get("GITHUB_ACTIONS"):
                print("::error file=%s,line=%s,col=%s::%s %s" % (f, m.group("line"), m.group("col"), m.group("code"), m.group("msg")))
        log("\n%d compile error(s)." % len(seen_lines))
        sys.exit(1)
    log("Compiled %d script(s) against Unity %s and the VRChat SDK %s: no errors."
        % (len(runtime) + len(editor) + sum(len(a.sources) for a in our_asms), UNITY, sdk_versions.get("com.vrchat.worlds")))


if __name__ == "__main__":
    main()
