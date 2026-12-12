"""Tools/unity_test_summary.py のテスト。

実行: python3 -I -m unittest discover -s Tools/tests -v
"""
import contextlib
import importlib.util
import io
import os
import pathlib
import sys
import tempfile
import textwrap
import unittest
from unittest import mock

TOOLS = pathlib.Path(__file__).resolve().parent.parent


def load(name):
    spec = importlib.util.spec_from_file_location(name, TOOLS / f"{name}.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


unity_test_summary = load("unity_test_summary")

# Unity のコンパイルのログ（CI と同じく、パスの区切りは /）
MIXED_LOG = textwrap.dedent("""\
    Compiling assembly Hackathon26Win07.Start
    Assets/Program/Start/A.cs(10,5): error CS0029: Cannot implicitly convert type 'int' to 'string'
    Assets/Program/Start/B.cs(3,9): warning IDISP001: Dispose created
    Assets/Program/Start/C.cs(7,13): error H26W001: Subscribe の戻り値を捨てています。
    Library/PackageCache/x/D.cs(1,1): warning CS0618: パッケージの中の警告は出さない
""")


class UnityTestSummaryTest(unittest.TestCase):
    def run_summary(self, log_text):
        """main() を実行し、(標準出力, 概要) を返す。"""
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        results = pathlib.Path(tmp.name)
        (results / "editmode.log").write_text(log_text, encoding="utf-8")
        summary = results / "summary.md"
        out = io.StringIO()
        with mock.patch.object(sys, "argv", ["summary", str(results)]), \
                mock.patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": str(summary)}), \
                contextlib.redirect_stdout(out):
            self.assertEqual(unity_test_summary.main(), 0)
        return out.getvalue(), summary.read_text(encoding="utf-8")

    def test_annotates_every_diagnostic_id(self):
        out, _ = self.run_summary(MIXED_LOG)
        annotations = [line for line in out.splitlines() if line.startswith("::")]
        self.assertEqual(annotations, [
            "::error file=Assets/Program/Start/A.cs,line=10,col=5,title=CS0029::Cannot implicitly convert type 'int' to 'string'",
            "::warning file=Assets/Program/Start/B.cs,line=3,col=9,title=IDISP001::Dispose created",
            "::error file=Assets/Program/Start/C.cs,line=7,col=13,title=H26W001::Subscribe の戻り値を捨てています。",
        ])

    def test_summary_lists_only_errors(self):
        _, summary = self.run_summary(MIXED_LOG)
        errors = [line for line in summary.splitlines() if line.startswith("- `")]
        self.assertEqual(errors, [
            "- `Assets/Program/Start/A.cs:10` CS0029: Cannot implicitly convert type 'int' to 'string'",
            "- `Assets/Program/Start/C.cs:7` H26W001: Subscribe の戻り値を捨てています。",
        ])


if __name__ == "__main__":
    unittest.main()
