using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Game.TypeI
{
    // 途中退出の失敗後もメニューを操作できるよう、営業入力とは別に Game Scope が所有する。
    internal sealed class GameUiNavigation : IStartable, IDisposable
    {
        readonly LifetimeScope scope;
        InputSystemUIInputModule module;
        InputActionReference originalMove, filteredMove;
        InputActionAsset asset;
        bool disposed;

        public GameUiNavigation(LifetimeScope scope) => this.scope = scope;

        public void Start()
        {
            var events = EventSystem.current;
            if (disposed || asset != null || events == null || events.gameObject.scene != scope.gameObject.scene ||
                !events.TryGetComponent(out module) || module.move == null) return;

            originalMove = module.move;
            var source = originalMove.action;
            if (source?.actionMap == null) return;

            try
            {
                // Game.unity の UI 入力は、火力を読むプロジェクトの入力設定とは別のアセット。
                asset = ScriptableObject.CreateInstance<InputActionAsset>();
                var map = source.actionMap.Clone();
                asset.AddActionMap(map);
                var move = map.FindAction(source.name, true);
                move.ApplyBindingOverride(string.Empty, path: "<Joystick>/stick/left");
                move.ApplyBindingOverride(string.Empty, path: "<Joystick>/stick/right");
                filteredMove = InputActionReference.Create(move);
                SetMove(module, filteredMove);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        // Input System 1.19 の SwapAction は旧入力の解除前にコールバックを外す。
        // 受信済みの移動とリピートだけを初期化する公開 API がないため、モジュール内の構造体をゼロに戻す。
        static void SetMove(InputSystemUIInputModule input, InputActionReference move)
        {
            var state = typeof(InputSystemUIInputModule).GetField("m_NavigationState",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (state == null) throw new MissingFieldException(nameof(InputSystemUIInputModule), "m_NavigationState");
            input.move = move;
            state.SetValue(input, null);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try
            {
                if (module != null && filteredMove != null && module.move == filteredMove)
                    SetMove(module, originalMove);
            }
            finally
            {
                if (asset != null) asset.Disable();
                Release(filteredMove);
                Release(asset);
            }
        }

        static void Release(Object owned)
        {
            if (owned == null) return;
            if (Application.isPlaying) Object.Destroy(owned);
            else Object.DestroyImmediate(owned);
        }
    }
}
