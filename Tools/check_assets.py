#!/usr/bin/env python3
"""GUID・.meta・YAML の参照整合性を検査する（team-development.md 10.3、P0 の範囲）。

git で追跡しているファイルだけを対象にする。

- Invalid（エラー）: .meta の欠落・孤立、GUID の重複、マージコンフリクトの残存、
  Assets/_Sandbox/ や git 管理外のアセットへの参照
- Unverifiable（警告）: リポジトリ内で参照先を確定できない GUID
  （Unity 組み込み、UPM パッケージ、各自が導入する DOTween 等）

fileID の詳細な検査（P2）は行わない。

使い方: python3 Tools/check_assets.py [リポジトリのルート] [--verbose]
--verbose を付けると Unverifiable の一覧も出す。
"""
import collections
import pathlib
import re
import subprocess
import sys

YAML_EXT = {
    ".unity", ".prefab", ".asset", ".mat", ".controller", ".overrideController",
    ".anim", ".playable", ".spriteatlas", ".spriteatlasv2", ".physicsMaterial2D",
    ".physicMaterial", ".mask", ".signal", ".guiskin", ".fontsettings", ".lighting",
    ".preset", ".scenetemplate", ".renderTexture", ".flare",
}
TEXT_EXT = YAML_EXT | {".cs", ".json", ".asmdef", ".asmref", ".inputactions", ".meta", ".txt", ".xml", ".uss", ".uxml"}
GUID_RE = re.compile(r"guid:\s*([0-9a-f]{32})")
META_GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})", re.M)
CONFLICT_RE = re.compile(r"^(<{7} |>{7} )", re.M)

# git 管理外でも、各自が導入する前提のもの（参照は警告にとどめる）
LOCAL_ONLY_PREFIXES = ("Assets/Plugins/Demigiant/", "Assets/Resources/DOTweenSettings.asset")
SANDBOX_PREFIX = "Assets/_Sandbox/"


def git_files(root, *paths):
    out = subprocess.run(["git", "-C", str(root), "ls-files", "-z", "--", *paths],
                         check=True, capture_output=True).stdout.decode("utf-8")
    return [p for p in out.split("\0") if p]


def is_ignored_by_unity(rel):
    # Unity が取り込まない名前（. で始まる、~ で終わる）は .meta 不要
    for part in pathlib.PurePosixPath(rel).parts:
        if part.startswith(".") or part.endswith("~"):
            return True
    return False


def read_guid(path):
    try:
        m = META_GUID_RE.search(path.read_text(encoding="utf-8", errors="replace"))
    except OSError:
        return None
    return m.group(1) if m else None


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    verbose = "--verbose" in sys.argv
    root = pathlib.Path(args[0] if args else ".").resolve()
    errors, warnings = [], []

    tracked = git_files(root, "Assets", "ProjectSettings", "Packages")
    tracked_set = set(tracked)
    assets = [p for p in tracked if p.startswith("Assets/")]

    # .meta の欠落・孤立
    asset_files = [p for p in assets if not p.endswith(".meta") and not is_ignored_by_unity(p)]
    needed_dirs = set()
    # .gitkeep のように Unity が無視するファイルだけを含むフォルダも、git 上に存在するので .meta が要る
    for p in (q for q in assets if not q.endswith(".meta")):
        parent = pathlib.PurePosixPath(p).parent
        if is_ignored_by_unity(str(parent)):
            continue
        while str(parent) != "Assets":
            needed_dirs.add(str(parent))
            parent = parent.parent
    expected_meta = {p + ".meta" for p in asset_files} | {d + ".meta" for d in needed_dirs}
    actual_meta = {p for p in assets if p.endswith(".meta") and not is_ignored_by_unity(p[:-5])}
    for m in sorted(expected_meta - actual_meta):
        errors.append(f"{m[:-5]}: .meta がコミットされていない")
    for m in sorted(actual_meta - expected_meta):
        errors.append(f"{m}: 対応するアセット（または中身のあるフォルダ）がない孤立した .meta（他の環境で Unity が削除する）")

    # GUID の表と重複
    guid_to_path = {}
    for m in sorted(actual_meta):
        guid = read_guid(root / m)
        if guid is None:
            errors.append(f"{m}: guid が読めない")
            continue
        if guid in guid_to_path:
            errors.append(f"GUID {guid} が重複: {guid_to_path[guid]} と {m[:-5]}")
        else:
            guid_to_path[guid] = m[:-5]

    # git 管理外（ローカルにだけある）の .meta の GUID
    local_guid = {}
    assets_dir = root / "Assets"
    if assets_dir.exists():
        for meta in assets_dir.rglob("*.meta"):
            rel = meta.relative_to(root).as_posix()
            if rel in tracked_set:
                continue
            guid = read_guid(meta)
            if guid:
                local_guid[guid] = rel[:-5]

    # コンフリクトの残存と参照の検査
    unverifiable = collections.defaultdict(set)
    for rel in tracked:
        path = root / rel
        ext = path.suffix
        if ext not in TEXT_EXT:
            continue
        try:
            text = path.read_text(encoding="utf-8", errors="replace")
        except OSError:
            continue
        if CONFLICT_RE.search(text):
            errors.append(f"{rel}: マージコンフリクトの印が残っている")
        if ext not in YAML_EXT or rel.endswith(".meta"):
            continue
        for guid in set(GUID_RE.findall(text)):
            if guid.startswith("0000000000000000"):
                continue  # Unity 組み込み
            if guid in guid_to_path:
                target = guid_to_path[guid]
                if target.startswith(SANDBOX_PREFIX):
                    errors.append(f"{rel}: Assets/_Sandbox/ のアセットを参照している ({target})")
                continue
            if guid in local_guid:
                target = local_guid[guid]
                if target.startswith(SANDBOX_PREFIX):
                    errors.append(f"{rel}: Assets/_Sandbox/ のアセットを参照している ({target})")
                elif target.startswith(LOCAL_ONLY_PREFIXES):
                    unverifiable[guid].add(rel)
                else:
                    errors.append(f"{rel}: git で管理されていないアセットを参照している ({target})")
                continue
            unverifiable[guid].add(rel)

    for guid, refs in sorted(unverifiable.items()):
        warnings.append(f"GUID {guid} の参照先をリポジトリ内で確定できない（パッケージ等）: {', '.join(sorted(refs)[:3])}")

    if verbose:
        for w in warnings:
            print(f"warning: {w}")
    for e in errors:
        print(f"error: {e}")
    print(f"assets: {len(asset_files)} ファイルを検査、Invalid {len(errors)} 件、Unverifiable {len(warnings)} 件")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
