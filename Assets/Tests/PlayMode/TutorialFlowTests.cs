using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Start;
using NUnit.Framework;
using R3;
using Hackathon26Win07.Infrastructure;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class TutorialFlowTests
    {
        [UnityTearDown]
        public IEnumerator CloseScenes() => GameSceneSteps.CloseScenes();
        static void Shot(string name)
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-practiceShots") >= 0)
            {
                string file = System.IO.Path.GetFullPath("v5-" + name + ".png");
                if (System.IO.File.Exists(file)) return;
                Canvas.ForceUpdateCanvases();
                var cam = Camera.main;
                var rt = RenderTexture.GetTemporary(Screen.width * 2, Screen.height * 2, 24);
                var old = cam.targetTexture;
                var active = RenderTexture.active;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                try
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                    tex.Apply();
                    System.IO.File.WriteAllBytes(file,tex.EncodeToPNG());
                }
                finally
                {
                    cam.targetTexture = old;
                    RenderTexture.active = active;
                    RenderTexture.ReleaseTemporary(rt);
                    Object.Destroy(tex);
                }
            }
        }

        static Vector2F Go(Vec2 at, float x, float z)
        {
            float Sign(float d) => Mathf.Abs(d) < .11f ? 0 : Mathf.Sign(d);
            return new Vector2F(Sign(x-at.X), Sign(z-at.Z));
        }

        static void Click(string name)
        {
            var target = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b => b.name == name);
            Assert.That(target.IsInteractable(), Is.True);
            target.onClick.Invoke();
        }

        static IEnumerator WaitFor(string scene)
        {
            yield return GameSceneSteps.WaitUntil(() =>
            {
                if (SceneManager.GetActiveScene().name != scene) return false;
                if (scene == "Start")
                {
                    var s = Object.FindFirstObjectByType<StartLifetimeScope>();
                    return s != null && s.Container != null && Object.FindFirstObjectByType<StartView>() != null;
                }
                if (scene == "Game")
                {
                    var g = Object.FindFirstObjectByType<GameLifetimeScope>();
                    return g != null && g.Container != null;
                }
                return true;
            }, $"{scene} シーンの初期化が完了しませんでした。");
            yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator PlayBothRoles()
        {
            int previous = Time.captureFramerate;
            Time.captureFramerate = 60;
            try
            {
                yield return SceneManager.LoadSceneAsync("Start");
                yield return WaitFor("Start");
                yield return StartSceneTests.WaitForTitleButtons();
                Canvas.ForceUpdateCanvases();
                var view = Object.FindFirstObjectByType<StartView>();
                var buttons = view.GetComponentsInChildren<Button>();
                RectTransform Item(string key) => (RectTransform)buttons.Single(b => b.name == key).transform;
                Assert.That(Item("Practice").GetComponentInChildren<TMPro.TMP_Text>().text, Is.EqualTo("ちゅーとりある"));
                Assert.That(Item("HowToPlay").GetComponentInChildren<TMPro.TMP_Text>().text, Is.EqualTo("操作方法"));
                // 3段配置: 上段「ちゅーとりある」、中段左「設定」・右「操作方法」、下段「開始」。
                Assert.That(Item("Practice").position.y, Is.GreaterThan(Item("Settings").position.y));
                Assert.That(Item("HowToPlay").position.y, Is.EqualTo(Item("Settings").position.y).Within(.05f));
                Assert.That(Item("HowToPlay").position.x, Is.GreaterThan(Item("Settings").position.x));
                Assert.That(Item("Play").position.y, Is.LessThan(Item("Settings").position.y));
                foreach (string key in new [] { "Practice", "Settings", "HowToPlay", "Play" })
                {
                    var item = Item(key);
                    var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                    {
                        position = RectTransformUtility.WorldToScreenPoint(Camera.main, item.TransformPoint(item.rect.center))
                    };
                    var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                    UnityEngine.EventSystems.EventSystem.current.RaycastAll(pointer, hits);
                    Assert.That(hits.Count, Is.GreaterThan(0), key);
                    Assert.That(hits[0].gameObject.GetComponentInParent<Button>().transform, Is.EqualTo(item), key);
                }
                Shot("title");
                yield return null;
                Click("Practice");
                yield return WaitFor("Game");
                var scope = Object.FindFirstObjectByType<GameLifetimeScope>();
                var driver = scope.Container.Resolve<FixedTickDriver>();
                var sim = scope.Container.Resolve<GameSimulation>();
                Assert.That(sim.Lesson, Is.Not.Null);
                Assert.That(Object.FindFirstObjectByType<InputHintView>(), Is.Null, "練習の説明に営業の操作案内を重ねない");
                driver.Request(ControlRequest.Pause);
                yield return null;
                yield return null;
                var stopped = sim.Lesson.Clock;
                yield return null;
                Assert.That(sim.Lesson.Clock, Is.EqualTo(stopped));
                var menu = Object.FindFirstObjectByType<PauseMenuView>();
                Assert.That(menu.IsVisible && menu.ResumeButton.IsInteractable(), Is.True);
                Shot("pause");
                menu.ResumeButton.onClick.Invoke();
                yield return null;
                yield return null;
                Assert.That(sim.Current.Status, Is.EqualTo(GameStatus.Running));
                driver.Request(ControlRequest.Pause);
                yield return null;
                yield return null;
                Assert.That(menu.IsVisible && menu.ExitButton.IsInteractable(), Is.True);
                menu.ExitButton.onClick.Invoke();
                yield return WaitFor("Start");
                yield return StartSceneTests.WaitForTitleButtons();
                Click("Practice");
                yield return WaitFor("Game");
                scope = Object.FindFirstObjectByType<GameLifetimeScope>();
                sim = scope.Container.Resolve<GameSimulation>();
                driver = scope.Container.Resolve<FixedTickDriver>();
                var lesson = sim.Lesson;
                var output = scope.Container.Resolve<IGameOutput>();
                var practice = (IPracticeOutput)output;
                var store = (IsolateRootStorage.InMemoryStorage)scope.Container.Resolve<IHighScoreStore>();
                int saves = store.ScoreSaves;
                int deliveries = 0;
                using var subscription = output.Events.Subscribe(item =>
                {
                    if (item is DeliverySucceeded) deliveries++;
                });
                Assert.That(lesson.Number, Is.EqualTo(1));
                Assert.That(Object.FindFirstObjectByType<InputHintView>(), Is.Null, "練習に入り直しても営業の案内を出さない");
                var writer = scope.Container.Resolve<IInputSessionWriter>();
                var previews = new Dictionary<int, HazardState>();
                var started = new HashSet<int>();
                float high = 0;
                var success = new HashSet<int>();
                var retries = new HashSet<int>();
                var seen = new HashSet<string>();
                var hud = Object.FindFirstObjectByType<HudView>();
                Assert.That(hud.Card.transform.parent.Find("CustomerPanel").gameObject.activeInHierarchy, Is.False);
                Assert.That(hud.CustomerFrameImage.gameObject.activeInHierarchy, Is.False);
                Assert.That(hud.DishTimer.activeInHierarchy, Is.False);
                var effects = scope.Container.Resolve<IEffectHandler>();
                var deliveryPorts = new List<int?>();
                using var landings = effects.Effects.Subscribe(request =>
                {
                    if (request.Kind == EffectKind.DeliverySucceeded) deliveryPorts.Add(request.PortIndex);
                });
                bool sawPause = false, sawResume = false;
                for (int frame=0; frame<7800 && lesson.Phase != PracticePhase.Finished; frame++)
                {
                    int n = lesson.Number;
                    var state = sim.Current;
                    if (lesson.CookingPaused || (n == 9 && lesson.Phase == PracticePhase.Praise))
                    {
                        Assert.That(state.Order.Heating, Is.False);
                        Assert.That(hud.Heating, Is.False);
                        Assert.That(effects.CookingLoop.CurrentValue, Is.False);
                        if (n == 10 && lesson.Phase == PracticePhase.Dialogue && lesson.Page == 0)
                            sawPause = true;
                    }
                    if (n == 13 && lesson.Phase == PracticePhase.Action && state.Order.Progress > .75f)
                    {
                        Assert.That(state.Order.Heating, Is.True);
                        Assert.That(hud.Heating, Is.True);
                        Assert.That(effects.CookingLoop.CurrentValue, Is.True);
                        sawResume = true;
                    }
                    var pot = state.Pot.Position;
                    var fire = state.Fire.Position;
                    string tag = n + "-" + lesson.Phase;
                    if (seen.Add(tag)) Debug.Log("TutorialTrace " + tag + " " + state.Order.Progress);
                    if (lesson.Phase == PracticePhase.Dialogue && n == 9 && lesson.Page == 0 && lesson.Clock >= 20)
                        Shot("band-moving");
                    if (lesson.Previewing)
                    {
                        Assert.That(state.Hazards.Count, Is.EqualTo(1));
                        var single = state.Hazards[0];
                        if (previews.TryGetValue(n, out var before))
                            Assert.That(single, Is.EqualTo(before));
                        else previews.Add(n, single);
                        Assert.That(lesson.ActionTicks, Is.Zero);
                        Assert.That(lesson.TotalTicks, Is.Zero);
                    }
                    if (n >= 10 && n <= 13 && lesson.CookingPaused)
                    {
                        Assert.That(state.Order.Progress, Is.EqualTo(.75f).Within(.001));
                        if (lesson.Clock >= 10 || lesson.ActionTicks >= 10)
                            Assert.That(hud.Card.transform.parent.Find("Practice/CookingPaused").gameObject.activeInHierarchy, Is.True);
                    }
                    if (lesson.Phase == PracticePhase.Dialogue && lesson.Clock >= 78)
                    {
                        if (n >= 5 && n <= 13) Shot(tag + "-" + lesson.Page);
                        if (n == 7 || n == 9 || n == 13 && lesson.Page > 0)
                        {
                            var guide = (RectTransform)hud.Card.transform.parent.Find("Practice/BandGuide");
                            Assert.That(guide.gameObject.activeInHierarchy, Is.True);
                            float current = guide.anchoredPosition.y;
                            if (n == 7) high = current;
                            else Assert.That(current, Is.LessThan(high - 10));
                        }
                        practice.RequestNext();
                    }
                    if (lesson.Phase == PracticePhase.Praise && success.Add(n))
                    {
                        if (n == 9) Assert.That(state.Order.Progress, Is.EqualTo(.75f).Within(.001));
                        if (n == 13) Assert.That(state.Order.Progress, Is.EqualTo(1));
                    }
                    if (lesson.Phase == PracticePhase.Praise && lesson.Clock >= 20 && (n==6 || n==10)) Shot(tag);
                    if (lesson.Phase == PracticePhase.Retry && retries.Add(n)) Shot(tag);
                    var p = default(Vector2F);
                    var f = default(Vector2F);
                    float? power = null;
                    if (lesson.Phase == PracticePhase.Action)
                    {
                        if (n >= 10 && n <= 12 && started.Add(n))
                        {
                            var hazard = state.Hazards.Single();
                            Assert.That(hazard.Id, Is.EqualTo(previews[n].Id));
                            Assert.That(hazard.RemainingTicks, Is.EqualTo(previews[n].RemainingTicks - lesson.ActionTicks));
                        }
                        Assert.That(hud.transform.Find("CustomerPanel").gameObject.activeInHierarchy, Is.False);
                        switch (n)
                        {
                            case 2: p = new Vector2F(-1,0); break;
                            case 3: f = new Vector2F(-1,0); break;
                            case 4: writer.AddPowerDelta(.05f); break;
                            case 6: p = Go(pot,.5f,3); if (pot.X < .7f) writer.PressInteract(); break;
                            case 8: case 9: case 13:
                                f = Go(fire,pot.X,pot.Z);
                                power = n == 8 ? .7f : .27f;
                                break;
                            case 10:
                                if (state.Hazards.Count == 1 && retries.Contains(10))
                                {
                                    var bug = state.Hazards[0].Position;
                                    f = Go(fire,bug.X,bug.Z);
                                    power = 1;
                                }
                                break;
                            case 11: case 12:
                                if (lesson.ActionTicks >= 35) Shot(tag);
                                if (!retries.Contains(n)) break;
                                p = Go(pot,10,3);
                                f = Go(fire,n == 11 ? 9 : 2,3);
                                break;
                            case 14: p = Go(pot,11.5f,1); if (pot.X>11.3f) writer.PressInteract(); break;
                        }
                        if (n >= 10 && n <= 12) Assert.That(state.Order.Progress, Is.EqualTo(.75f).Within(.001));
                    }
                    writer.SetPotMove(p);
                    writer.SetFireMove(f);
                    writer.SetPowerTarget(power);
                    driver.Advance(1d/60);
                    yield return null;
                }
                Assert.That(lesson.Phase, Is.EqualTo(PracticePhase.Finished), lesson.Number.ToString());
                Assert.That(sawPause, Is.True, "S10 first explanation");
                Assert.That(sawResume, Is.True, "S13 cooking resumed");
                Assert.That(previews.Count, Is.EqualTo(3));
                Assert.That(started.Count, Is.EqualTo(3));
                Assert.That(success.Count, Is.EqualTo(11));
                Assert.That(retries.Count, Is.EqualTo(3));
                Assert.That(deliveries, Is.EqualTo(1));
                Assert.That(deliveryPorts, Is.EqualTo(new int?[] { 5 }), "Use the port held before S14 clears the order");
                Assert.That(store.ScoreSaves, Is.EqualTo(saves));
                Assert.That(sim.Current.Statistics.Score, Is.Zero);
                Assert.That(sim.Current.Order.DishId, Is.Null);
                yield return null;
                Shot("complete");
                yield return null;
                Click("play");
                for (int i=0; i<900 && scope != null; i++) yield return null;
                yield return WaitFor("Game");
                var business = Object.FindFirstObjectByType<GameLifetimeScope>().Container;
                var game = business.Resolve<GameSimulation>();
                Assert.That(game.Lesson, Is.Null);
                Assert.That(game.Current.OpeningTicks, Is.GreaterThan(0));
                Assert.That(business.Resolve<IInputActivityReader>(), Is.Not.Null);
                Assert.That(Object.FindFirstObjectByType<InputHintView>(), Is.Null, "本番の開店合図中");
                GameSceneSteps.OpenShop(business);
                var hints = Object.FindObjectsByType<InputHintView>(FindObjectsSortMode.None);
                Assert.That(hints.Length, Is.EqualTo(1), "開店後に通常の操作案内を1組だけ表示");
                Assert.That(hints[0].Pot.gameObject.activeInHierarchy, Is.True);
                Assert.That(hints[0].Fire.gameObject.activeInHierarchy, Is.True);
                Debug.Log("TutorialTrace PASS 11 successes + 3 retries + pause/exit + fresh business");
            }
            finally { Time.captureFramerate = previous; }
        }
    }
}
