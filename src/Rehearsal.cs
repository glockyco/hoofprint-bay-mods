using System;
using System.Collections.Generic;

namespace RidingPrompts;

/// <summary>
/// Rides a course in advance, exactly as the hints would ask for, to see whether the horse's strength
/// lasts. The average over the course does not tell, because rows of jumps leave no room for a rest.
/// </summary>
internal static class Rehearsal
{
    /// <param name="Finished">The horse arrives with strength left.</param>
    /// <param name="WeakJumps">Jumps it takes with too little strength to clear them.</param>
    public readonly record struct Result(bool Finished, float Seconds, int WeakJumps);

    private const float Step = 0.05f;
    private const float SecondsPerPace = 0.5f;
    private const float SecondsBetweenKeys = 0.3f;
    private const float JumpLength = 4f;
    private const float JumpSpeed = 5f;
    private const float LookAhead = 60f;
    private const float LongestRide = 900f;

    /// <param name="speeds">The speed of each pace, indexed like Pace.</param>
    /// <param name="jumps">The jumps of the whole ride, nearest first.</param>
    /// <param name="timeLimit">In seconds, or 0 without a limit.</param>
    public static Result Ride(PaceGoal goal, float[] speeds, IReadOnlyList<RestRule.Jump> jumps, float length, float maxStrength, float endurance, float strengthToKeep, float timeLimit)
    {
        var model = new PaceModel(goal, speeds);
        var schedule = new PaceSchedule(speeds);
        var notice = new PaceNotice();
        var rest = new RestRule();
        var needs = new List<PaceNeed>();
        var (place, strength, pace, time) = (0f, maxStrength, Pace.Trot, 0f);
        var (next, weakJumps, nextKey, landing) = (0, 0, 0f, 0f);
        for (; place < length && time < LongestRide; time += Step)
        {
            var isJumping = place < landing;
            if (!isJumping && next < jumps.Count && place >= jumps[next].Place)
            {
                var jump = jumps[next++];
                if (strength < jump.Needed)
                    weakJumps++;
                strength -= jump.Cost;
                landing = place + JumpLength;
                isJumping = true;
            }
            if (strength <= 0f)
                return new Result(false, time, weakJumps);

            var riding = pace < Pace.Walk ? Pace.Trot : pace;
            var state = new RideState(length - place, jumps.Count - next, strength, maxStrength, endurance, timeLimit - time, pace < Pace.Walk ? Pace.Walk : pace, strengthToKeep);
            var wanted = model.Choose(state);
            var slowerStart = isJumping ? landing - place + PaceSchedule.ClearanceSeconds * speeds[(int)riding] : 0f;
            needs.Clear();
            for (var i = next; i < jumps.Count && jumps[i].Place - place < LookAhead; i++)
            {
                var jump = jumps[i];
                var mustRest = i == next && NeedsRest(jump);
                if (mustRest && (pace <= Pace.Stand || schedule.CanStop(riding, jump.Place - place, slowerStart, SecondsPerPace)))
                    needs.Add(new PaceNeed(jump.Place - place, new[] { Pace.Stand }, PaceReason.RestBeforeJump, 0f, jump.Suited[0]));
                else
                    needs.Add(new PaceNeed(jump.Place - place, jump.Suited, PaceReason.ForJump, PaceSchedule.JumpPassage));
            }
            var wait = notice.SecondsUntil(wanted, riding, time, PaceNotice.IsUrgent(strength, riding, endurance)) * speeds[(int)riding];
            var changes = schedule.Changes(riding, wanted, wait, SecondsPerPace, 0f, slowerStart, needs);

            if (!isJumping && time >= nextKey)
            {
                if (pace <= Pace.Stand)
                {
                    if (!rest.IsResting)
                        (pace, nextKey) = (pace + 1, time + SecondsBetweenKeys);
                }
                else if (changes.Count > 0 && changes[0].Distance <= 0.1f && changes[0].Pace != pace)
                {
                    (pace, nextKey) = (pace + Math.Sign(changes[0].Pace - pace), time + SecondsBetweenKeys);
                }
            }
            strength = Math.Min(maxStrength, strength + PaceModel.Rate(pace, endurance) * Step);
            place += (isJumping ? JumpSpeed : speeds[(int)pace]) * Step;
        }
        return new Result(place >= length, time, weakJumps);

        bool NeedsRest(in RestRule.Jump jump)
        {
            var ahead = new List<RestRule.Jump>();
            for (var i = next; i < jumps.Count && jumps[i].Place - place < LookAhead; i++)
                ahead.Add(jumps[i]);
            var row = RestRule.StrengthForRow(ahead, endurance, maxStrength, from => schedule.RoomToRest(from, SecondsPerPace), speeds);
            return rest.Update(next, strength, maxStrength, endurance, row, jump.Suited[0], _ => true);
        }
    }
}
