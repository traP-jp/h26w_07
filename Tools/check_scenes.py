#!/usr/bin/env python3
"""シーンの存在とビルド対象への登録を検査する（team-development.md 10.6、architecture.md 12.1）。

使い方: python3 Tools/check_scenes.py [リポジトリのルート]
"""
import pathlib
import re
import sys

REQUIRED = ["Assets/Scenes/Start.unity", "Assets/Scenes/Game.unity", "Assets/Scenes/Result.unity"]
ENTRY_RE = re.compile(r"-\s*enabled:\s*(\d)\s*\n\s*path:\s*(.+?)\s*\n\s*guid:\s*([0-9a-f]{32})")


def meta_guid(path):
    meta = path.with_name(path.name + ".meta")
    if not meta.exists():
        return None
    m = re.search(r"^guid:\s*([0-9a-f]{32})", meta.read_text(encoding="utf-8"), re.M)
    return m.group(1) if m else None


def main():
    root = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else ".").resolve()
    errors = []
    settings = root / "ProjectSettings" / "EditorBuildSettings.asset"
    entries = ENTRY_RE.findall(settings.read_text(encoding="utf-8"))
    registered = {path: (enabled == "1", guid) for enabled, path, guid in entries}

    for enabled, path, guid in entries:
        scene = root / path
        if not scene.exists():
            errors.append(f"Build Settings の {path} が存在しない")
            continue
        actual = meta_guid(scene)
        if actual != guid:
            errors.append(f"Build Settings の {path} の GUID が .meta と一致しない（{guid} / {actual}）")

    for path in REQUIRED:
        if not (root / path).exists():
            errors.append(f"{path} が存在しない")
        elif path not in registered:
            errors.append(f"{path} が Build Settings に登録されていない")
        elif not registered[path][0]:
            errors.append(f"{path} が Build Settings で無効になっている")

    if entries and entries[0][1] != REQUIRED[0]:
        errors.append(f"起動シーン（Build Settings の先頭）が {REQUIRED[0]} ではない（{entries[0][1]}）")

    for e in errors:
        print(f"error: {e}")
    print(f"scenes: {len(entries)} 個が登録済み、エラー {len(errors)} 件")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
