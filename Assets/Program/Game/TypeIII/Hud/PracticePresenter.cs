using System;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Game.TypeIII
{
    public sealed class PracticePresenter : IStartable, ILateTickable, IDisposable
    {
        readonly HudView hud;
        readonly IGameOutput output;
        readonly IPracticeOutput practice;
        readonly PresentationCatalog catalog;
        readonly Vector4[] circles = new Vector4[3];
        PracticeLesson lesson;
        StageProjection projection;
        RectTransform root, panel, good, retry, choices, next, card;
        Button playButton, backButton;
        int shownStep;
        int shownPage;
        bool hasShownDialogue;
        TextMeshProUGUI caption, progress;
        RectTransform pausedSign, bandGuide, bandFrame, bandTag;
        TextMeshProUGUI targetLabel;
        Vector2 strongPoint;
        RawImage example;
        Image curtain;
        Material mask;
        Sprite rounded;
        Texture2D shape;
        readonly Color ink = new Color32(43, 28, 98, 255);
        readonly Color gold = new Color32(255, 221, 77, 255);

        public PracticePresenter(HudView hud, IGameOutput output, PresentationCatalog catalog)
        {
            this.hud = hud;
            this.output = output;
            practice = output as IPracticeOutput;
            this.catalog = catalog;
        }

        static RectTransform Box(Transform parent, string name, float w, float h, float x = 0, float y = 0)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        void Plate(RectTransform rect, Color color)
        {
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = rounded;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
        }

        TextMeshProUGUI Text(RectTransform r, string label, int size, Color color)
        {
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.color = color;
            t.font = TMP_Settings.defaultFontAsset;
            t.alignment = TextAlignmentOptions.Center;
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = size * .7f;
            t.raycastTarget = false;
            t.text = label;
            return t;
        }

        RectTransform Button(Transform parent, string key, float x, float y, float w, Action fn)
        {
            var rect = Box(parent, key, w, 122, x, y);
            Plate(rect, gold);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            button.targetGraphic.raycastTarget = true;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => fn());
            Text(Box(rect, "Label", w - 28, 110), lesson.Line(key), 61, ink);
            return rect;
        }

        static RawImage Art(Transform parent, string path, float w, float h, float y)
        {
            var img = Box(parent, path, w, h, 0, y).gameObject.AddComponent<RawImage>();
            img.texture = Resources.Load<Texture2D>("art/" + path);
            img.raycastTarget = false;
            return img;
        }

        public void Start()
        {
            lesson = practice?.Lesson;
            if (lesson == null) return;
            projection = new StageProjection(catalog.Stage);
            card = (RectTransform)hud.Card.transform;
            var parent = (RectTransform)card.parent;
            parent.Find("ScorePanel").gameObject.SetActive(false);
            parent.Find("CustomerPanel").gameObject.SetActive(false);
            card.anchoredPosition = new Vector2(40, -36);
            card.localScale = Vector3.one * .82f;
            root = Box(parent, "Practice", 0, 0);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            shape = new Texture2D(80, 80, TextureFormat.RGBA32, false);
            for (int y = 0; y < 80; y++)
            for (int x = 0; x < 80; x++)
            {
                var p = new Vector2(Mathf.Max(0, Mathf.Abs(x-39.5f)-5), Mathf.Max(0, Mathf.Abs(y-39.5f)-5));
                shape.SetPixel(x, y, new Color(1,1,1, Mathf.Clamp01(34.5f - p.magnitude)));
            }
            shape.Apply();
            rounded = Sprite.Create(shape, new Rect(0,0,80,80), Vector2.one * .5f, 100, 0,
                SpriteMeshType.FullRect, new Vector4(39,39,39,39));
            curtain = Box(root, "Focus", 0, 0).gameObject.AddComponent<Image>();
            curtain.rectTransform.anchorMin = Vector2.zero;
            curtain.rectTransform.anchorMax = Vector2.one;
            mask = new Material(Resources.Load<Shader>("Tutorial/Focus"));
            curtain.material = mask;
            curtain.raycastTarget = false;
            CreateCookingGuides();
            panel = Box(root, "Subtitle", 1780, 350, 0, -217);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f,1);
            Plate(panel, ink);
            progress = Text(Box(panel, "Progress", 1220, 80, -200, 101), "", 49, gold);
            progress.alignment = TextAlignmentOptions.Left;
            caption = Text(Box(panel, "Message", 1610, 190, 0, -42), "", 73, Color.white);
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.fontSizeMin = 42;
            next = Button(panel, "next", 730, 101, 320, OnNextClicked);
            next.localScale = Vector3.one * .74f;
            good = Box(root, "Good", 385, 360);
            Art(good, "ui/customer_reaction_frame", 385, 360, 0);
            Art(good, "customer/customer_reaction_good", 243, 243, 21);
            retry = Box(root, "Retry", 445, 392);
            Plate(retry, ink);
            Art(retry, "hazard/hazard_bug", 170, 170, 0).rectTransform.anchoredPosition = new Vector2(-100,0);
            example = Art(retry, "kitchen/kitchen_fire_3", 200, 236, 0);
            example.rectTransform.anchoredPosition = new Vector2(95,0);
            choices = Box(root, "Complete", 1570, 370);
            Plate(choices, ink);
            playButton = Button(choices, "play", -363, 0, 663, () => OnFinishClicked(true)).GetComponent<Button>();
            backButton = Button(choices, "back", 363, 0, 663, () => OnFinishClicked(false)).GetComponent<Button>();
            LateTick();
        }

        void OnNextClicked()
        {
            if (hasShownDialogue) practice.RequestNext(shownStep, shownPage);
        }

        void OnFinishClicked(bool play)
        {
            if (playButton != null) playButton.interactable = false;
            if (backButton != null) backButton.interactable = false;
            practice.Finish(play);
        }

        void CreateCookingGuides()
        {
            pausedSign = Box(root, "CookingPaused", 768, 127);
            Plate(pausedSign, ink);
            for (int i = 0; i < 2; i++)
                Plate(Box(pausedSign, "PauseBar", 20, 62, -318 + i*36, 0), gold);
            Text(Box(pausedSign,"Label", 584, 93, 54, 0), lesson.Line("paused_label"), 62, gold);

            bandGuide = Box(root, "BandGuide", 0, 0);
            bandFrame = Box(bandGuide, "Frame", 0, 0);
            // A hollow nine-slice leaves the actual orange target and marker visible.
            void Outline(string name, Color color, float padding, float density)
            {
                var edge = Box(bandFrame, name, padding, padding);
                edge.anchorMin = Vector2.zero;
                edge.anchorMax = Vector2.one;
                Plate(edge, color);
                var image = edge.GetComponent<Image>();
                image.fillCenter = false;
                image.pixelsPerUnitMultiplier = density;
            }
            Outline("Shadow", ink, 14, 1.9f);
            Outline("Glow", gold, 0, 3.1f);
            bandTag = Box(bandGuide, "Target", 392, 108);
            var pointer = Box(bandTag, "Pointer", 50, 50, -187, 0);
            pointer.localRotation = Quaternion.Euler(0,0,45);
            pointer.gameObject.AddComponent<Image>().color = ink;
            pointer.GetComponent<Image>().raycastTarget = false;
            Plate(bandTag, ink);
            targetLabel = Text(Box(bandTag,"Label", 365, 90), "", 59, gold);
        }

        // Track the HUD's actual target, including canvas scaling and recipe changes.
        void ShowCookingGuides(int n, PracticePhase phase)
        {
            pausedSign.gameObject.SetActive(lesson.CookingPaused);
            if (lesson.CookingPaused)
            {
                var bottom = root.InverseTransformPoint(card.TransformPoint(
                    new Vector2(card.rect.center.x, card.rect.yMin)));
                pausedSign.anchoredPosition = new Vector2(bottom.x, bottom.y - 88);
            }

            // 強火達成後の焦げ説明では、既に弱火に移った枠に「強火」と表示しない。
            bool show = phase is PracticePhase.Dialogue or PracticePhase.Action &&
                (n is 7 or 9 || n == 8 && (lesson.LiveCoaching || phase == PracticePhase.Action) ||
                 n == 13 && (phase == PracticePhase.Action || lesson.Page > 0));
            var band = hud.TargetBand;
            bandGuide.gameObject.SetActive(show && band.gameObject.activeInHierarchy);
            if (!bandGuide.gameObject.activeSelf) return;
            Vector2 lower = root.InverseTransformPoint(band.TransformPoint(band.rect.min));
            Vector2 upper = root.InverseTransformPoint(band.TransformPoint(band.rect.max));
            var point = (upper + lower) * .5f;
            if (n <= 8) strongPoint = point;
            bool moving = n == 9 && phase == PracticePhase.Dialogue && lesson.Page == 0;
            float t = moving ? Mathf.SmoothStep(0, 1, lesson.Clock / 45f) : 1;
            bandGuide.anchoredPosition = Vector2.Lerp(strongPoint, point, t);
            float pulse = Mathf.Cos((phase == PracticePhase.Action ? lesson.TotalTicks : lesson.Clock) * .14f);
            bandFrame.sizeDelta = upper - lower + Vector2.one * (43 + 6*pulse);
            bandTag.anchoredPosition = new Vector2(bandFrame.sizeDelta.x/2 + 237 + 10*pulse, 0);
            targetLabel.text = lesson.Line(n <= 8 ? "high_label" : "low_label");
        }

        Vector2 At(Vec2 v)
        {
            var world = projection.ToWorld(new Vector2(v.X, v.Z));
            return root.InverseTransformPoint(world);
        }

        Vector2 Center(RectTransform r) => root.InverseTransformPoint(r.TransformPoint(r.rect.center));

        Vector4 Focus(string key, WorldState w)
        {
            Vector4 Circle(Vector2 v, float r) => new Vector4(v.x, v.y, r, 0);
            switch (key)
            {
                case "pot": return Circle(At(w.Pot.Position) + Vector2.up * 75, 289);
                case "fire": return Circle(At(w.Fire.Position) + Vector2.up * 90, 232);
                case "recipe": return Circle(Center(card), 535);
                case "pickup": return Circle(At(new Vec2(0,3)) + Vector2.up * 82, 244);
                case "delivery": return Circle(At(new Vec2(12,1)) + Vector2.up * 88, 253);
                case "thermometer": return Circle(bandGuide.anchoredPosition, 360);
                case "power": return Circle(Center((RectTransform)root.parent.Find("PowerGauge")), 361);
                case "hazard" when w.Hazards.Count != 0:
                    return Circle(At(w.Hazards[0].Position), lesson.Number == 11 ? 755 : lesson.Number == 12 ? 452 : 264);
                default: return new Vector4(0,0,-5000,0);
            }
        }

        public void LateTick()
        {
            if (lesson == null) return;
            var w = output.World.CurrentValue;
            bool paused = w.Status != GameStatus.Running;
            root.gameObject.SetActive(!paused);
            if (paused) return;
            hud.HideDishRemaining();
            var phase = lesson.Phase;
            bool dialogue = phase == PracticePhase.Dialogue;
            bool praise = phase == PracticePhase.Praise;
            bool failed = phase == PracticePhase.Retry;
            bool finished = phase == PracticePhase.Finished;
            int n = lesson.Number;
            hasShownDialogue = dialogue;
            if (dialogue)
            {
                shownStep = n;
                shownPage = lesson.Page;
            }
            ShowCookingGuides(n, phase);
            panel.gameObject.SetActive(!praise);
            next.gameObject.SetActive(dialogue);
            good.gameObject.SetActive(praise);
            retry.gameObject.SetActive(failed);
            choices.gameObject.SetActive(finished);
            string label = lesson.LiveCoaching ? "調理中" : dialogue ? "説明" : failed ? "もう一度" : finished ? "完成" : "操作";
            string shortcut = dialogue ? "Enter    次へ" : "Esc";
            progress.text = $"練習    {n:00} / 15      {label}      {shortcut}";
            caption.text = lesson.Caption(w);
            caption.maxVisibleCharacters = lesson.Visible;
            var size = root.rect.size;
            panel.anchoredPosition = new Vector2(Mathf.Max(0, 1840-size.x/2), -217);
            if (praise)
            {
                var v = At(lesson.Impact);
                v.y += v.y > size.y/2-780 ? -302 : 321;
                good.anchoredPosition = new Vector2(Mathf.Clamp(v.x, -size.x/2+212,size.x/2-212),
                    Mathf.Clamp(v.y,-size.y/2+205,size.y/2-205));
                good.localScale = Vector3.one * Mathf.Min(1f, (lesson.Clock+1)/6f, (lesson.GoodTicks-lesson.Clock)/8f);
            }
            if (failed)
            {
                var hazard = n == 10 ? "bug" : n == 11 ? "ice" : "oil";
                retry.GetChild(0).GetComponent<RawImage>().texture = Resources.Load<Texture2D>("art/hazard/hazard_"+hazard);
                example.texture = Resources.Load<Texture2D>(n == 10 ? "art/dish/dish_hamburg_cooking" : "art/kitchen/kitchen_fire_3");
                example.color = n == 11 ? new Color(.25f,.7f,1) : Color.white;
            }
            bool ring = lesson.LiveCoaching || phase == PracticePhase.Action && lesson.Assistance > 0;
            bool dim = dialogue && !lesson.LiveCoaching;
            curtain.enabled = dim && n != 15 || ring;
            if (!curtain.enabled) return;
            var targets = lesson.Step.Focus;
            for (int i = 0; i < 3; i++)
            {
                string key = i < targets.Length ? targets[i] : "";
                if (lesson.Previewing) key = i == 0 ? "hazard" : "";
                else if (dialogue && (n == 10 || n == 13 && lesson.Page == 0))
                    key = i == 0 ? "recipe" : "";
                else if (dialogue && n == 9 && lesson.Page == 0)
                    key = i == 0 ? "thermometer" : "";
                else if (lesson.LiveCoaching) key = i == 0 ? "thermometer" : "";
                circles[i] = Focus(key,w);
            }
            mask.SetVectorArray("_Circles", circles);
            float a = ring ? (lesson.Assistance == 3 ? .72f + .28f*Mathf.Cos(lesson.TotalTicks*.1f) : 1)
                : Mathf.Clamp01((lesson.Clock+1)/10f);
            mask.SetVector("_Size", new Vector4(size.x,size.y,dim ? 1 : 0,a));
        }

        public void Dispose()
        {
            if (root != null) Object.Destroy(root.gameObject);
            if (mask != null) Object.Destroy(mask);
            if (rounded != null) Object.Destroy(rounded);
            if (shape != null) Object.Destroy(shape);
        }
    }
}
