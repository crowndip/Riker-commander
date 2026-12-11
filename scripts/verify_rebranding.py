#!/usr/bin/env python3
"""Static first-compilation readiness checks for the Riker Commander rename."""
from __future__ import annotations

import hashlib
import json
import re
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
FAILURES: list[str] = []
STATS: dict[str, int | str] = {}


def fail(message: str) -> None:
    FAILURES.append(message)


def read(path: Path) -> str:
    try:
        return path.read_text(encoding="utf-8")
    except Exception as exc:
        fail(f"UTF-8 read failed: {path.relative_to(ROOT)}: {exc}")
        return ""


def relative_windows_path(base: Path, value: str) -> Path:
    return (base / value.replace("\\", "/")).resolve()


# Product paths and stale source identifiers.
old_name_paths = [p.relative_to(ROOT).as_posix() for p in ROOT.rglob("*") if "camelot" in p.name.lower()]
if old_name_paths:
    fail("Old product name remains in paths: " + ", ".join(old_name_paths[:10]))
STATS["old_name_paths"] = len(old_name_paths)

allowed_old_name_files = {
    "README.md",
    "NOTICE.md",
    "docs/ITERATION_30_RELEASE_NOTES.md",
    "docs/MENU_FEATURE_TRACKER.md",
    "scripts/verify_rebranding.py",
    "src/RikerCommander/appsettings.json",
    "src/RikerCommander.ViewModels/Implementations/Menu/MenuViewModel.cs",
}
old_name_hits: list[str] = []
for path in ROOT.rglob("*"):
    if not path.is_file() or path.name == "SOURCE_MANIFEST.sha256":
        continue
    try:
        text = path.read_text(encoding="utf-8")
    except UnicodeDecodeError:
        continue
    if re.search(r"camelot", text, re.IGNORECASE):
        rel = path.relative_to(ROOT).as_posix()
        if rel not in allowed_old_name_files:
            old_name_hits.append(rel)
        elif rel in {"src/RikerCommander/appsettings.json", "src/RikerCommander.ViewModels/Implementations/Menu/MenuViewModel.cs"} and "https://github.com/IngvarX/Camelot" not in text:
            fail(f"Unexpected old-name use in {rel}")
if old_name_hits:
    fail("Old product name remains outside attribution: " + ", ".join(old_name_hits[:10]))
STATS["old_name_non_attribution_files"] = len(old_name_hits)

# Version and product metadata.
required_text = {
    "Directory.Build.props": ["<Version>0.7.0</Version>"],
    "src/RikerCommander/RikerCommander.csproj": ["<AssemblyName>riker-commander</AssemblyName>", "<CFBundleDisplayName>Riker Commander</CFBundleDisplayName>", "<CFBundleVersion>0.7.0</CFBundleVersion>"],
    "src/RikerCommander/Views/MainWindow.xaml": ['Title="Riker Commander"'],
    "src/RikerCommander/Views/Dialogs/AboutDialog.xaml": ["Riker Commander v{0}"],
    "riker-commander.desktop": ["Name=Riker Commander", "Exec=riker-commander", "Icon=riker-commander"],
}
for rel, needles in required_text.items():
    path = ROOT / rel
    if not path.is_file():
        fail(f"Missing branding file: {rel}")
        continue
    text = read(path)
    for needle in needles:
        if needle not in text:
            fail(f"Missing branding marker in {rel}: {needle}")

# XML-family syntax.
xml_suffixes = {".xml", ".xaml", ".csproj", ".props", ".targets", ".resx"}
xml_files = [p for p in ROOT.rglob("*") if p.is_file() and p.suffix.lower() in xml_suffixes]
for path in xml_files:
    try:
        ET.parse(path)
    except Exception as exc:
        fail(f"XML parse failed: {path.relative_to(ROOT)}: {exc}")
STATS["xml_files"] = len(xml_files)

# JSON syntax.
json_files = list(ROOT.rglob("*.json"))
for path in json_files:
    try:
        json.loads(read(path))
    except Exception as exc:
        fail(f"JSON parse failed: {path.relative_to(ROOT)}: {exc}")
STATS["json_files"] = len(json_files)

# YAML syntax when PyYAML is available.
yaml_files = list(ROOT.rglob("*.yml")) + list(ROOT.rglob("*.yaml"))
try:
    import yaml  # type: ignore
    for path in yaml_files:
        try:
            yaml.safe_load(read(path))
        except Exception as exc:
            fail(f"YAML parse failed: {path.relative_to(ROOT)}: {exc}")
