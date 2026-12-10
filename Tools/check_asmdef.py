#!/usr/bin/env python3
"""asmdef の依存関係を検査する（team-development.md 5.7・10.5、architecture.md 3.2・5.3）。

使い方: python3 Tools/check_asmdef.py [リポジトリのルート]
違反があれば終了コード 1。
"""
import json
import pathlib
import re
import sys

PREFIX = "Hackathon26Win07."

# 自作アセンブリが参照してよい自作アセンブリ（team-development.md 5.7 の表）
ALLOWED = {
    "Game.Core": set(),
    "Contracts.Common": set(),
    "Contracts.Game": {"Game.Core", "Contracts.Common"},
    "Game.TypeI": {"Contracts.Game", "Game.Core", "Contracts.Common"},
    "Game.TypeII": {"Contracts.Game", "Game.Core", "Contracts.Common"},
    "Game.TypeIII": {"Contracts.Game", "Game.Core", "Contracts.Common"},
    "Game.Session": {"Contracts.Game", "Game.Core"},
    "Start": {"Contracts.Common"},
    "Settings": {"Contracts.Common"},
    "Result": {"Contracts.Common", "Contracts.Game", "Game.Core"},
    "Infrastructure": {"Contracts.Common"},
    "Infrastructure.Content": {"Contracts.Common", "Contracts.Game", "Game.Core"},
    "CompositionRoot": None,  # すべて可
}

# Core が参照してよい外部アセンブリ（なし）
CORE_ALLOWED_EXTERNAL = set()


def load_guid_map(root):
    """asmdef の GUID から名前を引く表（GUID 参照に対応するため）。"""
    result = {}
    for meta in root.glob("Assets/**/*.asmdef.meta"):
        m = re.search(r"^guid:\s*([0-9a-f]{32})", meta.read_text(encoding="utf-8"), re.M)
        if not m:
            continue
        asmdef = meta.with_suffix("")
        try:
            result[m.group(1)] = json.loads(asmdef.read_text(encoding="utf-8-sig"))["name"]
        except (OSError, ValueError, KeyError):
            pass
    return result


def resolve(ref, guid_map):
    if ref.startswith("GUID:"):
        return guid_map.get(ref[5:], ref)
    return ref


def main():
    root = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else ".").resolve()
    program = root / "Assets" / "Program"
    errors, warnings = [], []

    guid_map = load_guid_map(root)
    found = {}
    for path in sorted(program.glob("**/*.asmdef")) if program.exists() else []:
        try:
            data = json.loads(path.read_text(encoding="utf-8-sig"))
        except ValueError as e:
            errors.append(f"{path.relative_to(root)}: JSON として読めない ({e})")
            continue
        name = data.get("name", "")
        if not name.startswith(PREFIX):
            errors.append(f"{path.relative_to(root)}: アセンブリ名が {PREFIX} で始まらない ({name})")
            continue
        short = name[len(PREFIX):]
        if short in found:
            errors.append(f"{path.relative_to(root)}: アセンブリ名 {name} が重複している")
        found[short] = (path, data)

    for short in ALLOWED:
        if short not in found:
            warnings.append(f"{PREFIX}{short} の asmdef が見つからない")

    graph = {}
    for short, (path, data) in found.items():
        rel = path.relative_to(root)
        if short not in ALLOWED:
            errors.append(f"{rel}: 5.7 の表にないアセンブリ {PREFIX}{short}。表に追加してから作る")
            continue
        refs = [resolve(r, guid_map) for r in data.get("references", [])]
        own = {r[len(PREFIX):] for r in refs if r.startswith(PREFIX)}
        external = [r for r in refs if not r.startswith(PREFIX)]
        graph[short] = own

        allowed = ALLOWED[short]
        if allowed is not None:
            for r in sorted(own - allowed):
                errors.append(f"{rel}: {PREFIX}{short} から {PREFIX}{r} への参照は許可されていない")

        if short == "Game.Core":
            if not data.get("noEngineReferences", False):
                errors.append(f"{rel}: Core は noEngineReferences: true にする")
            if not data.get("overrideReferences", False) or data.get("precompiledReferences"):
                errors.append(f"{rel}: Core は overrideReferences: true とし、precompiledReferences を空にする")
            for r in external:
                if r not in CORE_ALLOWED_EXTERNAL:
                    errors.append(f"{rel}: Core から外部アセンブリ {r} への参照は許可されていない")

    # 循環の検出
    state = {}

    def visit(node, stack):
        state[node] = 1
        for nxt in graph.get(node, ()):
            if state.get(nxt) == 1:
                cycle = stack[stack.index(nxt):] + [nxt]
                errors.append("循環依存: " + " -> ".join(PREFIX + c for c in cycle))
            elif state.get(nxt) is None:
                visit(nxt, stack + [nxt])
        state[node] = 2

    for node in graph:
        if state.get(node) is None:
            visit(node, [node])

    for w in warnings:
        print(f"warning: {w}")
    for e in errors:
        print(f"error: {e}")
    print(f"asmdef: {len(found)} 個を検査、エラー {len(errors)} 件、警告 {len(warnings)} 件")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
