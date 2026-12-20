using System;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using R3;
using VContainer.Unity;

namespace Hackathon26Win07.Game.TypeIII
{
    public sealed class EndSignalPresenter : IInitializable, IDisposable
    {
        readonly IGameOutput _output;
        readonly EndSignalView _view;
        readonly IUiTextReader _texts;
        readonly PresentationRules _rules;
        readonly CompositeDisposable _subscriptions = new CompositeDisposable();
        bool _shown;

        public EndSignalPresenter(IGameOutput output, EndSignalView view, IUiTextReader texts,
            PresentationCatalog catalog)
        {
            _output = output ?? throw new ArgumentNullException(nameof(output));
            _view = view != null ? view : throw new ArgumentNullException(nameof(view));
            _texts = texts ?? throw new ArgumentNullException(nameof(texts));
            _rules = catalog?.Rules ?? throw new ArgumentNullException(nameof(catalog));
        }

        public void Initialize()
        {
            _view.Hide();
            if (_rules.EndFinishSeconds <= 0f) return;
            _view.SetLabel(_texts.GetText(GameUiTextKeys.SignalFinish));
            _output.World.Subscribe(ShowEnding).AddTo(_subscriptions);
        }

        void ShowEnding(WorldState world)
        {
            if (_shown || world.Status != GameStatus.Finished) return;
            _shown = true;
            _view.ShowFinish(_rules.EndFinishSeconds);
        }

        public void Dispose()
        {
            _subscriptions.Dispose();
            if (_view != null) _view.Hide();
        }
    }
}
