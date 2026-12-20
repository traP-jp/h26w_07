using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon26Win07.Tests.EditMode
{
    // W48・W47：HUD と停止メニューの、保存された画像の設定と Prefab の中身。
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
        [TestCase("ui/ui_thermometer_mark", 0, 820, 0, 213)]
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
            Assert.That(Parts(path, "m_text", property => property.stringValue.Length > 0), Is.Empty,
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

        [Test]
        public void W48_つまみは下から炎_台_握り_境目の印の順に重なる()
        {
            var gauge = (RectTransform)FindPart(HudPath, "PowerGauge");
            Assert.That(gauge.GetComponent<Image>() == null, Is.True, "親の絵は子の炎より下になるので、台は子に分ける");
            var order = new[] { "Lit", "Base", "GripSide", "Grip", "BurnMark", "SetPower" };
            Assert.That(order.Select(name => FindPart(HudPath, "PowerGauge/" + name).GetSiblingIndex()), Is.Ordered.Ascending.And.Unique);

            // 3枚は同じキャンバスに描いてあるので、同じ大きさ・同じ中心で重ねる
            var flame = (RectTransform)FindPart(HudPath, "PowerGauge/Lit");
            foreach (var name in new[] { "Base", "Grip" })
            {
                var part = (RectTransform)FindPart(HudPath, "PowerGauge/" + name);
                Assert.That(part.sizeDelta, Is.EqualTo(flame.sizeDelta), name);
                Assert.That(part.anchorMin, Is.EqualTo(flame.anchorMin), name);
                Assert.That(part.anchorMax, Is.EqualTo(flame.anchorMax), name);
                Assert.That(part.anchoredPosition, Is.EqualTo(flame.anchoredPosition), name);
                Assert.That(part.pivot, Is.EqualTo(flame.pivot), name);
            }
            using var knob = new SerializedObject(gauge.GetComponent<KnobView>());
            Assert.That(knob.FindProperty("baseImage").objectReferenceValue,
                Is.SameAs(FindPart(HudPath, "PowerGauge/Base").GetComponent<Image>()));

            // 炎の絵は、1100px のキャンバスの中心から右へ 546px 張り出す
            var center = gauge.anchoredPosition.x + gauge.sizeDelta.x / 2f;
            Assert.That(center + 546f / 1100f * flame.sizeDelta.x, Is.LessThanOrEqualTo(3840f), "炎が画面の右端で切れない");
        }

        // ---- 文字（W47、#220 の2章） ----

        [Test]
        public void EndSignalReferencesItsGroupAndHiddenGradientLabel()
        {
            var signal = (RectTransform)FindPart(HudPath, "EndSignal");
            var view = signal.GetComponent<EndSignalView>();
            var group = signal.GetComponent<CanvasGroup>();
            var text = FindPart(HudPath, "EndSignal/Finish").GetComponent<TextMeshProUGUI>();
            Assert.That(signal.gameObject.activeSelf, Is.True);
            Assert.That(signal.anchorMin, Is.EqualTo(new Vector2(0.3f, 0.4f)));
            Assert.That(signal.anchorMax, Is.EqualTo(new Vector2(0.7f, 0.6f)));
            using var serialized = new SerializedObject(view);
            Assert.That(serialized.FindProperty("group").objectReferenceValue, Is.SameAs(group));
            Assert.That(view.FinishText, Is.SameAs(text));
            Assert.That(group.alpha, Is.EqualTo(1f));
            Assert.That(group.interactable || group.blocksRaycasts || group.ignoreParentGroups, Is.False);
            Assert.That(text.gameObject.activeSelf, Is.False);
            Assert.That(text.enableVertexGradient, Is.True);
            var gradient = text.colorGradient;
            Assert.That(ColorUtility.ToHtmlStringRGBA(gradient.topLeft), Is.EqualTo("FFE994FF"));
            Assert.That(ColorUtility.ToHtmlStringRGBA(gradient.bottomLeft), Is.EqualTo("FFD056FF"));
            Assert.That(gradient.topRight, Is.EqualTo(gradient.topLeft));
            Assert.That(gradient.bottomRight, Is.EqualTo(gradient.bottomLeft));
        }

        [TestCase(HudPath, 18)]
        [TestCase(PauseMenuPath, 4)]
        public void W47_HUDと停止メニューに古い文字とふち影の部品が残っていない(string path, int expectedCount)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab.GetComponentsInChildren<Text>(true).Select(text => text.name), Is.Empty);
            var texts = prefab.GetComponentsInChildren<TextMeshProUGUI>(true);
            Assert.That(texts, Has.Length.EqualTo(expectedCount));
            // Outline は Shadow の派生型なので、これで両方を見る。ふちと影はマテリアルが持つ
            Assert.That(texts.Where(text => text.GetComponents<Shadow>().Length > 0).Select(text => text.name), Is.Empty);

            // つまみの境目の印は画像なので、白いふちを残す
            if (path == HudPath)
                Assert.That(prefab.transform.Find("PowerGauge/BurnMark/Mark").GetComponents<Outline>(), Has.Length.EqualTo(1));
        }

        const string Heading = "Heading SDF";
        const string HudNumber = "HudNumber SDF";
        const string Body = "Body SDF";
        const string Pop = "Pop SDF";
        const string White = "FFFFFF";
        const string Pink = "F27D9A";
        const string Ink = "3A22A6";
        const string Gold = "FFD056";
        const HorizontalAlignmentOptions Left = HorizontalAlignmentOptions.Left;
        const HorizontalAlignmentOptions Center = HorizontalAlignmentOptions.Center;
        const HorizontalAlignmentOptions Right = HorizontalAlignmentOptions.Right;

        // 大きさと色は KURABE.md 3章。字間は px の値を字の大きさの 1/100 に直したもの（5.8 ÷ 145.1 など、どれも約4）。
        // #218 で皿の残り秒数と小さい工程名の表示だけを拡大。数字のふちは最も近い Outline 62 を使う。
        // 温度・火力・炎の段階は3章に無いので、TMP に移す前の Prefab の大きさと色を引き継いだ。
        // 停止メニュー（W74・W84）は Figma「停止メニュー v3」の値。ボタンは Pop SDF の 36（Canvas で 72）、色 #3A22A6。
        // 縁取り #FFFAF1 は共通フォントを変えず、View が実行時に材質の複製で付ける（Prefab には保存しない）。見出しは Pop SDF の 40（Canvas で 80）、白、字間 12
        // 数字の色 #FFD28E はプリセットが持つので、文字の色は白。本文はプリセットが無く、Font Asset の中のマテリアルを使う
        [TestCase(HudPath, "MenuCard/DishName", Heading, "Outline", 71.8f, 0f, White, Left)]
        [TestCase(HudPath, "Face/SpeechBubble/SpeechText", Heading, "Outline 91", 91.2f, 0f, Pink, Center)]
        [TestCase(HudPath, "CustomerPanel/Reaction/ReactionQuality", Heading, "Outline 65", 64.8f, 0f, Pink, Center)]
        [TestCase(HudPath, "ScorePanel/RemainingTime", HudNumber, "Outline 145", 145.1f, 4f, White, Right)]
        [TestCase(HudPath, "ScorePanel/Score", HudNumber, "Outline", 93.6f, 4f, White, Right)]
        [TestCase(HudPath, "MenuCard/DishRemaining", HudNumber, "Outline 62", 74f, 4f, White, Right)]
        // 客の枠の、客の左隣の円（W94、#218）。直径 280 の円の中央に出す大きな秒の数字（輪の内側に収まる）。字間は中央寄せがずれないよう 0
        [TestCase(HudPath, "CustomerPanel/CustomerFrame/DishTimer/Seconds", HudNumber, "Outline 62", 110f, 0f, White, Center)]
        [TestCase(HudPath, "ScorePanel/TimeLabel/TimeLabelText", Body, null, 43.2f, 0f, Ink, Center)]
        [TestCase(HudPath, "ScorePanel/ScoreLabel/ScoreLabelText", Body, null, 43.2f, 0f, Ink, Center)]
        [TestCase(HudPath, "MenuCard/Rows/RowTemplate/Large/StepName", Body, null, 72f, 0f, Ink, Left)]
        [TestCase(HudPath, "MenuCard/Rows/RowTemplate/Small/StepName", Body, null, 48f, 0f, Ink, Left)]
        [TestCase(HudPath, "Thermometer/Temperature", Body, null, 62f, 0f, Ink, Center)]
        [TestCase(HudPath, "PowerGauge/SetPower", Body, null, 53f, 0f, Ink, Center)]
        [TestCase(HudPath, "PowerGauge/WeakenedMark/EffectivePower", Body, null, 43f, 0f, Ink, Center)]
        [TestCase(HudPath, "PowerGauge/FlameStage", Body, null, 43f, 0f, Ink, Center)]
        // 開始の合図（W56）。字の高さ（大きさの72%）が画面の約11%と約18%になる
        [TestCase(HudPath, "StartSignal/Ready", HudNumber, "Outline Signal", 330f, 0f, Gold, Center)]
        [TestCase(HudPath, "EndSignal/Finish", HudNumber, "Outline Signal", 540f, 0f, White, Center)]
        [TestCase(HudPath, "StartSignal/Go", HudNumber, "Outline Signal", 540f, 0f, Gold, Center)]
        [TestCase(PauseMenuPath, "Panel/Box/Header/Label", Pop, null, 80f, 12f, White, Center)]
        [TestCase(PauseMenuPath, "Panel/Box/ResumeButton/Label", Pop, null, 72f, 0f, Ink, Center)]
        [TestCase(PauseMenuPath, "Panel/Box/SettingsButton/Label", Pop, null, 72f, 0f, Ink, Center)]
        [TestCase(PauseMenuPath, "Panel/Box/ExitButton/Label", Pop, null, 72f, 0f, Ink, Center)]
        public void W47_文字ごとに決まった書体と大きさと色を使う(string prefabPath, string textPath, string font, string preset,
            float size, float spacing, string color, HorizontalAlignmentOptions alignment)
        {
            var text = FindPart(prefabPath, textPath).GetComponent<TMP_Text>();
            Assert.That(text != null, Is.True, "TMP の文字が無い");
            var fontPath = $"Assets/Fonts/{font}.asset";
            Assert.That(AssetDatabase.GetAssetPath(text.font), Is.EqualTo(fontPath));
            Assert.That(AssetDatabase.GetAssetPath(text.fontSharedMaterial),
                Is.EqualTo(preset == null ? fontPath : $"Assets/Fonts/Materials/{font} - {preset}.mat"));
            Assert.That(text.fontSize, Is.EqualTo(size).Within(0.01f));
            Assert.That(text.characterSpacing, Is.EqualTo(spacing).Within(0.01f));
            Assert.That(ColorUtility.ToHtmlStringRGBA(text.color), Is.EqualTo(color + "FF"));
            Assert.That(text.horizontalAlignment, Is.EqualTo(alignment));
            Assert.That(text.verticalAlignment, Is.EqualTo(VerticalAlignmentOptions.Middle));
            // 書体そのものが太いので、擬似の太字は掛けない。字が縮むとふちも細くなるので、自動の縮小も使わない
            Assert.That(text.fontStyle, Is.EqualTo(FontStyles.Normal));
            Assert.That(text.enableAutoSizing, Is.False);
            Assert.That(text.richText, Is.False);
            Assert.That(text.textWrappingMode, Is.EqualTo(
                text.name == "SpeechText" ? TextWrappingModes.Normal : TextWrappingModes.NoWrap));
        }

        // 停止メニューの View は、見出しの帯と文字を参照で持つ。入れ替わると見出しが出ない
        [Test]
        public void W84_停止メニューのViewの見出しの参照は帯と文字を指す()
        {
            var view = AssetDatabase.LoadAssetAtPath<GameObject>(PauseMenuPath).GetComponent<PauseMenuView>();
            using var serialized = new SerializedObject(view);
            var band = serialized.FindProperty("headerBand").objectReferenceValue as Image;
            var label = serialized.FindProperty("headerLabel").objectReferenceValue as TMP_Text;
            Assert.That(band != null && label != null, Is.True, "headerBand と headerLabel");
            Assert.That(band.transform, Is.SameAs(FindPart(PauseMenuPath, "Panel/Box/Header")));
            Assert.That(label.transform, Is.SameAs(FindPart(PauseMenuPath, "Panel/Box/Header/Label")));
            Assert.That(band.raycastTarget, Is.False);
            Assert.That(label.raycastTarget, Is.False);
        }

        [TestCase(HudPath)]
        [TestCase(PauseMenuPath)]
        public void W47_Prefabに書体とマテリアルの複製が無い(string path)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(path);
            Assert.That(assets.OfType<TMP_Text>(), Is.Not.Empty);
            Assert.That(assets.Where(asset => asset is Material || asset is TMP_FontAsset).Select(asset => asset.name), Is.Empty);
        }

        // 参照の入れ替わりは、View の参照を通して読むほかのテストでは分からない
        [TestCase("", "remainingTimeText", "ScorePanel/RemainingTime")]
        [TestCase("", "scoreText", "ScorePanel/Score")]
        [TestCase("", "timeLabelText", "ScorePanel/TimeLabel/TimeLabelText")]
        [TestCase("", "scoreLabelText", "ScorePanel/ScoreLabel/ScoreLabelText")]
        [TestCase("", "temperatureText", "Thermometer/Temperature")]
        [TestCase("", "setPowerText", "PowerGauge/SetPower")]
        [TestCase("", "effectivePowerText", "PowerGauge/WeakenedMark/EffectivePower")]
        [TestCase("", "flameStageText", "PowerGauge/FlameStage")]
        [TestCase("", "speechText", "Face/SpeechBubble/SpeechText")]
        [TestCase("", "dishNameText", "MenuCard/DishName")]
        [TestCase("", "dishRemainingText", "MenuCard/DishRemaining")]
        [TestCase("", "reactionQualityText", "CustomerPanel/Reaction/ReactionQuality")]
        [TestCase("", "dishTimerText", "CustomerPanel/CustomerFrame/DishTimer/Seconds")]
        [TestCase("MenuCard/Rows/RowTemplate/Large", "nameText", "MenuCard/Rows/RowTemplate/Large/StepName")]
        [TestCase("MenuCard/Rows/RowTemplate/Small", "nameText", "MenuCard/Rows/RowTemplate/Small/StepName")]
        public void W47_Viewの文字の参照は決まった部品を指す(string ownerPath, string field, string textPath)
        {
            MonoBehaviour owner = ownerPath.Length == 0
                ? AssetDatabase.LoadAssetAtPath<GameObject>(HudPath).GetComponent<HudView>()
                : FindPart(HudPath, ownerPath).GetComponent<StepRowLayout>();
            using var serialized = new SerializedObject(owner);
            var text = serialized.FindProperty(field).objectReferenceValue as TMP_Text;
            Assert.That(text != null, Is.True, $"{field} が空か、TMP の文字ではない");
            Assert.That(text.transform, Is.SameAs(FindPart(HudPath, textPath)));
        }

        // W89（#218）：客の枠。枠・切り抜き・客の絵・札の親子関係と、Viewの参照
        [Test, Description("W89-12")]
        public void W89_12_客の枠と切り抜きと札の部品が決まった場所にあり_Viewの参照が合っている()
        {
            var view = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath).GetComponent<HudView>();
            using var serialized = new SerializedObject(view);
            Image Ref(string field, string path)
            {
                var image = serialized.FindProperty(field).objectReferenceValue as Image;
                Assert.That(image != null, Is.True, field);
                Assert.That(image.transform, Is.SameAs(FindPart(HudPath, path)), field);
                return image;
            }

            var frame = Ref("customerFrameImage", "CustomerPanel/CustomerFrame");
            var disc = Ref("dishTimerDiscImage", "CustomerPanel/CustomerFrame/DishTimer");
            var ring = Ref("dishTimerRingImage", "CustomerPanel/CustomerFrame/DishTimer/Ring");
            Ref("customerBodyImage", "CustomerPanel/CustomerFrame/Clip/CustomerBody");
            Ref("customerPanelImage", "CustomerPanel");

            Assert.That(frame.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(frame.gameObject.activeSelf, Is.False, "客が出るまで枠は隠す");
            Assert.That(ring.type, Is.EqualTo(Image.Type.Filled));
            Assert.That(ring.fillMethod, Is.EqualTo(Image.FillMethod.Radial360));
            Assert.That(ring.fillOrigin, Is.EqualTo((int)Image.Origin360.Top));
            Assert.That(ring.fillClockwise, Is.False);
            Assert.That(ring.fillAmount, Is.EqualTo(1f));
            Assert.That(new[] { frame, disc, ring }.Where(image => image.raycastTarget), Is.Empty, "押せない部品");
            Assert.That(FindPart(HudPath, "CustomerPanel/CustomerFrame/Clip").GetComponent<RectMask2D>() != null, Is.True);
            Assert.That(FindPart(HudPath, "CustomerPanel/Reaction").GetComponentInParent<RectMask2D>(true), Is.Null,
                "吹き出しは切り抜きの外");
            Assert.That(FindPart(HudPath, "CustomerPanel/CustomerFrame/DishTimer").GetComponentInParent<RectMask2D>(true), Is.Null,
                "円と数字は切り抜きの外");
            Assert.That(FindPart(HudPath, "CustomerPanel").GetComponent<Image>().enabled, Is.False, "今のパネルの絵と二重に出さない");
        }

        static Transform FindPart(string prefabPath, string path)
        {
            var part = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).transform.Find(path);
            Assert.That(part != null, Is.True, path);
            return part;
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
