using System;
using Hackathon26Win07.Contracts.Game;
using R3;

namespace Hackathon26Win07.Game.TypeIII
{
    // 盤面の表示一覧を Presenter（W14）へ渡す口。
    public interface IBoardHandler
    {
        // 購読した時点で最新の表示一覧が届く。以後は公開状態が配信されるたびに届く
        ReadOnlyReactiveProperty<BoardDisplay> Board { get; }
    }

    // IGameOutput.World を購読し、表示一覧に変えて保持する（W13）。
    // 購読は Game Scope の寿命に合わせ、Dispose で解除する。
    public sealed class BoardHandler : IBoardHandler, IDisposable
    {
        readonly ReactiveProperty<BoardDisplay> _board;
        readonly IDisposable _subscription;

        public BoardHandler(IGameOutput output, BoardUseCase useCase)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }
            if (useCase == null)
            {
                throw new ArgumentNullException(nameof(useCase));
            }
            // 購読を始めた時点の最新状態から組み立てる。過去の事象列は使わない（W13-03）
            _board = new ReactiveProperty<BoardDisplay>(useCase.Build(output.World.CurrentValue));
            _subscription = output.World.Subscribe(world => _board.Value = useCase.Build(world));
        }

        public ReadOnlyReactiveProperty<BoardDisplay> Board => _board;

        public void Dispose()
        {
            _subscription.Dispose();
            _board.Dispose();
        }
    }
}
