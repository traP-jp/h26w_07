using System;
using System.Collections.Generic;

namespace Hackathon26Win07.Game.Core
{
    public static class HazardKinds
    {
        public const string Bug = "bug";
        public const string Ice = "ice";
        public const string Oil = "oil";
    }

    public static class HazardStates
    {
        public const string Moving = "moving";
        public const string Warning = "warning";
    }

    public static class ReactionIds
    {
        public const string Success = "success";
        public const string Angry = "angry";
    }

    public readonly struct PotState
    {
        public Vec2 Position { get; }
        public bool HasOrder { get; }
        public float Temperature { get; }

        public PotState(Vec2 position, bool hasOrder, float temperature)
        {
            Position = position;
            HasOrder = hasOrder;
            Temperature = temperature;
        }
    }

    public readonly struct FireState
    {
        public Vec2 Position { get; }
        public float Power { get; }
        public float EffectivePower { get; }
        public int FlameStage { get; }
        public bool Chilled { get; }

        public FireState(Vec2 position, float power, float effectivePower)
            : this(position, power, effectivePower, 0, false) { }

        public FireState(Vec2 position, float power, float effectivePower, int flameStage, bool chilled)
        {
            Position = position;
            Power = power;
            EffectivePower = effectivePower;
            FlameStage = flameStage;
            Chilled = chilled;
        }
    }

    public enum HeatLevel { Low, Mid, High }

    public readonly struct StepState
    {
        public string StepId { get; }
        public HeatLevel Heat { get; }
        // 料理全体とは別の進捗。最終工程は1を超え得る。
        public float Progress { get; }

        public StepState(string stepId, HeatLevel heat, float progress)
        {
            StepId = stepId;
            Heat = heat;
            Progress = progress;
        }
    }

    public readonly struct OrderState
    {
        static readonly SnapshotList<StepState> EmptySteps = new SnapshotList<StepState>(Array.Empty<StepState>());
        readonly SnapshotList<StepState> steps;

        public string DishId { get; }
        public string StepId { get; }
        public float Progress { get; }
        public float MinTemperature { get; }
        public float MaxTemperature { get; }
        public long RemainingTicks { get; }
        public int PickupPortIndex { get; }
        public int DeliveryPortIndex { get; }
        public bool Arrived { get; }
        public decimal BurnPoints { get; }
        public int Bugs { get; }
        public float BurnRatio { get; }
        public int StepIndex { get; }
        // 注文なしを表す default(OrderState) からも列挙できる。
        public IReadOnlyList<StepState> Steps => steps ?? EmptySteps;
        public bool Heating { get; }

        public OrderState(string dishId, string stepId, float progress, float minTemperature,
            float maxTemperature, long remainingTicks, int pickupPortIndex, int deliveryPortIndex)
            : this(dishId, stepId, progress, minTemperature, maxTemperature, remainingTicks,
                pickupPortIndex, deliveryPortIndex, false, 0, 0, 0, 0, null, false) { }

        internal OrderState(string dishId, string stepId, float progress, float minTemperature,
            float maxTemperature, long remainingTicks, int pickupPortIndex, int deliveryPortIndex,
            bool arrived, decimal burnPoints, int bugs)
            : this(dishId, stepId, progress, minTemperature, maxTemperature, remainingTicks,
                pickupPortIndex, deliveryPortIndex, arrived, burnPoints, bugs, 0, 0, null, false) { }

        public OrderState(string dishId, string stepId, float progress, float minTemperature,
            float maxTemperature, long remainingTicks, int pickupPortIndex, int deliveryPortIndex,
            bool arrived, decimal burnPoints, int bugs, float burnRatio, int stepIndex,
            IEnumerable<StepState> steps, bool heating)
        {
            DishId = dishId;
            StepId = stepId;
            Progress = progress;
            MinTemperature = minTemperature;
            MaxTemperature = maxTemperature;
            RemainingTicks = remainingTicks;
            PickupPortIndex = pickupPortIndex;
            DeliveryPortIndex = deliveryPortIndex;
            Arrived = arrived;
            BurnPoints = burnPoints;
            Bugs = bugs;
            BurnRatio = burnRatio;
            StepIndex = stepIndex;
            this.steps = steps == null ? null : new SnapshotList<StepState>(steps);
            Heating = heating;
        }
    }

    public readonly struct CustomerState
    {
        public string CustomerId { get; }
        public string ReactionId { get; }
        public long ReactionRemainingTicks { get; }
        public float? Quality { get; }

        public CustomerState(string customerId, string reactionId, long reactionRemainingTicks)
            : this(customerId, reactionId, reactionRemainingTicks, null) { }

        public CustomerState(string customerId, string reactionId, long reactionRemainingTicks, float? quality)
        {
            CustomerId = customerId;
            ReactionId = reactionId;
            ReactionRemainingTicks = reactionRemainingTicks;
            Quality = quality;
        }
    }

    public readonly struct HazardState
    {
        public int Id { get; }
        public string Kind { get; }
        public Vec2 Position { get; }
        public string State { get; }
        public long RemainingTicks { get; }

        public HazardState(int id, string kind, Vec2 position, string state)
            : this(id, kind, position, state, 0) { }

        public HazardState(int id, string kind, Vec2 position, string state, long remainingTicks)
        {
            Id = id;
            Kind = kind;
            Position = position;
            State = state;
            RemainingTicks = remainingTicks;
        }
    }

    public sealed class WorldState
    {
        public GameStatus Status { get; }
        public GameStatistics Statistics { get; }
        public long RemainingTicks { get; }
        // 開店までの残り Tick。0 なら開店済み（仕様書 12.3）。
        public long OpeningTicks { get; }
        public PotState Pot { get; }
        public FireState Fire { get; }
        public OrderState Order { get; }
        public CustomerState Customer { get; }
        public IReadOnlyList<HazardState> Hazards { get; }
        // 今の鍋の位置のまま、次の通常 Tick で Interact を押せば、受け取り（皿なし）か納品（皿あり）が受け付けられる。
        // 強制失敗が同じ Tick に起きる場合は予測しない。
        public bool CanInteract { get; }

        public WorldState(GameStatus status, GameStatistics statistics, long remainingTicks,
            PotState pot, FireState fire, OrderState order, CustomerState customer, IEnumerable<HazardState> hazards,
            long openingTicks = 0, bool canInteract = false)
        {
            Status = status;
            Statistics = statistics ?? throw new ArgumentNullException(nameof(statistics));
            RemainingTicks = remainingTicks;
            OpeningTicks = openingTicks;
            Pot = pot;
            Fire = fire;
            Order = order;
            Customer = customer;
            Hazards = new SnapshotList<HazardState>(hazards);
            CanInteract = canInteract;
        }
    }
}
