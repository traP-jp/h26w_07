using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    // HUD と一時停止メニューの View・Presenter を Game Scope に登録する（W16）。
    // 呼ぶのは Game の配線（W33 #73）。GameLifetimeScope の Configure で、RegisterTypeIII() の後に
    // builder.RegisterHudView() を呼ぶ（W14 の RegisterBoard() と同じ）。呼び忘れても、コンパイルでも
    // コンテナの組み立てでもエラーにならず、HUD が出ないだけになるので注意する。
    // IHudHandler は RegisterTypeIII()（W15）、IUiTextReader・ISpriteResolver・PresentationCatalog は Root で登録されている前提。
    // IGameRulesProvider は Root（RegisterContent）にあれば使う（皿の残り時間の円の分母、W100）。
    // HudView・PauseMenuView は Game のシーンに1つだけ置く Prefab のインスタンスなので、Scope と同じシーンから探す（補足 8.4）。
    // シーンから探すには LifetimeScope が要るので、Scope なしで組み立てる RegisterTypeIII() には入れない
    public static class HudViewRegistration
    {
        public static void RegisterHudView(this IContainerBuilder builder)
        {
            builder.Register(resolver => new PotSpeechSource(resolver.Resolve<IGameOutput>().Events,
                resolver.Resolve<PresentationCatalog>().Lines), Lifetime.Scoped);
            // 加熱が進んでいるか（進捗バーのしまを流す条件）は World の Order.Heating から読む
            builder.Register(resolver => HeatingSource.FromWorld(resolver.Resolve<IGameOutput>().World), Lifetime.Scoped);
            RegisterViews(builder);
            // 開始・終了の合図は営業の状態と事象（IGameOutput）で動く。代役で HUD だけを組む下の登録には入れない
            builder.RegisterEntryPoint<PracticePresenter>();
            builder.RegisterComponentInHierarchy<StartSignalView>();
            builder.RegisterEntryPoint<StartSignalPresenter>().AsSelf();
            builder.RegisterComponentInHierarchy<EndSignalView>();
            builder.RegisterEntryPoint<EndSignalPresenter>().AsSelf();
            // 操作の案内（W87）。入力の様子（Type I）と配置が無い組み立てでも、出ない案内があるだけで動く
            builder.RegisterEntryPoint<InputHintPresenter>(resolver => new InputHintPresenter(
                resolver.Resolve<IGameOutput>(), resolver.ResolveOrDefault<IInputActivityReader>(),
                resolver.ResolveOrDefault<LayoutRule>(), resolver.Resolve<HudView>(),
                resolver.Resolve<PresentationCatalog>(), resolver.Resolve<ISpriteResolver>()), Lifetime.Scoped).AsSelf();
        }

        public static void RegisterHudView(this IContainerBuilder builder, PotSpeechSource speech)
        {
            builder.RegisterInstance(speech);
            // World が無い組み立て（HudViewCheckScope など）では、しまは流れない
            builder.RegisterInstance(HeatingSource.None);
            RegisterViews(builder);
        }

        static void RegisterViews(IContainerBuilder builder)
        {
            builder.Register(resolver => new ReactionSlots(resolver.Resolve<PresentationCatalog>().Rules), Lifetime.Scoped);
            builder.RegisterComponentInHierarchy<HudView>();
            builder.RegisterComponentInHierarchy<PauseMenuView>();
            // 制作データが無い組み立て（HudPresenterTests の Scope の試験など）では null になり、円は分母なしの扱いになる
            builder.RegisterEntryPoint<HudPresenter>(resolver => new HudPresenter(resolver.Resolve<IHudHandler>(),
                resolver.Resolve<HudView>(), resolver.Resolve<PotSpeechSource>(), resolver.Resolve<ISpriteResolver>(),
                resolver.Resolve<IUiTextReader>(), resolver.Resolve<ReactionSlots>(), resolver.Resolve<PresentationCatalog>(),
                resolver.Resolve<HeatingSource>(), resolver.ResolveOrDefault<IGameRulesProvider>()), Lifetime.Scoped).AsSelf();
            builder.RegisterEntryPoint<PauseMenuPresenter>().AsSelf();
        }
    }
}
