using Unarchived.Core.Rules;

namespace Unarchived.Core.Models;

/// <summary>All-time heart count for one photo. It only goes up and can never be below zero.</summary>
public sealed class FavoriteCounter
{
    public FavoriteCounter(int count = 0)
    {
        if (count < 0)
            throw new RuleViolationException(RuleMessages.HeartsNegative, Fields.Hearts);
        Count = count;
    }

    public int Count { get; private set; }

    /// <summary>Adds one heart. Mode and cooldown checks happen in the gallery service.</summary>
    internal void Add() => Count = checked(Count + 1);
}
