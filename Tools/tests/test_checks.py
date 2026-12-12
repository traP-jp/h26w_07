"""Tools/check_*.py のテスト。一時フォルダに小さなリポジトリを作り、正常な例と壊れた例で検査する。

実行: python3 -I -m unittest discover -s Tools/tests -v
"""
import contextlib
import hashlib
import importlib.util
import io
import json
import os
import pathlib
import subprocess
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


check_asmdef = load("check_asmdef")
check_assets = load("check_assets")
check_scenes = load("check_scenes")


def guid(n):
    # 先頭が 0 の並びだと Unity 組み込みの GUID として扱われるので、a で始める
    return f"a{n:031x}"


class FixtureRepo:
    """一時フォルダの git リポジトリ。"""

    def __init__(self, test):
        tmp = tempfile.TemporaryDirectory()
        test.addCleanup(tmp.cleanup)
        self.root = pathlib.Path(tmp.name)
        self.git("init", "-q")
        self.git("config", "user.email", "test@example.com")
        self.git("config", "user.name", "test")
        self.git("config", "commit.gpgsign", "false")

    def git(self, *args):
        subprocess.run(["git", "-C", str(self.root), *args], check=True, capture_output=True)

    def write(self, rel, text):
        path = self.root / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(textwrap.dedent(text), encoding="utf-8")

    def asset(self, rel, guid_value, text=""):
        """アセットと .meta を書く。親フォルダの .meta も作る。"""
        self.write(rel, text)
        self.write(rel + ".meta", f"fileFormatVersion: 2\nguid: {guid_value}\n")
        parent = pathlib.PurePosixPath(rel).parent
        while str(parent) != "Assets":
            meta = self.root / f"{parent}.meta"
            if not meta.exists():
                self.write(f"{parent}.meta", f"fileFormatVersion: 2\nguid: {hashlib.md5(str(parent).encode()).hexdigest()}\nfolderAsset: yes\n")
            parent = parent.parent

    def commit(self, message="commit"):
        self.git("add", "-A")
        self.git("commit", "-q", "--allow-empty", "-m", message)

    def run(self, module, *args, env=None):
        """main() を実行し、(終了コード, 出力) を返す。"""
        out = io.StringIO()
        env = env or {}
        with mock.patch.object(sys, "argv", ["check", str(self.root), *args]), \
                mock.patch.dict(os.environ, env), contextlib.redirect_stdout(out):
            if "GITHUB_ACTIONS" not in env:
                os.environ.pop("GITHUB_ACTIONS", None)
            code = module.main()
        return code, out.getvalue()


def prefab_referencing(*guids):
    lines = ["%YAML 1.1", "--- !u!1 &1", "GameObject:", "  m_Name: A"]
    lines += [f"  m_Ref{i}: {{fileID: 2100000, guid: {g}, type: 2}}" for i, g in enumerate(guids)]
    return "\n".join(lines) + "\n"


