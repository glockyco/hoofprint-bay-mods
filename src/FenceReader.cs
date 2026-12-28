using UnityEngine;

namespace RidingPrompts;

/// <summary>Turns the game's obstacles into the jumps that the planner knows.</summary>
internal static class FenceReader
{
    /// <param name="place">Metres from the start to the obstacle.</param>
    public static Jump Read(SidescrollerObstacle obstacle, float place)
    {
        var suited = 0;
        foreach (var gait in obstacle.preferredGaits)
            suited |= 1 << (int)gait;
        var fence = Fence.Of(obstacle.name);
        return new Jump(
            place,
            obstacle.idealJumpHeight,
            obstacle.idealAirtime,
            obstacle.addiditonalStrengthCost,
            suited,
            fence.TakeOff,
            fence.GallopTakeOff,
            fence.Refusal,
            fence.Window(Pace.Canter).Room,
            fence.Window(Pace.Gallop).Room
        );
    }

    /// <summary>Whether a horse with this strength can clear the obstacle at any pace.</summary>
    public static bool CanClear(SidescrollerObstacle obstacle, float strength)
    {
        var jump = Read(obstacle, 0f);
        for (var pace = Pace.Walk; pace <= Pace.Gallop; pace++)
        {
            if (jump.StrengthNeeded(pace) <= strength)
                return true;
        }
        return false;
    }
}
