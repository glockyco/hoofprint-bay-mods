using System;
using UnityEngine;

namespace RidingPrompts;

/// <summary>
/// Applies the pace model to a horse on a course. The outlook before the start needs no running
/// ride. During a ride the plan follows what really happens.
/// </summary>
internal sealed class RidePlan
{
    /// <summary>Below this confidence a horse refuses at random.</summary>
    private const int ConfidentTrust = 33;
    private const float RefusalChancePerJump = 0.3f;

    /// <summary>Outside competitions this many refusals or knocks fail the ride.</summary>
    private const int FailingRefusals = 3;
    private const int FailingKnocks = 4;

    /// <summary>
    /// Strength to spare above what a jump needs. It keeps falling on the way there, and just below
    /// the limit a well-timed jump still knocks the fence.
    /// </summary>
    private const float StrengthMargin = 2f;

    private readonly CourseLayout _course;
    private readonly HorseData _horse;
    private readonly PaceModel _model;
    private readonly float _strength;
    private readonly bool _startsOverworked;
    private readonly float _strengthToKeep;
    private readonly int _jumpsTooHigh;
    private readonly int _canterJumps;
    private readonly float _delay;

    /// <summary>The rehearsal before the start did not get to the finish.</summary>
    private readonly bool _runsOut;
    private float _nextUpdate;

    /// <summary>The pace to ride now, or NONE when any pace is fine.</summary>
    public Gait Target { get; private set; } = Gait.NONE;

    /// <summary>What to expect from the rest of the ride.</summary>
    public Outlook Outlook { get; private set; }

    /// <summary>The finishing time if the horse follows the plan.</summary>
    public float PlannedTime { get; private set; }

    /// <summary>The strength left at the finish if the horse keeps its current pace.</summary>
    public float StrengthAtFinish { get; private set; }

    /// <summary>The horse runs out of strength before the finish unless it slows down.</summary>
    public bool MustSlowDown { get; private set; }

    public float Elapsed { get; private set; }

    public float DistanceLeft { get; private set; }

    public int JumpsLeft { get; private set; }

    public int Jumps => _course.Jumps;

    public RidePlan(CourseLayout course, HorseData horse)
    {
        _course = course;
        _horse = horse;
        _strength = horse.GetStrength(true);
        _startsOverworked = horse.exercise >= horse.GetTodaysExhaustionExercise();
        var goal =
            course.IsCompetition ? PaceGoal.Fastest
            : course.TimeLimit > 0f ? PaceGoal.WithinLimit
            : PaceGoal.Free;
        _model = new PaceModel(goal, ValueLibrary.i.gaitSpeeds);

        _strengthToKeep = 0f;
        foreach (var jump in course.JumpsPerRound)
        {
            if (!JumpLimits.CanClear(jump, _strength))
                _jumpsTooHigh += course.Rounds;
            else if (JumpLimits.StrengthNeeded(jump) is > 0f and var needed)
                _strengthToKeep = Math.Max(_strengthToKeep, needed + StrengthMargin);
            if (!JumpLimits.CanClear(jump, Gait.GALLOP, _strength) || !jump.preferredGaits.Contains(Gait.GALLOP))
                _canterJumps += course.Rounds;
        }
        foreach (var thing in course.ScaryThingsPerRound)
            _delay += Fright.Delay(thing, horse.trust) * course.Rounds;

        if (course.Gates == null && course.Jumps > 0)
        {
            var jumps = course.DescribeJumps(_strength, withRolled: true);
            _runsOut = !Rehearsal.Ride(goal, ValueLibrary.i.gaitSpeeds, jumps, course.Length, _strength, horse.GetEndurance(true), _strengthToKeep, course.TimeLimit).Finished;
        }

        DistanceLeft = course.Length;
        JumpsLeft = course.Jumps;
        Predict(_strength, Pace.Walk, refusals: 0);
    }

    /// <summary>Whether a rest does not fail the ride. In competitions time only costs penalties.</summary>
    public bool HasTimeFor(float seconds) =>
        _course.IsCompetition || _course.TimeLimit <= 0f || Outlook.FastestTime + seconds < _course.TimeLimit;