class CheckAssetsTest(unittest.TestCase):
    def setUp(self):
        self.repo = FixtureRepo(self)
        self.repo.asset("Assets/Materials/B.mat", guid(2), "%YAML 1.1\n")

    def test_valid_reference_passes(self):
        self.repo.asset("Assets/Prefabs/A.prefab", guid(1), prefab_referencing(guid(2)))
        self.repo.commit()
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 0, out)

    def test_missing_meta(self):
        self.repo.write("Assets/Materials/C.mat", "%YAML 1.1\n")
        self.repo.commit()
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 1)
        self.assertIn("error: Assets/Materials/C.mat: .meta がコミットされていない", out)

    def test_orphan_meta(self):
        self.repo.write("Assets/Materials/Gone.mat.meta", f"guid: {guid(9)}\n")
        self.repo.commit()
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 1)
        self.assertIn("Assets/Materials/Gone.mat.meta: 対応するアセット", out)

    def test_duplicate_guid(self):
        self.repo.asset("Assets/Materials/C.mat", guid(2), "%YAML 1.1\n")
        self.repo.commit()
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 1)
        self.assertIn(f"GUID {guid(2)} が重複", out)

    def test_conflict_marker_with_line(self):
        self.repo.asset("Assets/Prefabs/A.prefab", guid(1), "%YAML 1.1\n<<<<<<< HEAD\n=======\n>>>>>>> other\n")
        self.repo.commit()
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 1)
        self.assertIn("error: Assets/Prefabs/A.prefab:2: マージコンフリクトの印が残っている", out)

    def test_reference_to_sandbox(self):
        self.repo.write(".gitignore", "/Assets/_Sandbox/\n/Assets/_Sandbox.meta\n")
        self.repo.asset("Assets/_Sandbox/me/Tmp.mat", guid(5), "%YAML 1.1\n")
        self.repo.asset("Assets/Prefabs/A.prefab", guid(1), prefab_referencing(guid(5)))
        self.repo.commit()
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 1)
        self.assertIn("error: Assets/Prefabs/A.prefab:5: Assets/_Sandbox/ のアセットを参照している", out)

    def test_reference_to_untracked_asset(self):
        self.repo.asset("Assets/Prefabs/A.prefab", guid(1), prefab_referencing(guid(6)))
        self.repo.commit()
        self.repo.asset("Assets/Materials/Local.mat", guid(6), "%YAML 1.1\n")  # コミットしない
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 1)
        self.assertIn("git で管理されていないアセットを参照している (Assets/Materials/Local.mat)", out)

    def test_reference_to_deleted_asset(self):
        self.repo.asset("Assets/Prefabs/A.prefab", guid(1), prefab_referencing(guid(2)))
        self.repo.commit("add")
        (self.repo.root / "Assets/Materials/B.mat").unlink()
        (self.repo.root / "Assets/Materials/B.mat.meta").unlink()
        (self.repo.root / "Assets/Materials.meta").unlink()
        self.repo.commit("delete")
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 1)
        self.assertIn(f"error: Assets/Prefabs/A.prefab:5: 削除されたか GUID が変わったアセットを参照している (Assets/Materials/B.mat、GUID {guid(2)})", out)

    def test_reference_to_regenerated_meta(self):
        # 同じパスで .meta が作り直され、GUID だけが変わった
        self.repo.asset("Assets/Prefabs/A.prefab", guid(1), prefab_referencing(guid(2)))
        self.repo.commit("add")
        self.repo.write("Assets/Materials/B.mat.meta", f"fileFormatVersion: 2\nguid: {guid(8)}\n")
        self.repo.commit("regenerate meta")
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 1)
        self.assertIn(f"error: Assets/Prefabs/A.prefab:5: 削除されたか GUID が変わったアセットを参照している (Assets/Materials/B.mat、GUID {guid(2)})", out)

    def test_edited_meta_keeping_guid_is_valid(self):
        self.repo.asset("Assets/Prefabs/A.prefab", guid(1), prefab_referencing(guid(2)))
        self.repo.commit("add")
        self.repo.write("Assets/Materials/B.mat.meta", f"fileFormatVersion: 2\nguid: {guid(2)}\nlabels: [x]\n")
        self.repo.commit("edit meta")
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 0, out)

    def test_moved_asset_is_valid(self):
        self.repo.asset("Assets/Prefabs/A.prefab", guid(1), prefab_referencing(guid(2)))
        self.repo.commit("add")
        self.repo.git("mv", "Assets/Materials/B.mat", "Assets/Prefabs/B.mat")
        self.repo.git("mv", "Assets/Materials/B.mat.meta", "Assets/Prefabs/B.mat.meta")
        (self.repo.root / "Assets/Materials.meta").unlink()
        self.repo.commit("move")
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 0, out)

    def test_unknown_guid_is_unverifiable(self):
        self.repo.asset("Assets/Prefabs/A.prefab", guid(1), prefab_referencing(guid(7)))
        self.repo.commit()
        code, out = self.repo.run(check_assets, "--verbose")
        self.assertEqual(code, 0, out)
        self.assertIn("Unverifiable 1 件", out)
        self.assertIn(f"warning: GUID {guid(7)}", out)

    def assembly_referencing(self, rel, key, *guids):
        """GUID で参照する .asmdef（key="references"）か .asmref（key="reference"）を書く。GUID の行は4行目から。"""
        refs = [f"GUID:{g}" for g in guids]
        if key == "references":
            data = {"name": "Hackathon26Win07.Start", "references": refs}
        else:
            data = {"reference": refs[0]}
        self.repo.asset(rel, guid(1), json.dumps(data, indent=4) + "\n")

    def test_asmdef_reference_by_guid_passes(self):
        self.repo.asset("Assets/Program/Common/Common.asmdef", guid(3), asmdef("Contracts.Common"))
        self.assembly_referencing("Assets/Program/Start/Start.asmdef", "references", guid(3))
        self.repo.commit()
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 0, out)

    def test_asmdef_reference_to_regenerated_meta(self):
        # 参照先の .asmdef.meta だけが別の GUID で作り直され、参照元は旧 GUID のまま
        self.repo.asset("Assets/Program/Common/Common.asmdef", guid(3), asmdef("Contracts.Common"))
        self.assembly_referencing("Assets/Program/Start/Start.asmdef", "references", guid(3))
        self.repo.commit("add")
        self.repo.write("Assets/Program/Common/Common.asmdef.meta", f"fileFormatVersion: 2\nguid: {guid(4)}\n")
        self.repo.commit("regenerate meta")
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 1, out)
        self.assertIn(f"error: Assets/Program/Start/Start.asmdef:4: 削除されたか GUID が変わったアセットを参照している (Assets/Program/Common/Common.asmdef、GUID {guid(3)})", out)

    def test_asmref_reference_to_deleted_asmdef(self):
        self.repo.asset("Assets/Program/Common/Common.asmdef", guid(3), asmdef("Contracts.Common"))
        self.assembly_referencing("Assets/Program/Extra/Extra.asmref", "reference", guid(3))
        self.repo.commit("add")
        (self.repo.root / "Assets/Program/Common/Common.asmdef").unlink()
        (self.repo.root / "Assets/Program/Common/Common.asmdef.meta").unlink()
        (self.repo.root / "Assets/Program/Common.meta").unlink()
        self.repo.commit("delete")
        code, out = self.repo.run(check_assets)
        self.assertEqual(code, 1, out)
        self.assertIn(f"error: Assets/Program/Extra/Extra.asmref:2: 削除されたか GUID が変わったアセットを参照している (Assets/Program/Common/Common.asmdef、GUID {guid(3)})", out)

    def test_asmdef_reference_to_package_is_unverifiable(self):
        # 履歴にない GUID（UPM パッケージの asmdef など）はエラーにしない
        self.assembly_referencing("Assets/Program/Start/Start.asmdef", "references", guid(7))
        self.repo.commit()
        code, out = self.repo.run(check_assets, "--verbose")
        self.assertEqual(code, 0, out)
        self.assertIn("Unverifiable 1 件", out)
        self.assertIn(f"warning: GUID {guid(7)}", out)

    def test_github_annotation(self):
        self.repo.asset("Assets/Prefabs/A.prefab", guid(1), "%YAML 1.1\n<<<<<<< HEAD\n")
        self.repo.commit()
        code, out = self.repo.run(check_assets, env={"GITHUB_ACTIONS": "true"})
        self.assertEqual(code, 1)
        self.assertIn("::error file=Assets/Prefabs/A.prefab,line=2::Assets/Prefabs/A.prefab:2: マージコンフリクト", out)


