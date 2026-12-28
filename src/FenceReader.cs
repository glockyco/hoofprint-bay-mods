using UnityEngine;

namespace RidingPrompts;

/// <summary>Turns the game's obstacles into the jumps that the planner knows.</summary>
internal static class FenceReader
{
    /// <param name="place">Metres from the start to the obstacle.</param>
    public static Jump Read(SidescrollerObstacle obstacle, float place) =>
        new(place, obstacle.idealJumpHeight, obstacle.idealAirtime, obstacle.addiditonalStrengthCost, Fence.Of(obstacle.name));
}
