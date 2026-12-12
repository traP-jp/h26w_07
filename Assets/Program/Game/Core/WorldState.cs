using System;
using System.Collections.Generic;

namespace Hackathon26Win07.Game.Core
{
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

        public FireState(Vec2 position, float power, float effectivePower)
        {
            Position = position;
            Power = power;
            EffectivePower = effectivePower;
        }
    }

    public readonly struct OrderState
    {
        public string DishId { get; }
        public string StepId { get; }
        public float Progress { get; }
        public float MinTemperature { get; }
        public float MaxTemperature { get; }
        public long RemainingTicks { get; }
        public int PickupPortIndex { get; }
        public int DeliveryPortIndex { get; }

        public OrderState(string dishId, string stepId, float progress, float minTemperature,
            float maxTemperature, long remainingTicks, int pickupPortIndex, int deliveryPortIndex)
        {
            DishId = dishId;
            StepId = stepId;
            Progress = progress;
            MinTemperature = minTemperature;
            MaxTemperature = maxTemperature;
            RemainingTicks = remainingTicks;
            PickupPortIndex = pickupPortIndex;
            DeliveryPortIndex = deliveryPortIndex;
        }
    }

    public readonly struct CustomerState
    {
        public string CustomerId { get; }
        public string ReactionId { get; }
        public long ReactionRemainingTicks { get; }

        public CustomerState(string customerId, string reactionId, long reactionRemainingTicks)
        {
            CustomerId = customerId;
            ReactionId = reactionId;
            ReactionRemainingTicks = reactionRemainingTicks;
        }
    }

    public readonly struct HazardState
    {
        public int Id { get; }
        public string Kind { get; }
        public Vec2 Position { get; }
        public string State { get; }

        public HazardState(int id, string kind, Vec2 position, string state)
        {
            Id = id;
            Kind = kind;
            Position = position;
            State = state;
        }
    }

    public sealed class WorldState
    {
        public GameStatus Status { get; }
        public GameStatistics Statistics { get; }
        public long RemainingTicks { get; }
        public PotState Pot { get; }
        public FireState Fire { get; }
        public OrderState Order { get; }
        public CustomerState Customer { get; }
        public IReadOnlyList<HazardState> Hazards { get; }

        public WorldState(GameStatus status, GameStatistics statistics, long remainingTicks,
            PotState pot, FireState fire, OrderState order, CustomerState customer, IEnumerable<HazardState> hazards)
        {
            Status = status;
            Statistics = statistics ?? throw new ArgumentNullException(nameof(statistics));
            RemainingTicks = remainingTicks;
            Pot = pot;
            Fire = fire;
            Order = order;
            Customer = customer;
            Hazards = new SnapshotList<HazardState>(hazards);
        }
    }
}