def asmdef(name, references=(), **extra):
    return json.dumps({"name": f"Hackathon26Win07.{name}", "references": list(references), **extra})


CORE = {"noEngineReferences": True, "overrideReferences": True, "precompiledReferences": []}


class CheckAsmdefTest(unittest.TestCase):
    def setUp(self):
        self.repo = FixtureRepo(self)
        self.repo.write("Assets/Program/Game/Core/Core.asmdef", asmdef("Game.Core", **CORE))

    def test_allowed_reference_passes(self):
        self.repo.write("Assets/Program/Game/TypeI/TypeI.asmdef",
                        asmdef("Game.TypeI", ["Hackathon26Win07.Game.Core"]))
        code, out = self.repo.run(check_asmdef)
        self.assertEqual(code, 0, out)

    def test_forbidden_reference(self):
        self.repo.write("Assets/Program/Game/TypeI/TypeI.asmdef",
                        asmdef("Game.TypeI", ["Hackathon26Win07.Game.TypeII"]))
        self.repo.write("Assets/Program/Game/TypeII/TypeII.asmdef", asmdef("Game.TypeII"))
        code, out = self.repo.run(check_asmdef)
        self.assertEqual(code, 1)
        self.assertIn("error: Assets/Program/Game/TypeI/TypeI.asmdef: Hackathon26Win07.Game.TypeI から "
                      "Hackathon26Win07.Game.TypeII への参照は許可されていない", out)

    def test_forbidden_reference_by_guid(self):
        self.repo.write("Assets/Program/Game/TypeII/TypeII.asmdef", asmdef("Game.TypeII"))
        self.repo.write("Assets/Program/Game/TypeII/TypeII.asmdef.meta", f"guid: {guid(3)}\n")
        self.repo.write("Assets/Program/Start/Start.asmdef", asmdef("Start", [f"GUID:{guid(3)}"]))
        code, out = self.repo.run(check_asmdef)
        self.assertEqual(code, 1)
        self.assertIn("Hackathon26Win07.Start から Hackathon26Win07.Game.TypeII への参照は許可されていない", out)

    def test_core_must_not_reference_engine(self):
        self.repo.write("Assets/Program/Game/Core/Core.asmdef", asmdef("Game.Core"))
        code, out = self.repo.run(check_asmdef)
        self.assertEqual(code, 1)
        self.assertIn("Core は noEngineReferences: true にする", out)

    def test_core_must_not_reference_external(self):
        self.repo.write("Assets/Program/Game/Core/Core.asmdef", asmdef("Game.Core", ["R3.Unity"], **CORE))
        code, out = self.repo.run(check_asmdef)
        self.assertEqual(code, 1)
        self.assertIn("Core から外部アセンブリ R3.Unity への参照は許可されていない", out)

    def test_unknown_assembly(self):
        self.repo.write("Assets/Program/Misc/Misc.asmdef", asmdef("Misc"))
        code, out = self.repo.run(check_asmdef)
        self.assertEqual(code, 1)
        self.assertIn("5.7 の表にないアセンブリ Hackathon26Win07.Misc", out)

    def test_cycle(self):
        self.repo.write("Assets/Program/Game/Core/Core.asmdef",
                        asmdef("Game.Core", ["Hackathon26Win07.Contracts.Game"], **CORE))
        self.repo.write("Assets/Program/Contracts/Game/Game.asmdef",
                        asmdef("Contracts.Game", ["Hackathon26Win07.Game.Core"]))
        code, out = self.repo.run(check_asmdef)
        self.assertEqual(code, 1)
        self.assertIn("循環依存: ", out)

    def test_github_annotation(self):
        self.repo.write("Assets/Program/Misc/Misc.asmdef", asmdef("Misc"))
        code, out = self.repo.run(check_asmdef, env={"GITHUB_ACTIONS": "true"})
        self.assertEqual(code, 1)
        self.assertIn("::error file=Assets/Program/Misc/Misc.asmdef::", out)


