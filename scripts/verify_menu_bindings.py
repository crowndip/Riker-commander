#!/usr/bin/env python3
"""Require enabled menu leaves to have commands or two-way toggle bindings."""

from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
MENU_XAML = ROOT / "src/RikerCommander/Views/Main/MenuView.xaml"
WINDOW_XAML = ROOT / "src/RikerCommander/Views/MainWindow.xaml"
COMMAND_IDS = ROOT / "src/RikerCommander.ViewModels/Implementations/Menu/MenuCommandIds.cs"
DISPATCHER = ROOT / "src/RikerCommander.ViewModels/Implementations/Menu/MenuViewModel.cs"
AVALONIA_NS = "{https://github.com/avaloniaui}"


def has_toggle_binding(item: ET.Element) -> bool:
    return item.attrib.get("ToggleType") in {"CheckBox", "Radio"} and bool(
        re.fullmatch(
            r"\{Binding\s+\w+(?:\.\w+)*\s*,\s*Mode\s*=\s*TwoWay\s*\}",
            item.attrib.get("IsChecked", ""),
        )
    )


root = ET.parse(MENU_XAML).getroot()
leaves = []
for item in root.iter(AVALONIA_NS + "MenuItem"):
    if not any(child.tag == AVALONIA_NS + "MenuItem" for child in item):
        leaves.append(item)

missing_bindings = [
    item.attrib.get("Header", "<unnamed>")
    for item in leaves
    if item.attrib.get("IsEnabled") != "False"
    and "Command" not in item.attrib
    and not has_toggle_binding(item)
]

def text(path: Path) -> str:
    return path.read_text(encoding="utf-8")

constants = set(re.findall(r"public const string (\w+)", text(COMMAND_IDS)))
xaml_references = set(
    re.findall(r"MenuCommandIds\.(\w+)", text(MENU_XAML) + text(WINDOW_XAML))
)
dispatch_cases = set(re.findall(r"case MenuCommandIds\.(\w+)", text(DISPATCHER)))

undefined_ids = sorted(xaml_references - constants)
unhandled_ids = sorted(xaml_references - dispatch_cases)
enabled = sum(
    item.attrib.get("IsEnabled") != "False" and "Command" in item.attrib
    for item in leaves
)
toggles = sum(
    item.attrib.get("IsEnabled") != "False"
    and "Command" not in item.attrib
    and has_toggle_binding(item)
    for item in leaves
)
disabled = sum(item.attrib.get("IsEnabled") == "False" for item in leaves)

print(
    f"Menu leaves: {len(leaves)}; command-bound: {enabled}; "
    f"toggle-bound: {toggles}; explicitly disabled: {disabled}"
)
if missing_bindings:
    print("Enabled leaves without a command or two-way toggle binding:", *missing_bindings, sep="\n  - ")
if undefined_ids:
    print("Undefined command ids:", *undefined_ids, sep="\n  - ")
if unhandled_ids:
    print("Unhandled command ids:", *unhandled_ids, sep="\n  - ")

sys.exit(bool(missing_bindings or undefined_ids or unhandled_ids))
