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


def check_meta_files(assets, errors):
    """.meta の欠落と孤立を検査し、Unity が取り込むアセットの数と .meta の一覧を返す。"""
    non_meta = [p for p in assets if not p.endswith(".meta")]
    asset_files = [p for p in non_meta if not is_ignored_by_unity(p)]

    # .gitkeep のように Unity が無視するファイルだけを含むフォルダも、git 上に存在するので .meta が要る
    needed_dirs = set()
    for p in non_meta:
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
    return len(asset_files), actual_meta


def tracked_guids(root, metas, errors):
    """追跡している .meta の GUID からアセットのパスを引く表。GUID の重複も検査する。"""
    guid_to_path = {}
    for m in sorted(metas):
        guid = read_guid(root / m)
        if guid is None:
            errors.append(f"{m}: guid が読めない")
        elif guid in guid_to_path:
            errors.append(f"GUID {guid} が重複: {guid_to_path[guid]} と {m[:-5]}")
        else:
            guid_to_path[guid] = m[:-5]
    return guid_to_path


def untracked_guids(root, tracked_set):
    """git 管理外（ローカルにだけある）の .meta の GUID からアセットのパスを引く表。"""
    guid_to_path = {}
    assets_dir = root / "Assets"
    if not assets_dir.exists():
        return guid_to_path
    for meta in assets_dir.rglob("*.meta"):
        rel = meta.relative_to(root).as_posix()
        if rel in tracked_set:
            continue
        guid = read_guid(meta)
        if guid:
            guid_to_path[guid] = rel[:-5]
    return guid_to_path


def check_reference(rel, guid, tracked_guid, local_guid, errors, unverifiable):
    """1件の GUID 参照を Valid・Invalid・Unverifiable に分類する。"""
    if guid.startswith("0000000000000000"):
        return  # Unity 組み込み
    is_tracked = guid in tracked_guid
    target = tracked_guid.get(guid) or local_guid.get(guid)
    if target is None:
        unverifiable[guid].add(rel)
    elif target.startswith(SANDBOX_PREFIX):
        errors.append(f"{rel}: Assets/_Sandbox/ のアセットを参照している ({target})")
    elif is_tracked:
        pass  # Valid
    elif target.startswith(LOCAL_ONLY_PREFIXES):
        unverifiable[guid].add(rel)
    else:
        errors.append(f"{rel}: git で管理されていないアセットを参照している ({target})")


def check_contents(root, tracked, tracked_guid, local_guid, errors):
    """コンフリクトの残存と GUID 参照を検査し、参照先を確定できない GUID と参照元を返す。"""
    unverifiable = collections.defaultdict(set)
    for rel in tracked:
        path = root / rel
        if path.suffix not in TEXT_EXT:
            continue
        try:
            text = path.read_text(encoding="utf-8", errors="replace")
        except OSError:
            continue
        if CONFLICT_RE.search(text):
            errors.append(f"{rel}: マージコンフリクトの印が残っている")
        if path.suffix not in YAML_EXT:
            continue
        for guid in set(GUID_RE.findall(text)):
            check_reference(rel, guid, tracked_guid, local_guid, errors, unverifiable)
    return unverifiable


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    verbose = "--verbose" in sys.argv
    root = pathlib.Path(args[0] if args else ".").resolve()
    errors = []

    tracked = git_files(root, "Assets", "ProjectSettings", "Packages")
    assets = [p for p in tracked if p.startswith("Assets/")]

    asset_count, metas = check_meta_files(assets, errors)
    tracked_guid = tracked_guids(root, metas, errors)
    local_guid = untracked_guids(root, set(tracked))
    unverifiable = check_contents(root, tracked, tracked_guid, local_guid, errors)

    if verbose:
        for guid, refs in sorted(unverifiable.items()):
            print(f"warning: GUID {guid} の参照先をリポジトリ内で確定できない（パッケージ等）: {', '.join(sorted(refs)[:3])}")
    for e in errors:
        print(f"error: {e}")
    print(f"assets: {asset_count} ファイルを検査、Invalid {len(errors)} 件、Unverifiable {len(unverifiable)} 件")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
