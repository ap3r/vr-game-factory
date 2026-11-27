#!/usr/bin/env python3
"""
VR Game Factory — Automated Pre-Flight Verification Suite.
Works on macOS, Windows, and Linux with Unity 6 (6000.x).

Run before finishing any C#, asset, or scene change:
    python3 scripts/verify_vr_project.py

Optional environment variable if Unity is installed in a custom location:
    UNITY_EDITOR_DIR=/path/to/Unity/Hub/Editor/6000.6.10f1
"""
import glob
import os
import platform
import re
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PROJ = os.path.join(ROOT, "unity-vr-game")
TMP_DIR = tempfile.gettempdir()

ENV = {
    **os.environ,
    "DOTNET_CLI_HOME": TMP_DIR,
    "DOTNET_SKIP_FIRST_TIME_EXPERIENCE": "1",
    "DOTNET_NOLOGO": "1",
}

failures = []


def find_unity_roslyn():
    """Auto-discover Unity 6's bundled dotnet runtime and Roslyn csc.dll across OSes."""
    custom_dir = os.environ.get("UNITY_EDITOR_DIR")
    search_roots = [custom_dir] if custom_dir else []

    sys_name = platform.system()
    if sys_name == "Darwin":
        search_roots.extend(sorted(glob.glob("/Applications/Unity/Hub/Editor/6000.*"), reverse=True))
        for base in search_roots:
            dotnet = os.path.join(base, "Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet")
            cscs = glob.glob(os.path.join(base, "Unity.app/Contents/Resources/Scripting/**/csc.dll"), recursive=True)
            if os.path.exists(dotnet) and cscs:
                return dotnet, cscs[0]
    elif sys_name == "Windows":
        search_roots.extend(sorted(glob.glob(r"C:\Program Files\Unity\Hub\Editor\6000.*"), reverse=True))
        for base in search_roots:
            dotnet = os.path.join(base, r"Editor\Data\NetCoreRuntime\dotnet.exe")
            if not os.path.exists(dotnet):
                dotnet = os.path.join(base, r"Editor\Data\Scripting\DotNetSdk\dotnet.exe")
            cscs = glob.glob(os.path.join(base, r"Editor\Data\**\csc.dll"), recursive=True)
            if os.path.exists(dotnet) and cscs:
                return dotnet, cscs[0]
    else:
        home = os.path.expanduser("~")
        search_roots.extend(sorted(glob.glob(os.path.join(home, "Unity/Hub/Editor/6000.*")), reverse=True))
        for base in search_roots:
            dotnet = os.path.join(base, "Editor/Data/Scripting/DotNetSdk/dotnet")
            cscs = glob.glob(os.path.join(base, "Editor/Data/Scripting/**/csc.dll"), recursive=True)
            if os.path.exists(dotnet) and cscs:
                return dotnet, cscs[0]

    return None, None


DOTNET, CSC_DLL = find_unity_roslyn()


def check(name, ok, detail=""):
    tag = "PASS" if ok else "FAIL"
    print(f"[{tag}] {name}" + (f" — {detail}" if detail else ""))
    if not ok:
        failures.append((name, detail))


def compile_csproj(csproj_path, src_glob, extra_refs=None, out_name="verify.dll"):
    label = f"Compile {os.path.basename(csproj_path)} (New Input System)"
    if not os.path.exists(csproj_path):
        print(
            f"[SKIP] {label} — {os.path.basename(csproj_path)} not generated yet "
            "(open unity-vr-game/ once in Unity 6 to generate .csproj files)"
        )
        return False
    if not DOTNET or not CSC_DLL:
        print(
            f"[SKIP] {label} — Unity 6 Roslyn compiler not found "
            "(install Unity 6 via Unity Hub or set UNITY_EDITOR_DIR)"
        )
        return False

    tree = ET.parse(csproj_path)
    root = tree.getroot()
    refs, defines = [], []
    for elem in root.iter():
        tag = elem.tag.split("}")[-1]
        if tag == "HintPath" and elem.text:
            p = elem.text.strip().replace("\\", "/")
            if not os.path.isabs(p):
                p = os.path.join(PROJ, p)
            if os.path.exists(p):
                refs.append(p)
        elif tag == "DefineConstants" and elem.text:
            for tok in elem.text.split(";"):
                tok = tok.strip()
                if tok and tok != "ENABLE_LEGACY_INPUT_MANAGER":
                    defines.append(tok)
    if extra_refs:
        refs.extend(extra_refs)
    refs = list(dict.fromkeys(refs))
    defines = sorted(set(defines))
    srcs = sorted(glob.glob(src_glob, recursive=True))

    out_dll = os.path.join(TMP_DIR, out_name)
    rsp = os.path.join(TMP_DIR, f"vrfactory_{out_name}.rsp")
    with open(rsp, "w", encoding="utf-8") as f:
        f.write("-target:library\n-nologo\n-nowarn:0169,0414,0618,0649,1701,1702\n")
        f.write(f"-out:{out_dll}\n")
        if defines:
            f.write("-define:" + ";".join(defines) + "\n")
        for r in refs:
            f.write(f"-r:{r}\n")
        for s in srcs:
            f.write(s + "\n")
    res = subprocess.run([DOTNET, CSC_DLL, f"@{rsp}"], capture_output=True, text=True, env=ENV)
    ok = res.returncode == 0
    detail = f"{len(srcs)} files" if ok else (res.stdout.strip() or res.stderr.strip())
    check(label, ok, detail)
    return ok


