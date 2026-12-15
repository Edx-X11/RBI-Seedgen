"""Checks the world scripts for C# that UdonSharp can't compile or that fails silently in VRChat (no Unity needed).

Runtime scripts (everything under vrchat/unity/Assets that is not in an Editor folder) must not use:
List/Dictionary/HashSet/Queue/Stack, LINQ, lambdas, try/catch/throw, async/await/yield, interfaces, delegates/events,
static fields (static methods and const are fine), AddListener, or Debug.Log inside Update.
Each UdonSharpBehaviour must declare its sync mode. Every event name an editor builder wires to a button
("_Something") must exist as a public parameterless method in the tool's scripts, and every public parameterless
method that isn't a Unity or VRChat event must start with "_" (so other players can't call it over the network).
"""
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "unity", "Assets")

BLOCKED = [
    (r"\b(List|Dictionary|HashSet|Queue|Stack|IEnumerable|IList)\s*<", "generic collections (use arrays or DataList)"),
    (r"\busing\s+System\.Linq\b", "LINQ"),
    (r"\.(Where|Select|OrderBy|Any|All|First|ToList|ToArray)\s*\(", "LINQ calls"),
    (r"=>", "lambdas and => members"),
    (r"\b(try|catch|finally|throw)\b", "exceptions"),
    (r"\b(async|await|yield)\b", "async and coroutines"),
    (r"\bStartCoroutine\b", "coroutines"),
    (r"\binterface\s+\w", "interfaces"),
    (r"\b(delegate|event)\s+\w", "delegates and C# events"),
    (r"\.AddListener\s*\(", "AddListener (wire OnClick to SendCustomEvent in the editor)"),
    (r"\bSystem\.(IO|Net|Threading|Reflection)\b", "System.IO/Net/Threading/Reflection"),
    (r"\bgoto\b", "goto"),
    (r"~\s*[\w(]", "~ (Udon has no bitwise-not for uint or long; write x ^ -1, or x ^ 0xFFFFFFFFu for uint)"),
]
STATIC_FIELD = re.compile(r"^\s*(public|private|internal|protected)?\s*(readonly\s+)?static\s+(readonly\s+)?[\w\[\]<>,\.]+\s+\w+\s*(=|;)")
UNITY_EVENTS = {"Start", "Update", "LateUpdate", "FixedUpdate", "PostLateUpdate", "Awake", "OnEnable", "OnDisable", "OnDestroy",
                "Interact", "OnDeserialization", "OnPreSerialization", "OnPlayerRestored", "OnValidate"}


AMBIGUOUS = ["VRCStation"]
# Types that live in VRC.SDKBase: a file using them needs "using VRC.SDKBase;" (or the full name).
SDKBASE_TYPES = ["VRCShader", "VRCPlayerApi", "Networking", "Utilities", "VRCUrl", "InputManager"]


def strip(code):
    code = re.sub(r"/\*.*?\*/", lambda m: "\n" * m.group(0).count("\n"), code, flags=re.S)
    code = re.sub(r"//[^\n]*", "", code)
    code = re.sub(r'@"(?:[^"]|"")*"', '""', code)
    return re.sub(r'"(?:\\.|[^"\\\n])*"', '""', code)


def runtime_files():
    for dirpath, dirnames, filenames in os.walk(ASSETS):
        dirnames[:] = [d for d in dirnames if d != "Editor" and not d.endswith("~")]
        for f in sorted(filenames):
            if f.endswith(".cs"):
                yield os.path.join(dirpath, f)


def hiding():
    """UdonSharp can't let a subclass hide a method its base class has (HIDING): Start in both, for example.
    The base must not have it, or the base marks it virtual and the subclass override."""
    classes = {}
    for path in runtime_files():
        code = strip(open(path, encoding="utf-8").read())
        for m in re.finditer(r"class\s+(\w+)\s*:\s*(\w+)", code):
            body = code[m.end():]
            methods = {}
            for mm in re.finditer(r"(public|private|protected|internal)?\s*((?:static|virtual|override|abstract|new)\s+)*\w[\w<>\[\]]*\s+(\w+)\s*\(", body):
                mods = mm.group(0)
                if " static " in " " + mods + " ":
                    continue
                methods[mm.group(3)] = ("override" in mods, "virtual" in mods or "abstract" in mods)
            classes[m.group(1)] = (m.group(2), methods, os.path.relpath(path, HERE))
    out = []
    for name, (base, methods, rel) in classes.items():
        seen = set()
        b = base
        while b in classes and b not in seen:
            seen.add(b)
            bmethods = classes[b][1]
            for meth, (over, _) in methods.items():
                if meth in bmethods and not over and meth not in ("ToString",):
                    out.append("%s: %s.%s() hides %s.%s(); UdonSharp can't compile that (make the base one virtual and override it, or drop it)" % (rel, name, meth, b, meth))
            b = classes[b][0]
    return out


