using System;

namespace RidingPrompts;

/// <summary>What the pace plan needs to know about the ride at one moment.</summary>
/// <param name="CanterJumps">The jumps among Jumps that the horse cannot take at a gallop.</param>
/// <param name="Delay">Seconds the horse will spend on getting past scary things.</param>
internal readonly record struct RideState(
    float Distance,
    int Jumps,
    float Strength,
    float MaxStrength,
    float Endurance,
    float SecondsLeft,
    Pace Pace,
    float StrengthToKeep,
    int CanterJumps = 0,
    float Delay = 0f
);

/// <summary>The paces the plan chooses from, with the values of the game's Gait.</summary>
internal enum Pace
{
    BackUp = 0,
    Stand = 1,
    Walk = 2,
    Trot = 3,
    Canter = 4,
    Gallop = 5,
}

internal enum PaceGoal
{
    /// <summary>Finish as fast as the strength allows, as competitions reward.</summary>
    Fastest,

    /// <summary>Stay within the time limit at the slowest pace that does, because training only passes or fails.</summary>
    WithinLimit,

    /// <summary>No time limit: leave the pace to the player until strength gets low.</summary>
    Free,
}

/// <summary>
/// Chooses the pace for the rest of a ride. Walk and trot restore strength, canter and gallop
/// usually cost it, and the ride ends when none is left.
/// </summary>
internal sealed class PaceModel
{
    /// <summary>The game moves the horse at this speed during a jump, whatever its pace.</summary>
    private const float JumpSpeed = 5f;
    private const float JumpLength = 4f;

    /// <summary>The way a horse canters before and after a jump that it cannot take at a gallop.</summary>
    private const float CanterJumpApproach = 14f;

    /// <summary>Most jumps cost 2 strength.</summary>
    public const float JumpCost = 2f;

    /// <summary>How long before its own changes of pace the plan tells the rider.</summary>
    public const float NoticeSeconds = 3f;

    /// <summary>Strength to finish with, so that one mistake does not end the ride.</summary>
    private const float Reserve = 6f;

    private readonly PaceGoal _goal;
    private readonly float[] _speeds;
    private bool _spending = true;
    private bool _sprinting;

    /// <param name="speeds">The speed of each pace, indexed like Pace.</param>
    public PaceModel(PaceGoal goal, float[] speeds)
    {
        _goal = goal;
        _speeds = speeds;
    }

    /// <summary>The strength a jump costs, as Sidescroller.InputJump calculates it.</summary>
    public static int CostOfJump(int height, int airtime, int extra) => Math.Max(1, (height / 30 + airtime / 2) / 2 + extra);

    /// <summary>Strength gained or lost per second, from Sidescroller.strengthChangeRates.</summary>
    public static float Rate(Pace pace, float endurance)
    {
        var (untrained, trained) = pace switch
        {
            Pace.BackUp or Pace.Walk => (1f, 2.5f),
            Pace.Stand => (1f, 3f),
            Pace.Trot => (0f, 1.5f),
            Pace.Canter => (-0.8f, 0.5f),
            _ => (-2f, -0.8f),
        };
        return untrained + (trained - untrained) * Math.Clamp(endurance / 100f, 0f, 1f);
    }

    /// <summary>The seconds to the finish when the horse follows the plan.</summary>
    public float PlannedTime(in RideState state)
    {
        var fastest = FastestTime(state);
        if (_goal != PaceGoal.WithinLimit)
            return fastest;
        var trot = JumpSeconds(state) + state.Delay + FlatDistance(state) / Speed(Pace.Trot);
        return Math.Max(fastest, Math.Min(trot, state.SecondsLeft - 2f));
    }

    /// <summary>The seconds to the finish when the horse spends all the strength it can spare.</summary>
    public float FastestTime(in RideState state)
    {
        var (steady, fast, share) = Mix(state);
        var perMetre = (1f - share) / Speed(steady) + share / Speed(fast);
        var slower = Math.Max(0f, 1f / Speed(Pace.Canter) - perMetre) * Math.Min(state.CanterJumps * CanterJumpApproach, FlatDistance(state));
        return JumpSeconds(state) + state.Delay + FlatDistance(state) * perMetre + slower;
    }

    /// <summary>The strength left at the finish if the horse keeps its pace. Zero means it does not get there.</summary>
    public float StrengthAtFinish(in RideState state)
    {
        var seconds = JumpSeconds(state) + FlatDistance(state) / Speed(state.Pace);
        var strength = state.Strength + Rate(state.Pace, state.Endurance) * seconds - state.Jumps * JumpCost;
        return Math.Clamp(strength, 0f, state.MaxStrength);
    }