def audit_legacy_input():
    hits = []
    pattern = re.compile(r"\bInput\.(GetKey|GetKeyDown|GetKeyUp|GetAxis|GetButton|GetMouseButton|mousePosition)")
    for path in sorted(glob.glob(os.path.join(PROJ, "Assets/Scripts/**/*.cs"), recursive=True)):
        if os.path.basename(path) == "VRInput.cs":
            continue
        with open(path, encoding="utf-8") as f:
            txt = f.read()
        for lineno, line in enumerate(txt.splitlines(), 1):
            if line.strip().startswith("//"):
                continue
            if pattern.search(line):
                hits.append(f"{os.path.relpath(path, ROOT)}:{lineno}")
    check("No legacy UnityEngine.Input calls", not hits, ", ".join(hits) if hits else "clean")


def audit_single_class_monobehaviours():
    """Android IL2CPP requires every scene MonoBehaviour to live in its own identically named .cs file."""
    builtins = {
        "MeshFilter", "MeshRenderer", "MeshCollider", "BoxCollider",
        "SphereCollider", "CapsuleCollider", "CharacterController",
        "Camera", "Light", "TextMesh", "AudioListener", "AudioSource",
        "LineRenderer", "Rigidbody", "Canvas", "Animator",
    }
    added = set()
    for ed_path in glob.glob(os.path.join(PROJ, "Assets/Editor/**/*.cs"), recursive=True):
        with open(ed_path, encoding="utf-8") as f:
            txt = f.read()
        added.update(re.findall(r"AddComponent<([A-Za-z0-9_]+)>", txt))

    missing = []
    for cls in sorted(added):
        if cls in builtins:
            continue
        if not glob.glob(os.path.join(PROJ, f"Assets/Scripts/**/{cls}.cs"), recursive=True):
            missing.append(cls)
    check(
        "Android IL2CPP single-class MonoBehaviour file audit",
        not missing,
        "all match filenames" if not missing else f"missing dedicated .cs files: {missing}",
    )


def audit_quest_openxr_feature():
    candidates = glob.glob(os.path.join(PROJ, "Assets/XR/Settings/OpenXR Package Settings.asset"))
    if not candidates:
        check("MetaQuestFeature Android VR enabled", False, "OpenXR Package Settings.asset not found")
        return
    with open(candidates[0], encoding="utf-8") as f:
        txt = f.read()
    enabled_ok = False
    for m in re.finditer(r"m_Name:\s*MetaQuestFeature", txt):
        snippet = txt[m.start() : m.start() + 900]
        if "m_enabled: 1" in snippet:
            enabled_ok = True
            break
    check(
        "MetaQuestFeature Android VR enabled",
        enabled_ok,
        "VR manifest category active" if enabled_ok else "m_enabled != 1 (run VR Factory -> Setup Quest 3 OpenXR & Android)",
    )


def main():
    print("=== VR Game Factory Pre-Flight Verification Suite ===")
    ok_rt = compile_csproj(
        os.path.join(PROJ, "Assembly-CSharp.csproj"),
        os.path.join(PROJ, "Assets/Scripts/**/*.cs"),
        out_name="verify_runtime.dll",
    )
    if ok_rt:
        compile_csproj(
            os.path.join(PROJ, "Assembly-CSharp-Editor.csproj"),
            os.path.join(PROJ, "Assets/Editor/**/*.cs"),
            extra_refs=[os.path.join(TMP_DIR, "verify_runtime.dll")],
            out_name="verify_editor.dll",
        )
    audit_legacy_input()
    audit_single_class_monobehaviours()
    audit_quest_openxr_feature()

    print()
    if failures:
        print(f"RESULT: FAILED ({len(failures)} check(s) failed)")
        sys.exit(1)
    print("RESULT: ALL CHECKS PASSED!")


if __name__ == "__main__":
    main()
