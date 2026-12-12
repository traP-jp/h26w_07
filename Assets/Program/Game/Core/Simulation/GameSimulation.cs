using System;

namespace Hackathon26Win07.Game.Core
{
    // B10 (#82) 用の仮進行。C07 で実際のルール・形状・乱数を使う処理に差し替える。
    public sealed class GameSimulation
    {
        public WorldState Current { get; private set; }

        public GameSimulation(GameRules rules, HitShapeSet hitShapes, LayoutRule layout, int seed)
        {
            long duration = rules?.DurationTicks ?? throw new ArgumentNullException(nameof(rules));
            var spawns = layout?.Spawns ?? throw new ArgumentNullException(nameof(layout));
            _ = hitShapes ?? throw new ArgumentNullException(nameof(hitShapes));

            Current = new WorldState(GameStatus.Running, new GameStatistics(0, 0, 0, null, 0), duration,
                new PotState(spawns[SpawnIds.Pot], false, 0),
                new FireState(spawns[SpawnIds.Fire], 0, 0),
                default, default, Array.Empty<HazardState>());
        }

        public TransitionResult Step(InputFrame input)
        {
            if (Current.Status != GameStatus.Running)
                return new TransitionResult(Current, Array.Empty<GameEvent>());

            // B10 は最初の押下で仮の納品を1件だけ成立させ、固定入力から事象・得点の経路を通す。
            var previous = Current.Statistics;
            long tick = previous.PlayedTicks + 1;
            bool delivered = input.Pot.Interact && previous.SuccessCount == 0;
            var stats = delivered
                ? new GameStatistics(100, 1, 0, 1f, tick)
                : new GameStatistics(previous.Score, previous.SuccessCount, 0, previous.AverageQuality, tick);
            var events = delivered
                ? new GameEvent[] { new DeliverySucceeded(tick, stats.Score, 1f) }
                : Array.Empty<GameEvent>();

            float power = Math.Clamp(input.Fire.PowerTarget ?? (Current.Fire.Power + input.Fire.PowerDelta), 0f, 1f);
            long remaining = Current.RemainingTicks - 1;
            var status = remaining == 0 ? GameStatus.Finished : GameStatus.Running;
            Current = new WorldState(status, stats, remaining, Current.Pot,
                new FireState(Current.Fire.Position, power, power), Current.Order, Current.Customer, Current.Hazards);
            return new TransitionResult(Current, events, remaining == 0 ? new GameResult(stats) : null);
        }

        public TransitionResult Apply(ControlRequest request)
        {
            if (Current.Status != GameStatus.Finished)
            {
                var status = request switch
                {
                    ControlRequest.Pause => GameStatus.Paused,
                    ControlRequest.Resume => GameStatus.Running,
                    _ => throw new ArgumentOutOfRangeException(nameof(request))
                };
                if (status != Current.Status)
                {
                    Current = new WorldState(status, Current.Statistics, Current.RemainingTicks,
                        Current.Pot, Current.Fire, Current.Order, Current.Customer, Current.Hazards);
                }
            }
            return new TransitionResult(Current, Array.Empty<GameEvent>());
        }
    }
}
