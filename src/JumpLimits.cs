using System;

namespace RidingPrompts;

/// <summary>What a horse can jump and what a jump costs, as Sidescroller.InputJump decides it.</summary>
internal static class JumpLimits
{
    /// <summary>The game lowers the possible height and length of a jump below each of these.</summary>
    private const float FairStrength = 10f;
    private const float FullStrength = 50f;

    /// <summary>Whether the horse can clear an obstacle at one of the paces that suit it.</summary>
    public static bool CanClear(SidescrollerObstacle obstacle, float strength)
    {
        foreach (var gait in obstacle.preferredGaits)
        {
            if (CanClear(obstacle, gait, strength))
                return true;
        }
        return obstacle.preferredGaits.Length == 0;
    }

    public static bool CanClear(SidescrollerObstacle obstacle, Gait gait, float strength)
    {
        var (height, airtime) = Limits(obstacle, gait, strength);
        return obstacle.idealAirtime <= airtime && obstacle.idealJumpHeight <= height;
    }

    /// <summary>The least strength at which a horse can clear an obstacle, or infinity.</summary>
    public static float StrengthNeeded(SidescrollerObstacle obstacle) =>
        CanClear(obstacle, 0f) ? 0f
        : CanClear(obstacle, FairStrength) ? FairStrength
        : CanClear(obstacle, FullStrength) ? FullStrength
        : float.PositiveInfinity;

    /// <summary>The strength a jump costs. A horse that cannot jump high enough pays only for the jump it makes.</summary>
    public static int Cost(SidescrollerObstacle obstacle, Gait gait, float strength)
    {
        var (height, airtime) = Limits(obstacle, gait, strength);
        return PaceModel.CostOfJump(
            Math.Min(height, obstacle.idealJumpHeight),
            Math.Min(airtime, obstacle.idealAirtime),
            obstacle.addiditonalStrengthCost
        );
    }

    private static (int Height, int Airtime) Limits(SidescrollerObstacle obstacle, Gait gait, float strength)
    {
        var level = strength >= FullStrength ? 2 : strength >= FairStrength ? 1 : 0;
        var (height, airtime) = gait switch
        {
            Gait.WALK => (60, 4),
            Gait.TROT => (60 + 30 * level, 4),
            Gait.CANTER => (90 + 30 * level, 4 + 2 * level),
            Gait.GALLOP => level == 0 ? (60, 4) : (90, 8),
            _ => (0, 0),
        };
        return (obstacle.addiditonalStrengthCost >= 2 ? height - 30 : height, airtime);
    }
}
