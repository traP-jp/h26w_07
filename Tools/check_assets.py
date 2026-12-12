#!/usr/bin/env python3
"""GUID・.meta・YAML の参照整合性を検査する（team-development.md 10.3、P0 の範囲）。

git で追跡しているファイルだけを対象にする。

- Invalid（エラー）: .meta の欠落・孤立、GUID の重複、マージコンフリクトの残存、
  Assets/_Sandbox/ や git 管理外のアセットへの参照、
  削除されたアセットへの参照（git の履歴で、削除された .meta や書き換わる前の .meta が持っていた GUID）
- 参照を検査するのは、YAML のアセットの `guid:` と、.asmdef の references・.asmref の reference にある `GUID:`
- Unverifiable（警告）: リポジトリにも履歴にもない GUID（Unity 組み込み、UPM パッケージ等）

削除されたアセットの検出には git の全履歴が要る。浅い clone では警告を出し、検出が不完全になる。

fileID の詳細な検査（P2）は行わない。

使い方: python3 Tools/check_assets.py [リポジトリのルート] [--verbose]
--verbose を付けると Unverifiable の一覧も出す。
"""
import collections
import pathlib
import re
import subprocess
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from ci_report import emit  # noqa: E402

YAML_EXT = {
    ".unity", ".prefab", ".asset", ".mat", ".controller", ".overrideController",
    ".anim", ".playable", ".spriteatlas", ".spriteatlasv2", ".physicsMaterial2D",
    ".physicMaterial", ".mask", ".signal", ".guiskin", ".fontsettings", ".lighting",
    ".preset", ".scenetemplate", ".renderTexture", ".flare",
}
TEXT_EXT = YAML_EXT | {".cs", ".json", ".asmdef", ".asmref", ".inputactions", ".meta", ".txt", ".xml", ".uss", ".uxml"}
GUID_RE = re.compile(r"guid:\s*([0-9a-f]{32})")
# .asmdef の references と .asmref の reference は "GUID:<32桁>" の形で GUID を参照できる
ASSEMBLY_REF_EXT = {".asmdef", ".asmref"}
ASSEMBLY_GUID_RE = re.compile(r'"GUID:([0-9a-f]{32})"')
META_GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})", re.M)
CONFLICT_RE = re.compile(r"^(<{7} |>{7} )", re.M)

SANDBOX_PREFIX = "Assets/_Sandbox/"


def git(root, *args, stdin=None):
    return subprocess.run(["git", "-C", str(root), *args], input=stdin,
                          check=True, capture_output=True).stdout


def git_files(root, *paths):
    out = git(root, "ls-files", "-z", "--", *paths).decode("utf-8")
    return [p for p in out.split("\0") if p]


def line_of(text, index):
    return text.count("\n", 0, index) + 1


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


def vanished_guids(root):
    """履歴で削除された .meta と書き換えられた .meta の、変更前の GUID からアセットのパスを引く表。

    同じパスで .meta が作り直されると GUID だけが変わり、旧 GUID への参照が切れる。
    書き換え前の GUID が今も使われていれば、check_reference で先に Valid になる。
    """
    log = git(root, "log", "--diff-filter=DM", "--no-renames", "--format=commit %H",
              "--name-only", "-z", "--", "Assets").decode("utf-8")
    # -z では、コミットの行とファイル名が NUL で区切られる
    specs, commit = [], None
    for token in log.replace("\n", "\0").split("\0"):
        if token.startswith("commit "):
            commit = token[len("commit "):]
        elif token.endswith(".meta") and commit:
            specs.append((f"{commit}^:{token}", token[:-5]))
    if not specs:
        return {}
    out = git(root, "cat-file", "--batch", stdin="".join(s + "\n" for s, _ in specs).encode("utf-8"))
    guid_to_path = {}
    pos = 0
    for _, path in specs:
        header_end = out.index(b"\n", pos)
        header = out[pos:header_end].split()
        pos = header_end + 1
        if header[-1] == b"missing":
            continue
        size = int(header[2])
        m = META_GUID_RE.search(out[pos:pos + size].decode("utf-8", errors="replace"))
        pos += size + 1
        if m:
            guid_to_path.setdefault(m.group(1), path)
    return guid_to_path


def check_reference(location, guid, known, errors, unverifiable):
    """1件の GUID 参照を Valid・Invalid・Unverifiable に分類する。location は「パス:行」。"""
    if guid.startswith("0000000000000000"):
        return  # Unity 組み込み
    tracked_guid, local_guid, vanished_guid = known
    target = tracked_guid.get(guid) or local_guid.get(guid)
    if target is not None and target.startswith(SANDBOX_PREFIX):
        errors.append(f"{location}: Assets/_Sandbox/ のアセットを参照している ({target})")
    elif guid in tracked_guid:
        pass  # Valid
    elif target is not None:
        errors.append(f"{location}: git で管理されていないアセットを参照している ({target})")
    elif guid in vanished_guid:
        errors.append(f"{location}: 削除されたか GUID が変わったアセットを参照している ({vanished_guid[guid]}、GUID {guid})")
    else:
        unverifiable[guid].add(location.rsplit(":", 1)[0])


def check_contents(root, tracked, known, errors):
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
        conflict = CONFLICT_RE.search(text)
        if conflict:
            errors.append(f"{rel}:{line_of(text, conflict.start())}: マージコンフリクトの印が残っている")
        if path.suffix in YAML_EXT:
            pattern = GUID_RE
        elif path.suffix in ASSEMBLY_REF_EXT:
            pattern = ASSEMBLY_GUID_RE
        else:
            continue
        seen = set()
        for m in pattern.finditer(text):
            guid = m.group(1)
            if guid in seen:
                continue  # 同じ GUID は最初の参照だけを報告する
            seen.add(guid)
            check_reference(f"{rel}:{line_of(text, m.start())}", guid, known, errors, unverifiable)
    return unverifiable


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    verbose = "--verbose" in sys.argv
    root = pathlib.Path(args[0] if args else ".").resolve()
    errors = []

    tracked = git_files(root, "Assets", "ProjectSettings", "Packages")
    assets = [p for p in tracked if p.startswith("Assets/")]

    asset_count, metas = check_meta_files(assets, errors)
    known = (tracked_guids(root, metas, errors), untracked_guids(root, set(tracked)), vanished_guids(root))
    unverifiable = check_contents(root, tracked, known, errors)

    warnings = []
    if git(root, "rev-parse", "--is-shallow-repository").strip() == b"true":
        warnings.append("浅い clone のため、削除されたアセットへの参照を検出しきれない（CI では fetch-depth: 0 にする）")
    if verbose:
        for guid, refs in sorted(unverifiable.items()):
            print(f"warning: GUID {guid} の参照先をリポジトリ内で確定できない（パッケージ等）: {', '.join(sorted(refs)[:3])}")
    for w in warnings:
        emit("warning", w, root)
    for e in errors:
        emit("error", e, root)
    print(f"assets: {asset_count} ファイルを検査、Invalid {len(errors)} 件、Unverifiable {len(unverifiable)} 件")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
