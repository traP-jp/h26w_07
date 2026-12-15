using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // W48：HUD と停止メニューの、保存された画像の設定と Prefab の中身。
    public sealed class HudArtAssetTests
    {
        const string HudPath = "Assets/Prefabs/Game/Hud.prefab";
        const string PauseMenuPath = "Assets/Prefabs/Game/PauseMenu.prefab";

        // 値は KURABE.md 2章（左・下・右・上）。取り込みの設定を固定する処理は Border に触らない
        [TestCase("ui/label_time_kurabe_mock", 24, 24, 24, 24)]
        [TestCase("ui/label_score_kurabe_mock", 24, 24, 24, 24)]
        [TestCase("ui/panel_window_kurabe_mock", 56, 56, 56, 56)]
        [TestCase("ui/step_row_kurabe_mock", 40, 40, 40, 40)]
        [TestCase("ui/step_row_done_kurabe_mock", 28, 28, 28, 28)]
        [TestCase("ui/gauge_frame_kurabe_mock", 52, 0, 52, 0)]
        [TestCase("ui/gauge_small_frame_kurabe_mock", 28, 0, 28, 0)]
        [TestCase("ui/thermometer_bracket_kurabe_mock", 0, 20, 0, 20)]
        [TestCase("title/button_kurabe_normal_mock", 48, 0, 64, 0)]
        [TestCase("title/button_kurabe_selected_mock", 48, 0, 64, 0)]
        [TestCase("title/button_kurabe_pressed_mock", 48, 0, 64, 0)]
        [TestCase("title/button_kurabe_disabled_mock", 48, 0, 64, 0)]
        [TestCase("ui/menu_card_kurabe_mock", 0, 0, 0, 0)]
        public void W48_9スライスの値は取り込み直しても残る(string image, int left, int bottom, int right, int top)
        {
            AssetDatabase.ImportAsset($"{ContentFiles.ResourcesDirectory}/art/{image}.png", ImportAssetOptions.ForceUpdate);

            var sprite = Resources.Load<Sprite>("art/" + image);
            Assert.That(sprite != null, Is.True, image);
            Assert.That(sprite.border, Is.EqualTo(new Vector4(left, bottom, right, top)));
        }

        [TestCase(HudPath)]
        [TestCase(PauseMenuPath)]
        public void W48_HUDと停止メニューのPrefabは制作データの画像を直接参照しない(string path)
        {
            Assert.That(AssetDatabase.GetDependencies(path, true).Where(dependency =>
                dependency.StartsWith($"{ContentFiles.ResourcesDirectory}/art/", StringComparison.Ordinal) ||
                dependency.StartsWith("Assets/_Sandbox/", StringComparison.Ordinal)), Is.Empty);

            Assert.That(Parts(path, "m_Sprite", property => property.objectReferenceValue != null), Is.Empty,
                "画像はスロット ID で受け取る");
            Assert.That(Parts(path, "m_Text", property => property.stringValue.Length > 0), Is.Empty,
                "文言を Prefab に保存しない");
        }

        [Test]
        public void W48_飾りの画像と文字は入力を受け取らない()
        {
            Assert.That(Parts(HudPath, "m_RaycastTarget", property => property.boolValue), Is.Empty);
            // 停止メニューで受け取るのは、後ろの画面を押させない暗幕と3つのボタンだけ
            Assert.That(Parts(PauseMenuPath, "m_RaycastTarget", property => property.boolValue),
                Is.EquivalentTo(new[] { "Panel", "ResumeButton", "SettingsButton", "ExitButton" }));
        }

        // Prefab の部品のうち、保存された項目が条件に合う物の名前
        static List<string> Parts(string path, string propertyName, Func<SerializedProperty, bool> matches)
        {
            var found = new List<string>();
            var checkedCount = 0;
            foreach (var component in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MonoBehaviour>(true))
            {
                using var serialized = new SerializedObject(component);
                var property = serialized.FindProperty(propertyName);
                if (property == null) continue;
                checkedCount++;
                if (matches(property)) found.Add(component.name);
            }
            Assert.That(checkedCount, Is.Positive, $"{path} に {propertyName} を持つ部品が無い");
            return found;
        }
    }
}