except ImportError:
    pass
STATS["yaml_files"] = len(yaml_files)

# Solution projects and project-to-project references.
solution = ROOT / "RikerCommander.sln"
solution_text = read(solution)
solution_project_values = re.findall(r'^Project\("\{[^}]+\}"\) = "[^"]+", "([^"]+\.(?:csproj|wixproj))"', solution_text, flags=re.MULTILINE)
for value in solution_project_values:
    path = relative_windows_path(ROOT, value)
    if not path.is_file():
        fail(f"Missing solution project: {value}")
all_projects = sorted(ROOT.rglob("*.csproj")) + sorted(ROOT.rglob("*.wixproj"))
if len(solution_project_values) != len(all_projects):
    solution_set = {relative_windows_path(ROOT, v) for v in solution_project_values}
    missing = [p.relative_to(ROOT).as_posix() for p in all_projects if p.resolve() not in solution_set]
    fail(f"Solution lists {len(solution_project_values)} of {len(all_projects)} projects; unlisted: {missing[:10]}")
STATS["solution_projects"] = len(solution_project_values)

project_refs = 0
for project in all_projects:
    text = read(project)
    for value in re.findall(r'<ProjectReference\s+Include="([^"]+)"', text):
        project_refs += 1
        path = relative_windows_path(project.parent, value)
        if not path.is_file():
            fail(f"Missing ProjectReference from {project.relative_to(ROOT)}: {value}")
STATS["project_references"] = project_refs

# Source readability and basic namespace conversion.
cs_files = list(ROOT.rglob("*.cs"))
for path in cs_files:
    text = read(path)
    if re.search(r"\b(?:namespace|using)\s+Camelot\b", text):
        fail(f"Old namespace in {path.relative_to(ROOT)}")
STATS["csharp_files"] = len(cs_files)

# XAML classes and namespaces.
xaml_files = list(ROOT.rglob("*.xaml"))
for path in xaml_files:
    text = read(path)
    if "clr-namespace:Camelot" in text or 'x:Class="Camelot' in text:
        fail(f"Old XAML namespace in {path.relative_to(ROOT)}")
STATS["xaml_files"] = len(xaml_files)

# Main-menu binding audit.
menu_check = subprocess.run([sys.executable, str(ROOT / "scripts/verify_menu_bindings.py")], cwd=ROOT, text=True, capture_output=True)
if menu_check.returncode:
    fail("Menu binding audit failed: " + (menu_check.stdout + menu_check.stderr).strip())
menu_output = (menu_check.stdout + menu_check.stderr).strip()
match = re.search(r"(\d+)/(\d+)", menu_output)
if match:
    STATS["menu_binding_result"] = f"{match.group(1)}/{match.group(2)}"
else:
    STATS["menu_binding_result"] = menu_output or "passed"

# Literal menu-language audit.
menu_text = read(ROOT / "src/RikerCommander/Views/Main/MenuView.xaml")
literal_headers = re.findall(r'Header="(?!\{)([^"]+)"', menu_text)
if len(literal_headers) != 148:
    fail(f"Expected 148 literal menu headers, found {len(literal_headers)}")
if re.search(r"[áčďéěíňóřšťúůýž]", " ".join(literal_headers), re.IGNORECASE):
    fail("Czech literal menu headers remain")
STATS["literal_menu_headers"] = len(literal_headers)

# Branding assets.
try:
    from PIL import Image
    for rel in ["src/RikerCommander/Assets/logo.png", "src/RikerCommander/Assets/logo.ico", "src/RikerCommander/Assets/logo.icns"]:
        path = ROOT / rel
        with Image.open(path) as image:
            image.verify()
except Exception as exc:
    fail(f"Branding asset verification failed: {exc}")

# Generated outputs must not be packaged.
generated_names = {"bin", "obj", ".vs", ".git", "TestResults"}
generated = [p.relative_to(ROOT).as_posix() for p in ROOT.rglob("*") if p.is_dir() and p.name in generated_names]
if generated:
    fail("Generated directories included: " + ", ".join(generated[:10]))
STATS["generated_directories"] = len(generated)

print(json.dumps({"ok": not FAILURES, "stats": STATS, "failures": FAILURES}, indent=2))
sys.exit(1 if FAILURES else 0)