START, GAME, RESULT = (f"Assets/Scenes/{n}.unity" for n in ("Start", "Game", "Result"))


class CheckScenesTest(unittest.TestCase):
    def setUp(self):
        self.repo = FixtureRepo(self)
        for i, path in enumerate((START, GAME, RESULT), start=1):
            self.repo.asset(path, guid(i), "%YAML 1.1\n")

    def settings(self, *entries):
        """entries は (有効か, パス, GUID) の並び。"""
        body = "".join(f"  - enabled: {int(e)}\n    path: {p}\n    guid: {g}\n" for e, p, g in entries)
        self.repo.write(check_scenes.SETTINGS,
                        "%YAML 1.1\n--- !u!1045 &1\nEditorBuildSettings:\n  m_Scenes:\n" + body)

    def test_valid_settings_pass(self):
        self.settings((1, START, guid(1)), (1, GAME, guid(2)), (1, RESULT, guid(3)))
        code, out = self.repo.run(check_scenes)
        self.assertEqual(code, 0, out)

    def test_registered_scene_missing(self):
        self.settings((1, START, guid(1)), (1, GAME, guid(2)), (1, RESULT, guid(3)),
                      (1, "Assets/Scenes/Old.unity", guid(4)))
        code, out = self.repo.run(check_scenes)
        self.assertEqual(code, 1)
        self.assertIn(f"error: {check_scenes.SETTINGS}:14: 登録されている Assets/Scenes/Old.unity が存在しない", out)

    def test_guid_mismatch(self):
        self.settings((1, START, guid(1)), (1, GAME, guid(9)), (1, RESULT, guid(3)))
        code, out = self.repo.run(check_scenes)
        self.assertEqual(code, 1)
        self.assertIn(f"{GAME} の GUID が .meta と一致しない", out)

    def test_required_scene_not_registered(self):
        self.settings((1, START, guid(1)), (1, GAME, guid(2)))
        code, out = self.repo.run(check_scenes)
        self.assertEqual(code, 1)
        self.assertIn(f"{RESULT} が Build Settings に登録されていない", out)

    def test_required_scene_disabled(self):
        self.settings((1, START, guid(1)), (0, GAME, guid(2)), (1, RESULT, guid(3)))
        code, out = self.repo.run(check_scenes)
        self.assertEqual(code, 1)
        self.assertIn(f"{GAME} が Build Settings で無効になっている", out)

    def test_first_scene_must_be_start(self):
        self.settings((1, GAME, guid(2)), (1, START, guid(1)), (1, RESULT, guid(3)))
        code, out = self.repo.run(check_scenes)
        self.assertEqual(code, 1)
        self.assertIn(f"{check_scenes.SETTINGS}:5: 起動シーン（Build Settings の先頭）が {START} ではない", out)


if __name__ == "__main__":
    unittest.main()
