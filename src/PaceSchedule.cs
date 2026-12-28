using System;
using System.Collections.Generic;

namespace RidingPrompts;

internal enum PaceReason
{
    SaveTime,
    SaveStrength,
    ForJump,
    ForGate,
    RestBeforeJump,
}

/// <summary>A jump or a gate ahead and the paces it allows.</summary>
/// <param name="Distance">Metres to the take-off or the gate.</param>
/// <param name="Suited">The paces that work there. Empty when any will do.</param>
/// <param name="Passage">Metres from there until the horse can change its pace again.</param>
/// <param name="RunUp">For a rest, the pace the horse then needs for the jump.</param>
internal readonly record struct PaceNeed(float Distance, IReadOnlyList<Pace> Suited, PaceReason Reason, float Passage, Pace RunUp = Pace.Canter);

/// <param name="Distance">Metres until the key is due.</param>
internal readonly record struct PaceChange(float Distance, Pace Pace, PaceReason Reason);

/// <summary>
/// Works out where the rider has to change the pace, from the pace the plan wants and the paces the
/// jumps ahead allow. The strip and the large hint both follow this schedule.
/// </summary>
internal sealed class PaceSchedule
{
    /// <summary>Time to react, and time in the new pace before the take-off.</summary>
    private const float ReactionSeconds = 0.4f;
    private const float SettleSeconds = 0.8f;

    /// <summary>A faster pace is worth the key presses only when the horse can keep it this long.</summary>
    private const float WorthwhileSeconds = 6f;

    /// <summary>
    /// After a landing the hind legs are still over the obstacle for a moment, and a horse that slows
    /// down there falls.
    /// </summary>
    public const float ClearanceSeconds = 0.6f;

    /// <summary>From the take-off until the horse can change its pace again.</summary>
    public const float JumpPassage = 5f;

    private readonly float[] _speeds;

    /// <param name="speeds">The speed of each pace, indexed like Pace.</param>
    public PaceSchedule(float[] speeds) => _speeds = speeds;

    /// <summary>The changes of pace ahead, nearest first.</summary>
    /// <param name="current">The pace now, at least a walk.</param>
    /// <param name="cruise">The pace the plan wants between the jumps, or null when any will do.</param>
    /// <param name="cruiseFrom">Metres until the plan wants it.</param>
    /// <param name="secondsPerPace">How long the horse takes from the key press to the next pace.</param>
    /// <param name="start">Metres until the horse can change its pace at all.</param>
    /// <param name="slowerStart">Metres until it can slow down.</param>
    /// <param name="needs">The jumps and gates ahead, nearest first.</param>
    public List<PaceChange> Changes(
        Pace current,
        Pace? cruise,
        float cruiseFrom,
        float secondsPerPace,
        float start,
        float slowerStart,
        IReadOnlyList<PaceNeed> needs
    )
    {
        var changes = new List<PaceChange>();
        var pace = current;

        foreach (var need in needs)
        {
            var wish = cruise ?? pace;
            var goal = Nearest(need.Suited, wish);

            var cruiseAt = Math.Max(cruiseFrom, wish < pace ? slowerStart : start);
            if (wish != pace && CanCruise(pace, wish, goal, need.Distance - cruiseAt, secondsPerPace, need.RunUp))
                Add(cruiseAt, wish, wish > pace ? PaceReason.SaveTime : PaceReason.SaveStrength);
            else if (wish > pace && goal > pace && goal <= wish && HasRoom(pace, goal, need.Distance - cruiseAt, secondsPerPace, need.RunUp))
                Add(cruiseAt, goal, PaceReason.SaveTime);
            else if (wish < pace && goal < pace && goal >= wish && HasRoom(pace, goal, need.Distance - cruiseAt, secondsPerPace, need.RunUp))
                Add(cruiseAt, goal, PaceReason.SaveStrength);

            if (!Suits(need, pace))
            {
                var at = Math.Max(need.Distance - Lead(pace, goal, secondsPerPace, need.RunUp), goal < pace ? slowerStart : start);
                // A change this late would only spoil the take-off.
                if (need.Distance - at >= Speed(pace) * (secondsPerPace + 0.1f))
                    Add(at, goal, need.Reason);
                if (goal <= Pace.Stand)
                    return changes;
            }
            start = need.Distance + need.Passage;
            slowerStart = start + ClearanceSeconds * Speed(pace);
        }

        if (cruise is { } last && last != pace)
            Add(Math.Max(cruiseFrom, last < pace ? slowerStart : start), last, last > pace ? PaceReason.SaveTime : PaceReason.SaveStrength);
        return changes;

        void Add(float distance, Pace target, PaceReason reason)
        {
            changes.Add(new PaceChange(distance, target, reason));
            pace = target;
            start = Math.Max(start, distance);
            slowerStart = Math.Max(slowerStart, distance);
        }
    }