WIDE = r"(?:long|ulong|uint|System\.Int64|System\.UInt64|System\.UInt32)"


def _operand(code, i, step):
    """The operand next to the operator at code[i], going left (step -1) or right (step 1): a name, a literal, a
    call, an indexer, a cast or a bracketed expression."""
    n = len(code)
    j = i + step
    while 0 <= j < n and code[j] in " \t\n":
        j += step
    start = j
    if step < 0:
        while j >= 0:
            if code[j] in ")]":
                close, open_ = code[j], "(" if code[j] == ")" else "["
                depth = 0
                while j >= 0:
                    if code[j] == close: depth += 1
                    elif code[j] == open_:
                        depth -= 1
                        if depth == 0: break
                    j -= 1
                j -= 1
            elif re.match(r"[\w.]", code[j]):
                j -= 1
            else:
                break
        return code[j + 1:start + 1]
    # Going right: an optional cast, then the operand.
    m = re.match(r"\(\s*" + WIDE + r"\s*\)\s*", code[j:])
    cast = ""
    if m:
        cast = m.group(0); j += m.end()
    k = j
    while k < n:
        if code[k] in "([":
            close = ")" if code[k] == "(" else "]"
            depth = 0
            while k < n:
                if code[k] in "([": depth += 1
                elif code[k] in ")]":
                    depth -= 1
                    if depth == 0: break
                k += 1
            k += 1
        elif re.match(r"[\w.]", code[k]):
            k += 1
        else:
            break
    return cast + code[j:k]


def wide_remainders():
    """Udon has % only for int, float and double: not for long, uint or ulong (VRChat's own operator list says so).
    Flags % (and %=) whose operands look long or uint: wide variables, casts, u/L literals, calls returning them."""
    files = list(runtime_files())
    wide_methods = set()
    sources = {}
    for path in files:
        code = strip(open(path, encoding="utf-8").read())
        sources[path] = code
        wide_methods.update(re.findall(r"\b" + WIDE + r"\s+(\w+)\s*\(", code))
    out = []
    for path, code in sources.items():
        def declared(text, kinds):
            names = set(re.findall(r"\b" + kinds + r"(?:\[\])?\s+(\w+)\s*(?=[=;,)])", text))
            for m in re.finditer(r"\b" + kinds + r"\s+([^;()]*);", text):
                for part in m.group(1).split(","):
                    name = re.match(r"\s*(\w+)", part)
                    if name: names.add(name.group(1))
            return names - wide_methods
        # Fields count everywhere; locals and parameters only inside their own method.
        fields = declared("\n".join(l for l in code.split("\n") if re.match(r"\s*(\[.*\]\s*)*(public|private|protected|internal)\b[^(]*[=;]", l)), WIDE)
        starts = [m.start() for m in re.finditer(r"\n\s*(public|private|protected|internal)[^;=\n]*\(", code)]
        # A float or double on either side makes C# do the remainder in floating point, which Udon has.
        for m in re.finditer(r"%", code):
            i = m.start()
            begin = max([st for st in starts if st < i] or [0])
            scope = code[begin:i]
            wide = fields | declared(scope, WIDE)
            floaty = declared(scope, r"(?:float|double)") | declared("\n".join(l for l in code.split("\n") if re.match(r"\s*(\[.*\]\s*)*(public|private|protected|internal)\b[^(]*[=;]", l)), r"(?:float|double)")
            sides = [_operand(code, i, -1), _operand(code, i + (1 if code[i + 1:i + 2] == "=" else 0), 1)]
            if any(set(re.findall(r"[A-Za-z_]\w*", side)) & floaty or re.search(r"\d\.\d*[fFdD]?|\d[fFdD]\b", side) for side in sides):
                continue
            for side in sides:
                tokens = set(re.findall(r"[A-Za-z_]\w*", side))
                calls = set(re.findall(r"([A-Za-z_]\w*)\s*\(", side))
                if (re.search(r"\(\s*" + WIDE + r"\s*\)", side) or re.search(r"\b\d+(?:[uU][lL]?|[lL][uU]?)\b", side)
                        or (tokens & wide and not re.search(r"\(\s*(int|float|double)\s*\)", side)) or calls & wide_methods):
                    line = code.count("\n", 0, i) + 1
                    out.append("%s:%d: %% on a long or uint (%s): Udon only has %% for int, float and double; "
                               "use a - (a / b) * b, or work in int" % (os.path.relpath(path, HERE), line, side.strip()))
                    break
    return out


