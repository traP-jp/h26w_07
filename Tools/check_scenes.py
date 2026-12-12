#!/usr/bin/env python3
"""シーンの存在とビルド対象への登録を検査する（team-development.md 10.6、architecture.md 12.1）。

使い方: python3 Tools/check_scenes.py [リポジトリのルート]
"""
import pathlib
import re
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from ci_report import emit  # noqa: E402

SETTINGS = "ProjectSettings/EditorBuildSettings.asset"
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
    text = (root / SETTINGS).read_text(encoding="utf-8")
    # (有効か, パス, GUID, Build Settings 内の行)
    entries = [(m.group(1) == "1", m.group(2), m.group(3), text.count("\n", 0, m.start()) + 1)
               for m in ENTRY_RE.finditer(text)]
    enabled_by_path = {path: enabled for enabled, path, _, _ in entries}

    for _, path, guid, line in entries:
        scene = root / path
        if not scene.exists():
            errors.append(f"{SETTINGS}:{line}: 登録されている {path} が存在しない")
            continue
        actual = meta_guid(scene)
        if actual != guid:
            errors.append(f"{SETTINGS}:{line}: {path} の GUID が .meta と一致しない（{guid} / {actual}）")

    for path in REQUIRED:
        if not (root / path).exists():
            errors.append(f"{path} が存在しない")
        elif path not in enabled_by_path:
            errors.append(f"{SETTINGS}: {path} が Build Settings に登録されていない")
        elif not enabled_by_path[path]:
            errors.append(f"{SETTINGS}: {path} が Build Settings で無効になっている")

    if entries and entries[0][1] != REQUIRED[0]:
        errors.append(f"{SETTINGS}:{entries[0][3]}: 起動シーン（Build Settings の先頭）が {REQUIRED[0]} ではない（{entries[0][1]}）")

    for e in errors:
        emit("error", e, root)
    print(f"scenes: {len(entries)} 個が登録済み、エラー {len(errors)} 件")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
