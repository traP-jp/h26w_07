using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W30-04・W30-07。本番の Game.unity で、虫の焼却と氷の効果が Core から演出・炎・HUD までつながること。
    // 事象・演出の要求・World は注入せず、ルールと入力だけで起こす。
    // 営業が始まった後は yield しない。フレームが進むと実 Driver も進み、演出も消える。
    public sealed class HazardPathTests
    {
        const string BurnEffect = "Effect.BugBurned";

        // 待ちの中で失敗しても、登録・購読・シーン・時間設定を後のテストに残さない
        CompositeDisposable _disposables;
        float _timeScale;
        IObjectResolver _game;
        GamePlayer _player;
        GameRules _rules;
        SoundProbe _sound;
        List<BugBurned> _burned;
        List<IceHit> _iceHits;
        List<EffectRequest> _requests; // 焼却の演出の要求だけ

        [SetUp]
        public void SetUp()
        {
            _disposables = new CompositeDisposable();
            _timeScale = Time.timeScale;
            // 演出は拡大縮小される時間で消える。前のテストの値に左右されないよう、開始時の値をそろえる
            Time.timeScale = 1f;
            _sound = new SoundProbe();
            _burned = new List<BugBurned>();
            _iceHits = new List<IceHit>();
            _requests = new List<EffectRequest>();
        }

        [TearDown]
        public void TearDown()
        {
            _disposables.Dispose();
            Time.timeScale = _timeScale;
        }

        [UnityTearDown]
        public IEnumerator CloseScenes() => GameSceneSteps.CloseScenes();

        int MaxStage => _rules.FlameStages.Count - 1;
        long PlayedTicks => _player.World.Statistics.PlayedTicks;

        [UnityTest]
        public IEnumerator W30_04_最大段階の炎に触れた虫だけがCoreから演出まで一度だけ焼ける()
        {
            yield return OpenGame(ice: false);
            float threshold = _rules.BugBurnThreshold;

            // 最大段階の直前。虫は炎に触れ続けているのに焼けない
            _player.PickUp();
            _player.SetPower(threshold - 0.001f);
            _player.ChaseBugs(IsTouchingBug, 3000, "火が虫に届きません。");
            var bug = _player.Find(HazardKinds.Bug).Value;
            for (int i = 0; i < 10; i++)
            {
                _player.Tick();
                AssertTouching(bug.Id);
                Assert.That(_player.World.Hazards.Count(h => h.Kind == HazardKinds.Bug), Is.EqualTo(1));
                Assert.That(_player.World.Fire.FlameStage, Is.EqualTo(MaxStage - 1));
                AssertBurnCount(0);
                AssertFire(weakened: false);
            }

            // 同じ虫に触れたまま、しきい値ちょうどにした Tick に一度だけ焼ける
            bug = _player.Find(HazardKinds.Bug).Value;
            _player.SetPower(threshold);
            _player.Tick();
            AssertBurnCount(1);
            var burn = _burned.Single();
            Assert.That(burn.BugId, Is.EqualTo(bug.Id));
            Assert.That(burn.LogicalPosition, Is.EqualTo(bug.Position));
            Assert.That(burn.Tick, Is.EqualTo(PlayedTicks));
            AssertRequestMatches(burn);
            var view = BurnViews().Single();
            var expected = new StageProjection(_game.Resolve<PresentationCatalog>().Stage)
                .ToWorld(new Vector2(bug.Position.X, bug.Position.Z));
            Assert.That(Vector2.Distance(view.transform.position, expected), Is.LessThan(0.0001f));
            Assert.That(_player.World.Hazards.Any(h => h.Id == bug.Id), Is.False);
            Assert.That(_game.Resolve<BoardPresenter>().TryGetView("hazard." + bug.Id, out _), Is.False);
            Assert.That(_player.World.Fire.FlameStage, Is.EqualTo(MaxStage));
            AssertFire(weakened: false);

            for (int i = 0; i < 2; i++)
            {
                _player.Tick();
                AssertBurnCount(1);
                Assert.That(BurnViews().Single(), Is.SameAs(view));
            }

            // 再購読しても、過去の焼却は再生しない
            int replayed = 0;
            _game.Resolve<IGameOutput>().Events.Subscribe(_ => replayed++).AddTo(_disposables);
            _game.Resolve<IEffectHandler>().Effects.Subscribe(_ => replayed++).AddTo(_disposables);
            Assert.That(replayed, Is.Zero, "再購読で過去の事象か要求が届きました。");
            using (var second = new EffectPresenter(_game.Resolve<IEffectHandler>(), _game.Resolve<IGameStatusReader>(),
                _game.Resolve<IBoardHandler>(), new EffectView(_game.Resolve<BoardView>(),
                    _game.Resolve<PresentationCatalog>(), _game.Resolve<ISpriteResolver>()), _sound))
            {
                second.Initialize();
                AssertBurnCount(1);
                _player.Tick();
                AssertBurnCount(1);
            }

            // 破棄した Presenter の購読が残っていれば、次の虫の焼却が二重に再生される
            _player.ChaseBugs(() => _burned.Count > 1, 3000, "次の虫が焼けません。");
            AssertBurnCount(2);
        }

        [UnityTest]
        public IEnumerator W30_07_氷で弱まった炎では虫が焼けず効果が終わると別の虫が焼ける()
        {
            yield return OpenGame(ice: true);
            var ice = _rules.Difficulty.Ice;
            Assert.That(ice.PowerMultiplier, Is.LessThan(_rules.BugBurnThreshold), "前提：弱体で最大段階を下回る");

            // 設定火力は最後まで最大のまま変えない
            _player.PickUp();
            _player.SetPower(1f);
            var warning = WaitForIceWarning();
            // 鍋は氷にも火の熱にも届かない端へ離す。温度が変われば、鍋まで冷えたとわかる
            _player.MovePot(FarEdgeX(warning.Position), _player.World.Pot.Position.Z);
            _player.MoveFire(warning.Position.X, warning.Position.Z);
            WaitUntilJustBeforeImpact();
            Assert.That(_player.World.Fire.FlameStage, Is.EqualTo(MaxStage));
            AssertFire(weakened: false);
            float potTemperature = _player.World.Pot.Temperature;
            Assert.That(potTemperature, Is.EqualTo(_rules.AmbientTemperature).Within(0.01f), "前提：鍋に火の熱が届いていない");
            _player.Tick();
            var hit = _iceHits.Single();
            Assert.That(hit.HitFire, Is.True);
            Assert.That(hit.HitPot, Is.False);
            AssertIceImpact();
            Assert.That(_player.World.Pot.Temperature, Is.EqualTo(potTemperature).Within(0.01f), "火だけに当たったときの鍋の温度");
            Assert.That(hit.Tick, Is.EqualTo(PlayedTicks));
            Assert.That(_player.World.Fire.Power, Is.EqualTo(1f));
            Assert.That(_player.World.Fire.EffectivePower, Is.EqualTo(ice.PowerMultiplier));
            AssertFire(weakened: true);

            // 弱体中は、虫が炎に触れ続けても焼けない
            // 誤って焼けると虫はその Tick に消える。追い続けず、焼却として落とす
            _player.ChaseBugs(() => IsTouchingBug() || _burned.Any(e => e.Tick >= hit.Tick),
                (int)ice.FireTicks - 60, "弱体中に火が虫に届きません。");
            AssertNoBurnSinceHit();
            int weakBug = _player.Find(HazardKinds.Bug).Value.Id;
            for (int i = 0; i < 30; i++)
            {
                _player.Tick();
                AssertTouching(weakBug);
                Assert.That(_player.World.Fire.Chilled, Is.True);
                Assert.That(_player.World.Fire.FlameStage, Is.LessThan(MaxStage));
                AssertFire(weakened: true);
                AssertNoBurnSinceHit();
            }

            // 効果の長さには命中した Tick を含む
            long recovery = hit.Tick + ice.FireTicks;
            _player.Advance(() => PlayedTicks >= recovery - 1, (int)ice.FireTicks, "弱体の最後の Tick まで進みません。");
            AssertFire(weakened: true);
            AssertNoBurnSinceHit();
            _player.Tick();
            AssertFire(weakened: false);
            Assert.That(_player.World.Fire.FlameStage, Is.EqualTo(MaxStage));
            Assert.That(_player.World.Fire.Power, Is.EqualTo(1f));

            bool IsAnotherBug(BugBurned e) => e.BugId != weakBug && e.Tick >= recovery;
            _player.ChaseBugs(() => _burned.Any(IsAnotherBug), 3000, "弱体が終わっても別の虫が焼けません。");
            AssertRequestMatches(_burned.First(IsAnotherBug));

            void AssertNoBurnSinceHit()
            {
                Assert.That(_burned.Count(e => e.Tick >= hit.Tick), Is.Zero, "弱体中に焼けた虫");
                Assert.That(_requests.Count(r => r.Tick >= hit.Tick), Is.Zero, "弱体中の焼却の要求");
            }
        }

        [UnityTest]
        public IEnumerator W30_07_鍋だけが冷えると温度だけが下がり同じ火力で虫が焼ける()
        {
            yield return OpenGame(ice: true);
            var ice = _rules.Difficulty.Ice;
            _player.PickUp();
            _player.SetPower(1f);
            var warning = WaitForIceWarning();
            _player.MovePot(warning.Position.X, warning.Position.Z);
            _player.MoveFire(FireXClearOfIce(warning.Position), warning.Position.Z);
            WaitUntilJustBeforeImpact();
            Assert.That(IceOverlapsFire(warning.Position, _player.World.Fire.Position), Is.False,
                "前提：火が氷の落下地点に重なっていない");

            var before = _player.World;
            _player.Tick();
            var after = _player.World;
            var hit = _iceHits.Single();
            Assert.That(hit.HitPot, Is.True);
            Assert.That(hit.HitFire, Is.False);
            AssertIceImpact();
            Assert.That(after.Pot.Position, Is.EqualTo(before.Pot.Position));
            Assert.That(after.Fire.Position, Is.EqualTo(before.Fire.Position));
            Assert.That(after.Pot.Temperature, Is.EqualTo(before.Pot.Temperature - ice.Cooling).Within(0.01f));
            Assert.That(after.Fire.Power, Is.EqualTo(before.Fire.Power));
            Assert.That(after.Fire.EffectivePower, Is.EqualTo(before.Fire.EffectivePower));
            Assert.That(after.Fire.FlameStage, Is.EqualTo(before.Fire.FlameStage));
            AssertFire(weakened: false);
            var scale = _game.Resolve<PresentationCatalog>().Rules;
            Assert.That(_game.Resolve<HudView>().TemperatureMarker.anchorMin.y, Is.EqualTo(Mathf.InverseLerp(
                scale.ThermometerMinTemp, scale.ThermometerMaxTemp, after.Pot.Temperature)).Within(0.0001f));

            // 鍋が冷えている間も、最大段階の炎は虫を焼く
            _player.ChaseBugs(() => _burned.Any(e => e.Tick > hit.Tick), (int)ice.PotTicks - 60, "鍋の冷却中に虫が焼けません。");
            var burn = _burned.First(e => e.Tick > hit.Tick);
            long recovery = hit.Tick + ice.PotTicks;
            Assert.That(burn.Tick, Is.LessThan(recovery));
            AssertFire(weakened: false);
            Assert.That(_player.World.Fire.FlameStage, Is.EqualTo(MaxStage));
            AssertRequestMatches(burn);

            // 虫を焼いた時点で冷却が続いていたことを、終わる Tick に温度が戻ることで確かめる
            _player.Advance(() => PlayedTicks >= recovery - 1, (int)ice.PotTicks, "冷却の最後の Tick まで進みません。");
            AssertFire(weakened: false);
            float cooled = _player.World.Pot.Temperature;
            _player.Tick();
            Assert.That(_player.World.Pot.Temperature, Is.EqualTo(cooled + ice.Cooling).Within(0.01f));
        }

        IEnumerator OpenGame(bool ice)
        {
            var content = HazardContent(ice);
            _rules = content.GetRules();
            _disposables.Add(LifetimeScope.Enqueue(builder =>
            {
                if (!builder.Exists(typeof(GameSimulation), false)) return;
                builder.RegisterInstance<IGameRulesProvider>(content);
                builder.RegisterInstance(content.Catalog);
                builder.RegisterInstance<IAudioPlayer>(_sound);
            }));
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return GameSceneSteps.WaitForGame();
            _game = Object.FindFirstObjectByType<GameLifetimeScope>().Container;
            _player = new GamePlayer(_game);
            _game.Resolve<IGameOutput>().Events.Subscribe(e =>
            {
                if (e is BugBurned burned) _burned.Add(burned);
                if (e is IceHit hit) _iceHits.Add(hit);
            }).AddTo(_disposables);
            _game.Resolve<IEffectHandler>().Effects.Where(r => r.Kind == EffectKind.BugBurned)
                .Subscribe(_requests.Add).AddTo(_disposables);
        }

        // 動かない虫を10秒ごとに必ず1匹出す。氷は受け取りの直後に1回だけ予告する。
        // 料理の時間は営業と同じ長さにして、途中で完成も失敗もしないようにする。
        static GameContent HazardContent(bool ice)
        {
            var data = GameSceneSteps.SampleData();
            // 見本には氷で弱った炎の絵が無いので、本番と同じ画像名を足す（W66）
            for (int stage = 0; stage < 4; stage++)
                data.Visuals.Kitchen[$"fire.{stage}.ice"] = new SlotData
                {
                    Image = $"kitchen/kitchen_fire_{stage}_ice.png", Scale = 1, Pivot = new[] { 0.5f, 0.12f }
                };
            var core = data.Balance.Core;
            core.Session.DurationSec = 600;
            core.Movement.FireSpeed = 6;
            core.Dishes[0].TimeLimitSec = 600;
            core.Dishes[0].Steps[0].RequiredSec = 600;
            core.Burn.LimitSec = 600;
            core.Bug.SpawnIntervalSec = 10;
            core.Bug.LifetimeSec = 9;
            core.Bug.Speed = 0;
            core.Difficulty = new DifficultyData
            {
                Dishes = new OrdinalMap<DishWeightData> { [core.Dishes[0].Id] = new DishWeightData { Early = 1, Late = 1 } },
                TimeWeightPct = 100,
                QualityWeightPct = 0,
                FailureThreshold = 100,
                FailurePenaltyPct = 0,
                EarlyBugChancePct = 100,
                LateBugChancePct = 100,
                EarlyFallChancePct = ice ? 100 : 0,
                LateFallChancePct = ice ? 100 : 0,
                OilChancePct = 0,
                BugTrackingPct = 0,
                FallIntervalSec = 600,
                WarningSec = 8,
                ArrivalSec = 0.5m,
                // 火の弱体と鍋の冷却の長さを変え、取り違えを見つけられるようにする
                Ice = new IceData { PowerMultiplierPct = 50, FireSec = 30, Cooling = 30, PotSec = 40 }
            };
            return new GameContent(data, "normal");
        }

        HazardState WaitForIceWarning()
        {
            _player.Advance(() => _player.Find(HazardKinds.Ice).HasValue, 3, "氷の予告が出ません。");
            return _player.Find(HazardKinds.Ice).Value;
        }

        void WaitUntilJustBeforeImpact() =>
            _player.Advance(() => _player.Find(HazardKinds.Ice) is HazardState ice && ice.RemainingTicks <= 1,
                (int)_rules.Difficulty.WarningTicks, "氷が落ちる直前まで進みません。");

        // 氷には当たらず、鍋を温められるよう近くに置く火の X。広い側へ、重ならなくなるまで離す。
        // 形の大きさは #76 で調整するので、距離は当たり判定から求める
        float FireXClearOfIce(Vec2 ice)
        {
            const float step = 0.1f;
            const float margin = 0.5f; // 火が目標の手前で止まっても重ならないための余裕
            float edge = FarEdgeX(ice);
            float side = Mathf.Sign(edge - ice.X);
            float limit = Mathf.Abs(edge - ice.X);
            float distance = 0f;
            while (IceOverlapsFire(ice, new Vec2(ice.X + side * distance, ice.Z)))
            {
                distance += step;
                // 上限がないと、離しても重なり続けるときに理由が出ないまま止まる
                if (distance > limit) Assert.Fail("移動可能範囲の端まで離しても、火が氷の当たり判定に重なります。");
            }
            return ice.X + side * (distance + margin);
        }

        // 移動可能範囲の左右の端のうち、氷から遠いほうの X
        float FarEdgeX(Vec2 ice)
        {
            var area = _game.Resolve<LayoutRule>().MovableArea;
            float left = area.Min(v => v.X);
            float right = area.Max(v => v.X);
            return ice.X < (left + right) / 2f ? right : left;
        }

        bool IceOverlapsFire(Vec2 ice, Vec2 fire)
        {
            var shapes = _game.Resolve<HitShapeSet>();
            return HitShape.Overlaps(shapes.Ice, ice, shapes.Fire, fire);
        }

        // 虫が退場する前に確かめ終わるよう、残りが1秒を超える虫だけを選ぶ
        bool IsTouchingBug() => _player.Find(HazardKinds.Bug) is HazardState bug && _player.FireTouches(bug) &&
                                bug.RemainingTicks > GameRules.TicksPerSecond;

        // 触れていないために焼けなかった、という結果にしない
        void AssertTouching(int bugId)
        {
            var bug = _player.Find(HazardKinds.Bug);
            Assert.That(bug?.Id, Is.EqualTo(bugId));
            Assert.That(_player.FireTouches(bug.Value), Is.True, "虫が炎に触れていません。");
        }

        EntityView[] BurnViews() => _game.Resolve<BoardView>().GetComponentsInChildren<EntityView>()
            .Where(view => view.name == BurnEffect).ToArray();

        void AssertBurnCount(int expected)
        {
            Assert.That(_burned, Has.Count.EqualTo(expected), "焼却の事象");
            Assert.That(_requests, Has.Count.EqualTo(expected), "焼却の演出の要求");
            Assert.That(_sound.Played.Count(id => id == EffectSeIds.BugBurned), Is.EqualTo(expected), "焼却の音");
            Assert.That(BurnViews(), Has.Length.EqualTo(expected), "焼却の演出の View");
        }

        void AssertRequestMatches(BugBurned burn)
        {
            var requests = _requests.Where(r => r.TargetId == burn.BugId).ToArray();
            Assert.That(requests, Has.Length.EqualTo(1), $"虫 {burn.BugId} の焼却の要求");
            Assert.That(requests[0].Tick, Is.EqualTo(burn.Tick));
            Assert.That(requests[0].Position, Is.EqualTo(burn.LogicalPosition));
            Assert.That(requests[0].SeId, Is.EqualTo(EffectSeIds.BugBurned));
        }

        void AssertIceImpact()
        {
            Assert.That(_sound.Played.Count(id => id == AudioIds.IceHit), Is.EqualTo(1));
            Assert.That(_game.Resolve<BoardView>().GetComponentsInChildren<EntityView>()
                .Count(view => view.SlotId == GameSlotIds.Chill), Is.Zero,
                "青い炎の絵があるので、弱体の絵は炎にも命中地点にも出さない");
        }

        // 炎・HUD・公開状態が同じ段階と弱体を示していること。色と縮小率は BoardPresenterTests が確かめている
        void AssertFire(bool weakened)
        {
            var fire = _player.World.Fire;
            Assert.That(fire.Chilled, Is.EqualTo(weakened));
            var board = _game.Resolve<BoardPresenter>();
            Assert.That(board.TryGetView("fire", out var flame), Is.True);
            Assert.That(flame.SlotId, Is.EqualTo(weakened
                ? GameSlotIds.FireIce(fire.FlameStage)
                : GameSlotIds.Fire(fire.FlameStage)));
            Assert.That(board.TryGetView("fire.overlay", out _), Is.False, "青い炎の絵があるので、弱体の絵は重ねない");

            var hud = _game.Resolve<HudView>();
            Assert.That(hud.WeakenedMark.activeSelf, Is.EqualTo(weakened), "HUD の弱体の表示");
            Assert.That(hud.FlameStageText.text, Is.EqualTo(fire.FlameStage.ToString(CultureInfo.InvariantCulture)));
            var knob = hud.Knob;
            Assert.That(knob.GripAngle, Is.EqualTo(KnobView.AngleOf(fire.Power)).Within(0.01f), "握りは設定火力");
            Assert.That(knob.EffectivePower01, Is.EqualTo(fire.EffectivePower).Within(0.0001f));
            Assert.That(knob.FlameFill, Is.EqualTo(KnobView.FlameFillOf(fire.EffectivePower, fire.FlameStage)).Within(0.0001f), "炎は実効火力");
            Assert.That(knob.BurnMarkAngle, Is.EqualTo(KnobView.AngleOf(_rules.BugBurnThreshold)).Within(0.01f));
            Assert.That(knob.BurnMarkLit, Is.EqualTo(fire.FlameStage == MaxStage),
                "実効火力が焼却の目盛りに届くのは最大段階のときだけ");
        }

        // 鳴らす要求だけを記録する
        sealed class SoundProbe : IAudioPlayer
        {
            public readonly List<string> Played = new List<string>();
            public void PlaySe(string id) => Played.Add(id);
            public void StartLoopSe(string id) { }
            public void StopLoopSe(string id) { }
            public void PlayBgm(string id) { }
            public void StopBgm() { }
        }
    }
}
