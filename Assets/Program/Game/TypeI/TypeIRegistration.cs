using System;
using UnityEngine.InputSystem;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Game.TypeI
{
    public static class TypeIRegistration
    {
        // プロジェクト全体の入力設定（InputSystem_Actions）を、Game Scope ごとに複製して使う。
        public static void RegisterTypeI(this IContainerBuilder builder)
        {
            var actions = InputSystem.actions;
            if (!actions) throw new InvalidOperationException("プロジェクト全体の入力設定が登録されていない。");
            builder.RegisterTypeI(actions);
        }

        // テストでは、テスト用の入力設定を渡す。渡した元のアセットは変更・破棄しない。
        public static void RegisterTypeI(this IContainerBuilder builder, InputActionAsset source)
        {
            builder.Register<GameInputUseCase>(Lifetime.Scoped);
            builder.Register<GameInputHandler>(Lifetime.Scoped).As<IGameInputHandler>();
            builder.Register(_ => new GameInputView(Object.Instantiate(source)), Lifetime.Scoped);
            builder.RegisterEntryPoint<GameInputPresenter>(Lifetime.Scoped);
        }
    }
}
