using System;
using System.Collections.Generic;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using R3;
using UnityEngine;
using VContainer;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W14-03・04 の手動確認（BoardViewCheck.unity）。画面左上のボタンで公開状態を切り替えて流す。
    // 確かめること（presentation.md）:
    //   W14-03 鍋を四隅へ動かし、料理と鍋の位置・倍率・接地点がそろう。未納の画像はダミーで出て操作が続く
    //   W14-04 炎を4段階に切り替える。弱体中は弱体の絵・縮小・色の変化があり、解除で戻る。鍋だけの冷却では何も変わらない
    public sealed class BoardViewCheck : MonoBehaviour, IGameOutput
    {
        public const string DishId = "fried_rice";

        enum DishLook { None, Arrived, Cooking, Done, Overcooked, NearBurn }

        readonly ReactiveProperty<WorldState> _world = new ReactiveProperty<WorldState>();
        readonly ReactiveProperty<GameStatus> _status = new ReactiveProperty<GameStatus>(GameStatus.Running);
        readonly List<HazardState> _hazards = new List<HazardState>();

        StageVisualRule _stage;
        Vec2[] _potPlaces;
        int _potPlace;
        int _flameStage = 1;
        bool _chilled;
        bool _potCooled;
        DishLook _dish = DishLook.Cooking;
        int _nextHazardId = 1;
        float _warningTicks;

        public ReadOnlyReactiveProperty<WorldState> World => _world;
        public ReadOnlyReactiveProperty<GameStatus> Status => _status;
        public Observable<GameEvent> Events => Observable.Never<GameEvent>();

        // Scope の組み立て前に呼ぶ。盤面の Handler は組み立て時に最新の公開状態を読むので、先に1つ流しておく
        public void Setup(PresentationCatalog catalog)
        {
            _stage = catalog.Stage;
            var w = _stage.BoardWidth;
            var d = _stage.BoardDepth;
            // 動ける範囲の四隅と中央（Layout の範囲より少し内側）
            _potPlaces = new[]
            {
                new Vec2(w / 2f, d / 2f), new Vec2(1f, 0.5f), new Vec2(w - 1f, 0.5f), new Vec2(w - 1f, d - 0.5f), new Vec2(1f, d - 0.5f),
            };
            Publish();
        }

        // D09 2章の検証用の配置を、カタログの調理台の大きさに合わせる。左右に3口ずつ、前半が受け取り口
        public static LayoutRule Layout(StageVisualRule stage)
        {
            var w = stage.BoardWidth;
            var d = stage.BoardDepth;
            return new LayoutRule(
                new[] { new Vec2(0.5f, 0.25f), new Vec2(w - 0.5f, 0.25f), new Vec2(w - 0.5f, d - 0.25f), new Vec2(0.5f, d - 0.25f) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(w / 2f - 1f, d / 2f), [SpawnIds.Fire] = new Vec2(w / 2f + 1f, d / 2f) },
                new[]
                {
                    new Vec2(0f, d * 5f / 6f), new Vec2(0f, d / 2f), new Vec2(0f, d / 6f),
                    new Vec2(w, d * 5f / 6f), new Vec2(w, d / 2f), new Vec2(w, d / 6f),
                });
        }

        public static HitShapeSet Shapes()
        {
            return new HitShapeSet(
                HitShape.Ellipse(new Vec2(2.4f, 1f)),
                HitShape.Circle(0.6f),
                HitShape.Ellipse(new Vec2(0.6f, 0.4f)),
                HitShape.Circle(0.5f),
                HitShape.Circle(0.5f),
                HitShape.Circle(0.6f));
        }

        void Update()
        {
            if (_warningTicks <= 0f)
            {
                return;
            }
            // 予告の残りを実時間で減らし、落ちたら消す（落下の見た目だけを確かめる）
            _warningTicks -= Time.deltaTime * GameRules.TicksPerSecond;
            _hazards.RemoveAll(h => h.State == HazardStates.Warning);
            if (_warningTicks > 0f)
            {
                _hazards.Add(new HazardState(999, HazardKinds.Ice, new Vec2(_stage.BoardWidth / 2f, 1.5f),
                    HazardStates.Warning, (long)_warningTicks));
            }
            Publish();
        }

        void OnGUI()
        {
            if (_stage == null)
            {
                return;
            }
            GUILayout.BeginArea(new Rect(10, 10, 360, 600), GUI.skin.box);
            GUILayout.Label("W14-03 鍋の位置");
            if (GUILayout.Button($"鍋を次の位置へ（{_potPlace}: {_potPlaces[_potPlace].X:F1}, {_potPlaces[_potPlace].Z:F1}）"))
            {
                _potPlace = (_potPlace + 1) % _potPlaces.Length;
                Publish();
            }
            GUILayout.Label($"料理: {_dish}");
            GUILayout.BeginHorizontal();
            foreach (DishLook look in Enum.GetValues(typeof(DishLook)))
            {
                if (GUILayout.Button(look.ToString()))
                {
                    _dish = look;
                    Publish();
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Label("W14-04 炎");
            GUILayout.BeginHorizontal();
            for (var stage = 0; stage <= 3; stage++)
            {
                if (GUILayout.Button($"段階 {stage}"))
                {
                    _flameStage = stage;
                    Publish();
                }
            }
            GUILayout.EndHorizontal();
            var chilled = GUILayout.Toggle(_chilled, "火の弱体");
            var potCooled = GUILayout.Toggle(_potCooled, "鍋だけの冷却（炎は変わらないこと）");
            if (chilled != _chilled || potCooled != _potCooled)
            {
                _chilled = chilled;
                _potCooled = potCooled;
                Publish();
            }

            GUILayout.Label("妨害");
            if (GUILayout.Button("虫を足す"))
            {
                var id = _nextHazardId++;
                _hazards.Add(new HazardState(id, HazardKinds.Bug,
                    new Vec2(1f + id % 10, 0.5f + id % 5), HazardStates.Moving, 600));
                Publish();
            }
            if (GUILayout.Button("氷の予告（2秒後に落ちる）"))
            {
                _warningTicks = 2f * GameRules.TicksPerSecond;
            }
            if (GUILayout.Button("妨害を消す"))
            {
                _hazards.Clear();
                _warningTicks = 0f;
                Publish();
            }
            if (GUILayout.Button("全 View を作り直す"))
            {
                FindPresenter()?.Rebuild();
            }
            GUILayout.EndArea();
        }

        BoardPresenter FindPresenter()
        {
            var scope = GetComponentInParent<BoardViewCheckScope>();
            return scope != null ? scope.Container.Resolve<BoardPresenter>() : null;
        }

        void Publish()
        {
            var pot = _potPlaces[_potPlace];
            var fire = new Vec2(Mathf.Min(pot.X + 2f, _stage.BoardWidth - 1f), pot.Z);
            var hasDish = _dish != DishLook.None && _dish != DishLook.Arrived;
            var progress = _dish == DishLook.Done ? 1f : _dish == DishLook.Overcooked ? 1.2f : 0.5f;
            var burnRatio = _dish == DishLook.NearBurn ? 0.95f : 0f;
            var order = _dish == DishLook.None
                ? default
                : new OrderState(DishId, "fry", progress, 120f, 160f, 600, 1, 3,
                    true, 0m, 0, burnRatio, 0, Array.Empty<StepState>(), hasDish);
            _world.Value = new WorldState(
                GameStatus.Running,
                new GameStatistics(0, 0, 0, null, 0),
                600,
                new PotState(pot, hasDish, _potCooled ? 20f : 150f),
                new FireState(fire, 1f, _chilled ? 0.5f : _flameStage / 3f, _flameStage, _chilled),
                order,
                default,
                _hazards.ToArray());
        }

        void OnDestroy()
        {
            _world.Dispose();
            _status.Dispose();
        }
    }
}