    /// <summary>Whether the horse can still come to a stand before a jump.</summary>
    /// <param name="slowerStart">Metres until it can slow down.</param>
    public bool CanStop(Pace pace, float distance, float slowerStart, float secondsPerPace) =>
        distance - slowerStart >= StoppingDistance(pace, secondsPerPace);

    private float StoppingDistance(Pace pace, float secondsPerPace)
    {
        var distance = ReactionSeconds * Speed(pace);
        for (; pace > Pace.Stand; pace--)
            distance += secondsPerPace * Speed(pace);
        return distance;
    }

    /// <summary>The distance from the key press until the horse goes steadily at the new pace.</summary>
    /// <param name="runUp">The pace for the jump after a stand. A horse that rests needs room for a new run-up.</param>
    public float Lead(Pace from, Pace to, float secondsPerPace, Pace runUp = Pace.Canter)
    {
        var distance = ReactionSeconds * Speed(from) + SettleSeconds * Speed(to);
        for (var pace = from; pace != to; )
        {
            pace += Math.Sign(to - pace);
            distance += secondsPerPace * Speed(pace);
        }
        return to == Pace.Stand ? distance + Lead(Pace.Stand, runUp, secondsPerPace) : distance;
    }

    /// <summary>The distance after a jump in which the horse can stop, rest and run up to the next one.</summary>
    public float RoomToRest(Pace pace, float secondsPerPace) =>
        JumpPassage + ClearanceSeconds * Speed(pace) + Lead(pace, Pace.Stand, secondsPerPace);

    /// <summary>Whether the plan's own pace is worth it on the way to a jump that needs the goal.</summary>
    private bool CanCruise(Pace pace, Pace wish, Pace goal, float room, float secondsPerPace, Pace runUp)
    {
        if (goal == wish)
            return HasRoom(pace, wish, room, secondsPerPace, runUp);
        var stretch = room - Lead(wish, goal, secondsPerPace, runUp);
        return wish > pace ? stretch >= WorthwhileSeconds * Speed(wish) : stretch >= Lead(pace, wish, secondsPerPace);
    }

    /// <summary>One quick step up fits into less room, because it needs a single key.</summary>
    private bool HasRoom(Pace from, Pace to, float room, float secondsPerPace, Pace runUp) =>
        room >= Lead(from, to, secondsPerPace, runUp) || (to == from + 1 && room >= ReactionSeconds * Speed(from) + secondsPerPace * Speed(to) * 2f);

    private static bool Suits(in PaceNeed need, Pace pace)
    {
        foreach (var suited in need.Suited)
        {
            if (suited == pace)
                return true;
        }
        return need.Suited.Count == 0;
    }

    private static Pace Nearest(IReadOnlyList<Pace> suited, Pace wish)
    {
        var nearest = suited.Count > 0 ? suited[0] : wish;
        foreach (var pace in suited)
        {
            if (Math.Abs(pace - wish) < Math.Abs(nearest - wish))
                nearest = pace;
        }
        return nearest;
    }

    private float Speed(Pace pace) => Math.Max(0f, _speeds[(int)pace]);
}

/// <summary>
/// Gives the rider notice of a new pace that the plan wants. The plan decides from the strength and
/// the time, which nothing on the track shows in advance.
/// </summary>
internal sealed class PaceNotice
{
    private Pace? _wanted;
    private float _from;
    private bool _riding;

    /// <summary>Whether the strength does not last for the usual notice.</summary>
    public static bool IsUrgent(float strength, Pace pace, float endurance) =>
        strength + PaceModel.NoticeSeconds * Math.Min(0f, PaceModel.Rate(pace, endurance)) < 6f;

    /// <summary>The seconds until the rider has to follow the plan. The first pace of a ride needs no notice.</summary>
    /// <param name="urgent">The horse has no strength left to wait.</param>
    public float SecondsUntil(Pace? wanted, Pace current, float now, bool urgent)
    {
        if (wanted != _wanted)
        {
            _wanted = wanted;
            _from = !_riding || wanted == null || wanted == current ? now : now + PaceModel.NoticeSeconds;
            _riding = true;
        }
        if (urgent)
            _from = Math.Min(_from, now);
        return Math.Max(0f, _from - now);
    }
}
