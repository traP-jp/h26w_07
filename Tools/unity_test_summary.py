#!/usr/bin/env python3
"""Unity のテスト結果（NUnit 3 の XML）から、落ちたテストを GitHub Actions に出す。

game-ci/unity-test-runner は、テストが落ちるとテスト結果のチェックを作る前に止まるので、
どのテストが落ちたかをこのスクリプトでジョブの概要（Summary）と注釈に出す。

使い方: python3 Tools/unity_test_summary.py test-results
"""
import os
import pathlib
import sys
import xml.etree.ElementTree as ET


def escape(text):
    """ワークフローコマンドのメッセージとして安全な形にする。"""
    return text.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")


def escape_property(text):
    """ワークフローコマンドのプロパティ（title など）として安全な形にする。"""
    return escape(text).replace(":", "%3A").replace(",", "%2C")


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

    lines = ["## Unity のテスト", "", "| モード | 全体 | 成功 | 失敗 | スキップ |", "|---|---|---|---|---|", *rows]
    if not rows:
        lines += ["", "テスト結果の XML がない。コンパイルエラーなどでテストが始まっていない可能性がある。ログを確かめる。"]
    for mode, name, message in failures:
        lines += ["", f"### ❌ {mode}: `{name}`", "", "```", message[:2000], "```"]
        print(f"::error title={escape_property(mode + ': ' + name)}::{escape(message[:1000])}")

    summary = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary:
        with open(summary, "a", encoding="utf-8") as f:
            f.write("\n".join(lines) + "\n")
    else:
        print("\n".join(lines))
    return 0


if __name__ == "__main__":
    sys.exit(main())
