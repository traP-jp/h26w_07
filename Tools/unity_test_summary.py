#!/usr/bin/env python3
"""Unity のテスト結果（NUnit 3 の XML）とログから、落ちたテストとコンパイルの診断を GitHub Actions に出す。

game-ci/unity-test-runner は、テストが落ちるとテスト結果のチェックを作る前に止まる。
コンパイルエラーもログにしか出ない。そこで、このスクリプトでジョブの概要（Summary）と注釈に出す。
コンパイルの診断は Assets/ の下のファイルのものだけを、ファイルと行つきの注釈にする（Analyzer の H26W001・IDISP も含む）。

使い方: python3 Tools/unity_test_summary.py test-results（unity-test-runner の artifactsPath。XML とログが入る）
"""
import os
import pathlib
import re
import sys
import xml.etree.ElementTree as ET


def escape(text):
    """ワークフローコマンドのメッセージとして安全な形にする。"""
    return text.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")


def escape_property(text):
    """ワークフローコマンドのプロパティ（title など）として安全な形にする。"""
    return escape(text).replace(":", "%3A").replace(",", "%2C")


# 診断 ID は CS0029・IDISP001 のほか、数字のあとに英字が来る H26W001（#38 の独自 Analyzer）にも一致させる
COMPILER_RE = re.compile(r"^(?P<file>Assets/[^(\n]+)\((?P<line>\d+),(?P<col>\d+)\): (?P<level>error|warning) (?P<id>[A-Z][A-Z0-9]*\d+): (?P<message>.*)$", re.M)


def compiler_diagnostics(results):
    """ログから Assets/ の下のコンパイルの診断を、重複を除いて返す。"""
    found = {}
    for log in sorted(results.glob("*.log")):
        for m in COMPILER_RE.finditer(log.read_text(encoding="utf-8", errors="replace")):
            key = (m["file"], int(m["line"]), int(m["col"]), m["level"], m["id"])
            found.setdefault(key, m["message"].strip())
    return [(*key, message) for key, message in sorted(found.items())]


def main():
    results = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else "test-results")
    rows, failures = [], []
    for xml in sorted(results.glob("*-results.xml")):
        run = ET.parse(xml).getroot()
        mode = xml.name[: -len("-results.xml")]
        rows.append(f"| {mode} | {run.get('total')} | {run.get('passed')} | {run.get('failed')} | {run.get('skipped')} |")
        for case in run.iter("test-case"):
            if case.get("result") != "Failed":
                continue
            message = (case.findtext("failure/message") or "").strip()
            failures.append((mode, case.get("fullname"), message))

    lines = ["## Unity のテスト", ""]
    if rows:
        lines += ["| モード | 全体 | 成功 | 失敗 | スキップ |", "|---|---|---|---|---|", *rows]
    else:
        lines += ["テスト結果の XML がない。コンパイルエラーなどでテストが始まっていない可能性がある。ログを確かめる。"]
    for mode, name, message in failures:
        lines += ["", f"### ❌ {mode}: `{name}`", "", "```", message[:2000], "```"]
        print(f"::error title={escape_property(mode + ': ' + name)}::{escape(message[:1000])}")

    diagnostics = compiler_diagnostics(results)
    errors = [d for d in diagnostics if d[3] == "error"]
    if errors:
        lines += ["", "### ❌ コンパイルエラー", ""]
        lines += [f"- `{f}:{line}` {i}: {message}" for f, line, _, _, i, message in errors]
    for f, line, col, level, i, message in diagnostics:
        print(f"::{level} file={escape_property(f)},line={line},col={col},title={i}::{escape(message)}")

    summary = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary:
        with open(summary, "a", encoding="utf-8") as f:
            f.write("\n".join(lines) + "\n")
    else:
        print("\n".join(lines))
    return 0


if __name__ == "__main__":
    sys.exit(main())
