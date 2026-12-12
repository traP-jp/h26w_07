#!/usr/bin/env python3
"""asmdef の依存関係を検査する（team-development-supplement.md 5.7、team-development.md 10.5、architecture.md 3.2・5.3）。

使い方: python3 Tools/check_asmdef.py [リポジトリのルート]
違反があれば終了コード 1。
"""
import json
import pathlib
import re
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from ci_report import emit  # noqa: E402

PREFIX = "Hackathon26Win07."

# 自作アセンブリが参照してよい自作アセンブリ（team-development-supplement.md 5.7 の表）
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
    "EditorTools": None,  # すべて可。Editor 専用（content-editor.md 議題1）
}

# Editor プラットフォームだけに入れるアセンブリ。実行時のアセンブリからは参照できない
EDITOR_ONLY = {"EditorTools"}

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


def load_asmdefs(root, errors):
    """Assets/Program/ の asmdef を読み、アセンブリ名（接頭辞なし）から (パス, 内容) を引く表を返す。"""
    found = {}
    for path in sorted((root / "Assets" / "Program").glob("**/*.asmdef")):
        rel = path.relative_to(root).as_posix()  # Windows でも / で表記する
        try:
            data = json.loads(path.read_text(encoding="utf-8-sig"))
        except ValueError as e:
            errors.append(f"{rel}: JSON として読めない ({e})")
            continue
        name = data.get("name", "")
        if not name.startswith(PREFIX):
            errors.append(f"{rel}: アセンブリ名が {PREFIX} で始まらない ({name})")
            continue
        short = name[len(PREFIX):]
        if short in found:
            errors.append(f"{rel}: アセンブリ名 {name} が重複している")
        found[short] = (path, data)
    return found


def check_core(rel, data, external, errors):
    """Core は Unity にも外部アセンブリにも依存しない（architecture.md 1, 3.2）。"""
    if not data.get("noEngineReferences", False):
        errors.append(f"{rel}: Core は noEngineReferences: true にする")
    if not data.get("overrideReferences", False) or data.get("precompiledReferences"):
        errors.append(f"{rel}: Core は overrideReferences: true とし、precompiledReferences を空にする")
    for r in external:
        errors.append(f"{rel}: Core から外部アセンブリ {r} への参照は許可されていない")


def check_references(root, found, guid_map, errors):
    """5.7 の表に照らして参照を検査し、自作アセンブリ間の参照グラフを返す。"""
    graph = {}
    for short, (path, data) in found.items():
        rel = path.relative_to(root).as_posix()  # Windows でも / で表記する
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
            check_core(rel, data, external, errors)
        if short in EDITOR_ONLY and data.get("includePlatforms") != ["Editor"]:
            errors.append(f"{rel}: {PREFIX}{short} は includePlatforms を [\"Editor\"] だけにする")
        for r in sorted(own & EDITOR_ONLY):
            if short not in EDITOR_ONLY:
                errors.append(f"{rel}: 実行時のアセンブリから Editor 専用の {PREFIX}{r} は参照できない")
    return graph


def check_cycles(graph, errors):
    """深さ優先探索で循環依存を検出する。"""
    visiting, done = set(), set()

    def visit(node, stack):
        visiting.add(node)
        for nxt in graph.get(node, ()):
            if nxt in visiting:
                cycle = stack[stack.index(nxt):] + [nxt]
                errors.append("循環依存: " + " -> ".join(PREFIX + c for c in cycle))
            elif nxt not in done:
                visit(nxt, stack + [nxt])
        visiting.discard(node)
        done.add(node)

    for node in graph:
        if node not in done:
            visit(node, [node])


def main():
    root = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else ".").resolve()
    errors = []

    found = load_asmdefs(root, errors)
    warnings = [f"{PREFIX}{short} の asmdef が見つからない" for short in ALLOWED if short not in found]
    graph = check_references(root, found, load_guid_map(root), errors)
    check_cycles(graph, errors)

    for w in warnings:
        emit("warning", w, root)
    for e in errors:
        emit("error", e, root)
    print(f"asmdef: {len(found)} 個を検査、エラー {len(errors)} 件、警告 {len(warnings)} 件")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