def main():
    problems = wide_remainders()
    publics = {}
    for path in runtime_files():
        rel = os.path.relpath(path, HERE)
        raw = open(path, encoding="utf-8").read()
        code = strip(raw)
        tool = os.path.relpath(path, os.path.join(ASSETS, "EDX Assets")).split(os.sep)[0]
        for n, line in enumerate(code.split("\n"), 1):
            for pattern, what in BLOCKED:
                # Field initialisers run in the editor as ordinary C#, so ~ is fine there (LayerMask layers = ~0).
                if pattern.startswith("~") and re.match(r"\s*(public|private|protected|internal)\b[^(]*=", line):
                    continue
                if re.search(pattern, line):
                    problems.append("%s:%d: %s" % (rel, n, what))
            if STATIC_FIELD.match(line) and " const " not in line:
                problems.append("%s:%d: static field (UdonSharp rejects them; use const, a parameter or an instance field)" % (rel, n))
        if "using VRC.SDKBase;" not in code and "namespace VRC.SDKBase" not in code:
            for name in SDKBASE_TYPES:
                for n, line in enumerate(code.split("\n"), 1):
                    if re.search(r"(?<![\w.])" + name + r"\s*[.\[]|(?<![\w.])" + name + r"\s+\w", line):
                        problems.append("%s:%d: %s is in VRC.SDKBase: add 'using VRC.SDKBase;'" % (rel, n, name))
                        break
        # Types the SDK defines in both VRC.SDKBase and VRC.SDK3.Components: with both usings, a bare name won't compile.
        if "using VRC.SDKBase;" in code and "using VRC.SDK3.Components;" in code:
            for name in AMBIGUOUS:
                for n, line in enumerate(code.split("\n"), 1):
                    if re.search(r"(?<![\w.])" + name + r"\b", line):
                        problems.append("%s:%d: %s is in both VRC.SDKBase and VRC.SDK3.Components; write VRC.SDK3.Components.%s" % (rel, n, name, name))
        behaviour = re.search(r"class\s+(\w+)\s*:\s*UdonSharpBehaviour", code)
        abstract = re.search(r"abstract\s+class\s+\w+\s*:\s*UdonSharpBehaviour", code)
        if behaviour and not abstract and "UdonBehaviourSyncMode" not in code:
            problems.append("%s: %s has no [UdonBehaviourSyncMode(...)]" % (rel, behaviour.group(1)))
        for m in re.finditer(r"public\s+(override\s+)?void\s+(\w+)\s*\(\s*\)", code):
            name = m.group(2)
            publics.setdefault(tool, set()).add(name)
            callable_ = "[NetworkCallable" in code[max(0, m.start() - 120):m.start()]
            if behaviour and not m.group(1) and not name.startswith("_") and name not in UNITY_EVENTS and not callable_:
                problems.append("%s: public %s() can be called by any player over the network; name it _%s" % (rel, name, name))
        for m in re.finditer(r"void\s+(Update|LateUpdate|FixedUpdate|PostLateUpdate)\s*\(\s*\)\s*\{", code):
            depth, i = 1, m.end()
            while depth and i < len(code):
                depth += {"{": 1, "}": -1}.get(code[i], 0)
                i += 1
            if "Debug.Log" in code[m.end():i]:
                problems.append("%s: Debug.Log inside %s (VRChat drops it and it allocates every frame)" % (rel, m.group(1)))
    # buttons wired in editor builders must reach a real method
    for dirpath, dirnames, filenames in os.walk(ASSETS):
        if os.path.basename(dirpath) != "Editor":
            continue
        for f in filenames:
            if not f.endswith(".cs"):
                continue
            path = os.path.join(dirpath, f)
            tool = os.path.relpath(path, os.path.join(ASSETS, "EDX Assets")).split(os.sep)[0]
            raw = re.sub(r"//[^\n]*", "", open(path, encoding="utf-8").read())
            wired = set()
            for line in raw.split("\n"):
                if re.search(r"\b(Btn|Input|Toggle|Wire)\s*\(|SendCustomEvent", line):
                    wired.update(re.findall(r'"(_[A-Z]\w*)"(?!\s*\+)', line))
            for name in sorted(wired):
                if name not in publics.get(tool, set()) and name not in publics.get("Core", set()):
                    problems.append("%s: wires \"%s\" but no script in %s has public void %s()" % (os.path.relpath(path, HERE), name, tool, name))
    problems += hiding()
    for p in problems:
        print(p)
    count = sum(1 for _ in runtime_files())
    if problems:
        sys.exit("%d problem(s) in %d world script(s)" % (len(problems), count))
    print("Udon check: %d world script(s), no problems" % count)


if __name__ == "__main__":
    main()
