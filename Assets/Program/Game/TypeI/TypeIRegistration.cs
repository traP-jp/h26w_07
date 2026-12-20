using System;
using Hackathon26Win07.Contracts.Game;
using UnityEngine.InputSystem;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Game.TypeI
{
    public static class TypeIRegistration
    {
        internal static InputActionAsset ProjectActions()
        {
            var actions = InputSystem.actions;
#if UNITY_EDITOR
            // InputTestFixture 等のリセット後も、Editor に登録された同一アセットを参照する。
            if (!actions) UnityEditor.EditorBuildSettings.TryGetConfigObject("com.unity.input.settings.actions", out actions);
#endif
            return actions;
        }

        // プロジェクト全体の入力設定（InputSystem_Actions）を、Game Scope ごとに複製して使う。
        public static void RegisterTypeI(this IContainerBuilder builder)
        {
            var actions = ProjectActions();
            if (!actions) throw new InvalidOperationException("プロジェクト全体の入力設定が登録されていない。");
            builder.RegisterTypeI(actions);
            builder.RegisterEntryPoint<GameUiNavigation>(Lifetime.Scoped);
        }

        // テストでは、テスト用の入力設定を渡す。渡した元のアセットは変更・破棄しない。
        public static void RegisterTypeI(this IContainerBuilder builder, InputActionAsset source)
        {
            builder.Register<GameInputUseCase>(Lifetime.Scoped);
            builder.Register<GameInputHandler>(Lifetime.Scoped).As<IGameInputHandler>();
            builder.Register(_ => new GameInputView(Object.Instantiate(source)), Lifetime.Scoped);
            builder.RegisterEntryPoint<GameInputPresenter>(Lifetime.Scoped);
            builder.RegisterEntryPoint<PracticeAdvance>(Lifetime.Scoped);
            // 操作の案内（W87）が読む、入力の様子
            builder.Register<InputActivity>(Lifetime.Scoped).As<IInputActivityReader>();
        }
    }
}
