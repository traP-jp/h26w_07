"""検査スクリプトの結果を出力する（Tools/check_*.py から使う）。

結果は「パス: 内容」または「パス:行: 内容」の形の文字列で受け取る。
GitHub Actions の中では、PR の差分に表示される注釈（workflow command）の形で出す。
先頭のパスがリポジトリに存在するときだけ、注釈にファイルと行を付ける。
"""
import os
import re

_LOCATION_RE = re.compile(r"^(?P<file>[^:\s][^:]*?)(?::(?P<line>\d+))?: ")


def _escape(text, is_property=False):
    text = text.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")
    if is_property:
        text = text.replace(":", "%3A").replace(",", "%2C")
    return text


def emit(level, text, root):
    """level は "error" か "warning"。root はリポジトリのルート（pathlib.Path）。"""
    if os.environ.get("GITHUB_ACTIONS") != "true":
        print(f"{level}: {text}")
        return
    props = ""
    m = _LOCATION_RE.match(text)
    if m and (root / m.group("file")).exists():
        props = " file=" + _escape(m.group("file"), is_property=True)
        if m.group("line"):
            props += ",line=" + m.group("line")
    print(f"::{level}{props}::{_escape(text)}")
