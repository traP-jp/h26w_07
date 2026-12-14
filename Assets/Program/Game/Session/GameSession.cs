using Hackathon26Win07.Contracts.Game;
using VContainer;

namespace Hackathon26Win07.Game.Session
{
    public static class GameSession
    {
        public static void RegisterSession(this IContainerBuilder builder)
        {
            builder.Register<OfflineInputSession>(Lifetime.Scoped)
                .As<IInputSessionWriter, IInputSessionReader>();
        }
    }
}
