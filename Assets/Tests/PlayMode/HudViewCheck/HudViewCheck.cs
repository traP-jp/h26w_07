using System;
using System.Collections.Generic;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using R3;
using UnityEngine;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W16-03〜05 の手動確認（HudViewCheck.unity）。IHudHandler の代役として、画面左上のボタンで表示値を切り替えて流す。
    // 値は確かめるための作り物で、Core・W15 の Model の計算ではない（実値での確認は #127 の後と W33）。
    // 確かめること（presentation.md）:
    //   W16-03 1600×900・縦長・横長で、注文・警告・適温帯・得点・残り時間が欠けず、黒帯の上にボタンがはみ出さない
    //   W16-04 2工程の強調が1行目→2行目に移り、1行目は満タンのまま。完成で最後のバーが光り吹き出しが出る。
    //          加熱しすぎでバーが伸びずに振動し煙が出る。焦げ間近で慌てた表情と吹き出し（カウントダウンなし）。警告と完成が同時なら警告の表情
    //   W16-05 つまみに焼却の目盛り。氷で実効だけが下がると弱体の印が出て、鍋だけの冷却では温度計だけが下がる。解除で弱体の印が消える
    public sealed class HudViewCheck : MonoBehaviour, IHudHandler, IDisposable
    {
        const float ThermometerMin = 0f;
        const float ThermometerMax = 250f;
        const float BurnMark = 0.75f;

        enum Phase { NoOrder, Arrived, Step1, Step2, Completed, Overheated, NearBurn, NearBurnAndCompleted, Success, Angry }

        readonly ReactiveProperty<HudDisplay> _hud = new ReactiveProperty<HudDisplay>();
        readonly ReactiveProperty<bool> _menuOpen = new ReactiveProperty<bool>(false);
        readonly ReactiveProperty<bool> _settingsOpen = new ReactiveProperty<bool>(false);

        readonly Subject<GameEvent> _events = new Subject<GameEvent>();
        internal Observable<GameEvent> Events => _events;
        Phase _phase = Phase.Step1;
        float _setPower = 0.8f;
        bool _iceOnFire;
        bool _potCooled;
        long _remainingTicks = 180L * GameRules.TicksPerSecond;
        int _score;
        float _savedTimeScale = 1f;
        bool _disposed;

        public int ResumeCount { get; private set; }
        public int OpenSettingsCount { get; private set; }
        public int ExitCount { get; private set; }

        public ReadOnlyReactiveProperty<HudDisplay> Hud => _hud;
        public ReadOnlyReactiveProperty<bool> MenuOpen => _menuOpen;
        public ReadOnlyReactiveProperty<bool> SettingsOpen => _settingsOpen;

        void Awake()
        {
            Publish();
        }

        void Update()
        {
            if (_disposed || _menuOpen.Value || _remainingTicks <= 0)
            {
                return;
            }
            _remainingTicks = Math.Max(0, _remainingTicks - (long)Math.Ceiling(Time.deltaTime * GameRules.TicksPerSecond));
            Publish();
        }

        void OnDestroy()
        {
            if (!_disposed && _menuOpen.Value)
            {
                Time.timeScale = _savedTimeScale;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _events.Dispose();
            _hud.Dispose();
            _menuOpen.Dispose();
            _settingsOpen.Dispose();
        }

        // 停止メニューの操作。代役なので、再開は営業状態を Running に戻したことにしてメニューを閉じる
        public void Resume()
        {
            ResumeCount++;
            SetPaused(false);
        }

        public void OpenSettings()
        {
            OpenSettingsCount++;
            _settingsOpen.Value = true;
        }

        public void ExitToTitle() => ExitCount++;

        void SetPaused(bool paused)
        {
            if (paused == _menuOpen.Value)
            {
                return;
            }
            if (paused)
            {
                _savedTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            else
            {
                Time.timeScale = _savedTimeScale;
            }
            _menuOpen.Value = paused;
        }

        void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10, 10, 320, Screen.height - 20), GUI.skin.box);
            GUILayout.Label("段階: " + _phase);
            if (GUILayout.Button("次の段階へ"))
            {
                _phase = (Phase)(((int)_phase + 1) % Enum.GetValues(typeof(Phase)).Length);
                if (_phase == Phase.Completed || _phase == Phase.NearBurnAndCompleted)
                {
                    Publish();
                    _events.OnNext(new DishCompleted(0, "demo", default));
                }
                if (_phase == Phase.Success)
                {
                    _score += 83;
                }
            }
            GUILayout.Label("設定火力: " + Mathf.RoundToInt(_setPower * 100f) + "%");
            _setPower = GUILayout.HorizontalSlider(_setPower, 0f, 1f);
            _iceOnFire = GUILayout.Toggle(_iceOnFire, "氷が火に当たった（実効だけ半分）");
            _potCooled = GUILayout.Toggle(_potCooled, "氷で鍋だけ冷えた（温度 -40）");
            GUILayout.Space(8);
            if (GUILayout.Button(_menuOpen.Value ? "停止を解く（Running）" : "停止する（Paused）"))
            {
                SetPaused(!_menuOpen.Value);
            }
            if (_settingsOpen.Value && GUILayout.Button("設定画面を閉じる（代役）"))
            {
                _settingsOpen.Value = false;
            }
            GUILayout.Label($"要求: 再開 {ResumeCount} / 設定 {OpenSettingsCount} / タイトルへ {ExitCount}");
            GUILayout.Label("設定画面: " + (_settingsOpen.Value ? "開いている" : "閉じている"));
            GUILayout.EndArea();
            if (GUI.changed)
            {
                Publish();
            }
        }

        void Publish()
        {
            if (_disposed)
            {
                return;
            }
            var effective = _iceOnFire ? _setPower * 0.5f : _setPower;
            var stage = Mathf.Clamp(Mathf.CeilToInt(effective * 4f), 0, 4);
            var card = Card(out var face, out var bandMin, out var bandMax);
            var temperature = (card != null ? 150f : 40f) - (_potCooled ? 40f : 0f);
            string reactionId = null;
            float? quality = null;
            if (_phase == Phase.Success)
            {
                reactionId = ReactionIds.Success;
                quality = 0.83f;
            }
            else if (_phase == Phase.Angry)
            {
                reactionId = ReactionIds.Angry;
            }
            _hud.Value = new HudDisplay(_remainingTicks, _score, temperature, ThermometerMin, ThermometerMax,
                card != null, bandMin, bandMax, face, _setPower, effective, _iceOnFire, stage, BurnMark,
                card, card != null && _phase != Phase.NoOrder, 0, 2, reactionId, quality);
        }

        MenuCardDisplay Card(out PotFace face, out float bandMin, out float bandMax)
        {
            face = PotFace.Normal;
            bandMin = 120f;
            bandMax = 180f;
            float first = 0f, second = 0f;
            var current = 0;
            long? remaining = 40L * GameRules.TicksPerSecond;
            var state = DishCookState.Cooking;
            switch (_phase)
            {
                case Phase.NoOrder:
                case Phase.Success:
                case Phase.Angry:
                    return null;
                case Phase.Arrived:
                    remaining = null;
                    break;
                case Phase.Step1:
                    first = 0.5f;
                    break;
                case Phase.Step2:
                    first = 1f;
                    second = 0.5f;
                    current = 1;
                    break;
                case Phase.Completed:
                    first = 1f;
                    second = 1f;
                    current = 1;
                    state = DishCookState.Completed;
                    face = PotFace.Completed;
                    break;
                case Phase.Overheated:
                    first = 1f;
                    second = 1f;
                    current = 1;
                    state = DishCookState.Overheated;
                    break;
                case Phase.NearBurn:
                    first = 1f;
                    second = 0.7f;
                    current = 1;
                    face = PotFace.NearBurnWarning;
                    break;
                case Phase.NearBurnAndCompleted:
                    first = 1f;
                    second = 1f;
                    current = 1;
                    state = DishCookState.Completed;
                    face = PotFace.NearBurnWarning;
                    break;
            }
            if (current == 1)
            {
                bandMin = 80f;
                bandMax = 120f;
            }
            var rows = new List<StepRowDisplay>
            {
                new StepRowDisplay("stir_fry", "stir_fry", HeatLevel.High, first, current == 0),
                new StepRowDisplay("simmer", "simmer", HeatLevel.Low, second, current == 1),
            };
            return new MenuCardDisplay("fried_rice", "fried_rice", rows, current, remaining, state);
        }
    }
}