    /// <summary>
    /// Whether the horse has to slow down to reach the finish. A sprint that the plan itself asks for
    /// would also use up the strength, but the plan ends it in time.
    /// </summary>
    /// <param name="wanted">The pace the plan asks for, or null when any pace is fine.</param>
    public static bool MustSlowDown(float strength, float strengthAtFinish, Pace current, Pace? wanted) =>
        strength <= 0f || (strengthAtFinish <= 0f && wanted < current);

    /// <summary>The pace to ride now, or null when any pace is fine.</summary>
    public Pace? Choose(in RideState state)
    {
        var (steady, fast, share) = Mix(state);
        UpdateSpending(state, fast, share);
        var mixed = _spending ? fast : steady;

        switch (_goal)
        {
            case PaceGoal.Fastest:
                return mixed;
            case PaceGoal.Free:
                // A trot costs no strength, so a rested horse need not walk on.
                if (_spending)
                    return state.Pace < Pace.Trot ? Pace.Trot : null;
                return Rate(state.Pace, state.Endurance) >= 0f && steady >= state.Pace ? null : steady;
            default:
                var time = state.SecondsLeft - 2f - state.Delay - JumpSeconds(state);
                var needed = FlatDistance(state) / Math.Max(1f, time);
                for (var pace = Pace.Trot; pace < mixed; pace++)
                {
                    // Slow down only with time in hand, so that the hint does not flip back and forth.
                    if (Speed(pace) >= needed * (state.Pace > pace ? 1.15f : 1f))
                        return pace;
                }
                return mixed;
        }
    }

    /// <summary>
    /// Alternates between spending and recovering strength. Recovery is lost once the bar is full,
    /// and the last stretch is a sprint when the strength lasts to the finish.
    /// </summary>
    private void UpdateSpending(in RideState state, Pace fast, float share)
    {
        // The horse goes on at its pace until the rider has had notice.
        var notice = NoticeSeconds * Math.Max(0f, -Rate(state.Pace, state.Endurance));
        var low = Math.Min(state.StrengthToKeep + 2f * JumpCost + notice, state.MaxStrength * (state.StrengthToKeep >= 50f ? 0.9f : 0.6f));
        var high = Math.Min(low + 12f, state.MaxStrength * 0.97f);
        // A sprint that has begun goes on, so that the hint does not flip back and forth.
        _sprinting = share >= 0.95f || (_sprinting && share >= 0.7f && state.Strength > Reserve + 2f * JumpCost);
        // Without a time limit the player chooses the pace, which may be faster than the one that lasts.
        var lasts = _sprinting && (_goal != PaceGoal.Free || state.Pace <= fast);
        if (lasts || state.Strength >= high)
            _spending = true;
        else if (state.Strength <= low)
            _spending = false;
    }

    /// <summary>
    /// The fastest pace that lasts to the finish, the next faster pace, and the share of the
    /// distance the horse can cover at that faster pace.
    /// </summary>
    private (Pace Steady, Pace Fast, float Share) Mix(in RideState state)
    {
        // Strength that the jumps ahead need is not there to be spent on speed.
        var reserve = state.Jumps > 0 ? Math.Max(Reserve, Math.Min(state.StrengthToKeep, state.MaxStrength * 0.9f)) : Reserve;
        var spare = state.Strength - reserve - state.Jumps * JumpCost;
        var flat = FlatDistance(state);
        for (var pace = Pace.Gallop; pace >= Pace.Walk; pace--)
        {
            var left = spare + flat * PerDistance(pace, state.Endurance);
            if (left < 0f && pace > Pace.Walk)
                continue;
            if (pace == Pace.Gallop)
                return (pace, pace, 1f);
            var fast = pace + 1;
            var extraCost = flat * (PerDistance(pace, state.Endurance) - PerDistance(fast, state.Endurance));
            return (pace, fast, extraCost <= 0f ? 1f : Math.Clamp(left / extraCost, 0f, 1f));
        }
        throw new InvalidOperationException();
    }

    private static float JumpSeconds(in RideState state) => state.Jumps * JumpLength / JumpSpeed;

    private static float FlatDistance(in RideState state) => Math.Max(0f, state.Distance - state.Jumps * JumpLength);

    private float PerDistance(Pace pace, float endurance) => Rate(pace, endurance) / Speed(pace);

    private float Speed(Pace pace) => _speeds[(int)pace];
}