    public void Update(Sidescroller ride)
    {
        Elapsed = ride.timestampCourseStart > 0f ? Time.time - ride.timestampCourseStart : 0f;
        if (Time.time < _nextUpdate)
            return;
        _nextUpdate = Time.time + 0.25f;

        var left = 1f - Mathf.Clamp01(ride.normalizedProgress);
        DistanceLeft = _course.Length * left;
        JumpsLeft = Mathf.CeilToInt(_course.Jumps * left);
        var state = Predict(ride.currentStrength, (Pace)Math.Max((int)Gait.WALK, (int)ride.currentGait), ride.refusals.Count);
        Pace? wanted = ride.selectedCourse.mode == SidescrollerMode.RIDING ? _model.Choose(state) : null;
        Target = wanted is { } pace ? (Gait)pace : Gait.NONE;
        // In a Caprilli test the gates set the pace, so slowing down is no choice there.
        MustSlowDown =
            _course.Gates != null
                ? Outlook.Problem == RideProblem.TooWeak
                : PaceModel.MustSlowDown(state.Strength, StrengthAtFinish, state.Pace, wanted);
    }

    private RideState Predict(float strength, Pace pace, int refusals)
    {
        var state = new RideState(
            DistanceLeft,
            JumpsLeft,
            strength,
            _strength,
            _horse.GetEndurance(true),
            _course.TimeLimit - Elapsed,
            pace,
            _strengthToKeep,
            Mathf.CeilToInt(_canterJumps * DistanceLeft / _course.Length),
            _delay * DistanceLeft / _course.Length
        );
        PlannedTime = Elapsed + _model.PlannedTime(state);
        StrengthAtFinish = _model.StrengthAtFinish(state);

        var fastest = Elapsed + _model.FastestTime(state);
        var lowestStrength = strength;
        if (_course.Gates != null)
        {
            var (seconds, lowest) = _course.Gates.From(_course.Length - DistanceLeft, strength, _strength, state.Endurance, JumpsLeft);
            PlannedTime = fastest = Elapsed + seconds;
            lowestStrength = lowest;
        }
        var injury = InjuryChance();
        var refusal = FailingRefusalsChance(refusals);
        var tooHigh = _jumpsTooHigh > 0;
        var tooSlow = _course.TimeLimit > 0f && fastest > _course.TimeLimit;
        var tooWeak = lowestStrength <= 0f || (_runsOut && Elapsed <= 0f);
        var problem =
            tooWeak ? RideProblem.TooWeak
            : tooHigh && (_jumpsTooHigh >= FailingKnocks || !tooSlow) ? RideProblem.JumpsTooHigh
            : tooSlow ? RideProblem.TooSlow
            : injury > 0f && injury >= refusal ? RideProblem.Overworked
            : refusal > 0f ? RideProblem.LowConfidence
            : RideProblem.None;
        // In a competition, high jumps and a slow ride only cost penalties.
        var outOfReach = tooWeak || (!_course.IsCompetition && (tooSlow || _jumpsTooHigh >= FailingKnocks));
        Outlook = new Outlook((1f - injury) * (1f - refusal), fastest, _course.TimeLimit, _jumpsTooHigh, problem, outOfReach);
        return state;
    }

    /// <summary>
    /// A horse that starts over its exercise limit gets injured at a random point between the start
    /// and twice the length of the course.
    /// </summary>
    private float InjuryChance() => _startsOverworked ? DistanceLeft / (_course.Length + DistanceLeft) : 0f;

    /// <summary>The chance that random refusals add up to a failed ride.</summary>
    private float FailingRefusalsChance(int refusals)
    {
        if (_course.IsCompetition || JumpsLeft == 0 || _horse.trust >= ConfidentTrust)
            return 0f;
        var chance = 0f;
        var term = Mathf.Pow(1f - RefusalChancePerJump, JumpsLeft);
        for (var more = 0; more < FailingRefusals - refusals; more++)
        {
            chance += term;
            term *= RefusalChancePerJump * (JumpsLeft + more) / (more + 1);
        }
        return 1f - chance;
    }
}
