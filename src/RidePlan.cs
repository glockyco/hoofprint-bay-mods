using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace RidingPrompts;

/// <summary>
/// The plan of the running ride. It is made before the start and renewed in the background when the
/// player takes another path, when a random gate appears, when the horse's trust changes or when the
/// time gets short.
/// </summary>
internal sealed class RidePlan
{
    private const float SecondsBetweenChecks = 3f;

    /// <summary>Below this chance, or from this many mistakes on, the card says what would help.</summary>
    private const float PoorChance = 0.6f;
    private const float ManyMistakes = 1.5f;

    private readonly Sidescroller _ride;
    private readonly HorseData _horse;
    private readonly bool _startsOverworked;
    private readonly List<(SidescrollerObstacle, float)> _rolled;
    private readonly Dictionary<(int Round, int Fork), bool> _choices = new();

    /// <summary>The paces that the game has drawn for the gates of a random lesson, by number.</summary>
    private readonly Dictionary<int, Pace> _drawnGates = new();
    private readonly JumpMap _jumpMap;
    private CourseLayout _layout;
    private readonly Task<WhatHelps>? _whatHelps;
    private Task<Preparation>? _work;
    private float _nextCheck;
    private Fork? _passedFork;

    public RidePlan(Sidescroller ride)
    {
        _ride = ride;
        _horse = ride.horse.Data;
        _startsOverworked = _horse.exercise >= _horse.GetTodaysExhaustionExercise();
        _layout = Lay();
        // The jumps of a rolled course belong to no section of the track.
        _rolled = new List<(SidescrollerObstacle, float)>();
        foreach (var obstacle in ride.currentCourseObstacles)
        {
            if (obstacle != null && obstacle.GetComponentInParent<SidescrollerGroundElement>() == null)
                _rolled.Add((obstacle, obstacle.transform.position.x - ride.horse.transform.position.x));
        }
        // A fixed course has its jumps in the same way, but knows them from the start.
        if (ride.selectedCourse.obstaclesForProceduralGeneration.Length == 0)
            _rolled.Clear();
        NoteDrawnGates(0f);
        _jumpMap = _layout.MapJumps(_rolled);
        Now = Preparation.For(_layout.Describe(_rolled, _drawnGates), RiderNow(), InjuryChance(0f));
        Guide = new Guide(Now.Course, Now.Rider, Now.Planner);
        var isPoor = Now.Outlook.FinishChance < PoorChance;
        if (!_startsOverworked && (isPoor || Now.Outlook.Mistakes >= ManyMistakes))
        {
            var (course, rider) = (Now.Course, Now.Rider);
            _whatHelps = Task.Run(() => new WhatHelps(isPoor ? Preparation.StrengthToFinish(course, rider) : null, Preparation.NeedsConfidence(course, rider)));
        }
    }

    /// <summary>What would make a poor ride a good one, as far as it is known yet.</summary>
    public WhatHelps WhatHelps => _whatHelps is { IsCompletedSuccessfully: true } known ? known.Result : default;

    public Preparation Now { get; private set; }

    public Guide Guide { get; private set; }

    public float LengthOnBar => _layout.LengthOnBar;

    /// <summary>The horse as the planner needs it.</summary>
    public static Rider RiderOf(HorseData horse) =>
        new(
            horse.GetStrength(true),
            horse.GetEndurance(true),
            horse.trust,
            horse.HasMedicalCondition(MedicalCondition.EXPLOSIVE) ? Temper.Explosive
                : horse.HasPersonality(Personality.ENERGETIC) ? Temper.Energetic
                : horse.HasPersonality(Personality.CHILL) ? Temper.Calm
                : Temper.Even
        );

    /// <summary>What to expect from a ride that has not begun, for the lists.</summary>
    public static float InjuryChanceAtStart(HorseData horse) => horse.exercise >= horse.GetTodaysExhaustionExercise() ? 0.5f : 0f;

    /// <summary>The jumps still ahead on the progress bar.</summary>
    public List<float> JumpsAhead(RideWatch watch) =>
        _jumpMap.Ahead(_ride.normalizedProgress * LengthOnBar, watch.StandingOnBar, watch.EndOfTrack(LengthOnBar));

    public void Update(RideWatch watch)
    {
        if (_work is { IsCompleted: true } done)
        {
            _work = null;
            if (done.IsFaulted)
                throw done.Exception!;
            var renewed = done.Result.Planner != Now.Planner;
            Now = done.Result;
            if (renewed)
                Guide = new Guide(Now.Course, Now.Rider, Now.Planner);
        }
        if (_work != null || _ride.courseFinished || watch.SecondsSinceStart <= 0f)
            return;

        var tookOtherPath = TookOtherPath();
        var knowsMoreGates = NoteDrawnGates(watch.State.Place);
        // A horse that stands may have to go back for a run-up, past things that no longer frighten it.
        var left = watch.State.Pace <= Pace.Stand ? Now.Course.WithoutScaresBefore(watch.State.Place) : Now.Course;
        if (watch.WayBack.IsNewTo(left, watch.State.Place))
            left = left with { StopsAt = watch.WayBack.StopsAt };
        if (!tookOtherPath && !knowsMoreGates && left == Now.Course && Time.time < _nextCheck)
            return;
        _nextCheck = Time.time + SecondsBetweenChecks;

        // Only plain numbers go to the other thread, because it must not touch the game.
        var (now, rider, progress, injury) = (Now, RiderNow(), watch.Progress, InjuryChance(watch.State.Place));
        if (tookOtherPath)
            _layout = Lay();
        var course = tookOtherPath || knowsMoreGates ? _layout.Describe(_rolled, _drawnGates) : left;
        var isNew = tookOtherPath || knowsMoreGates || left != now.Course || Math.Abs(rider.Trust - now.Rider.Trust) >= 8f || RideRules.Presses(rider.Trust) != RideRules.Presses(now.Rider.Trust);
        _work = Task.Run(() =>
        {
            if (isNew)
                return Preparation.For(course, rider, injury, progress);
            var next = now.Continue(injury, progress);
            return next.NeedsMoreHaste ? Preparation.For(course, rider, injury, progress) : next;
        });
    }

    /// <summary>Random lessons draw the pace of a gate only when it comes within sight.</summary>
    /// <returns>Whether a new one is known.</returns>
    private bool NoteDrawnGates(float place)
    {
        var isNew = false;
        foreach (var gate in _ride.currentCourseGaitGates)
        {
            var at = place + gate.transform.position.x - _ride.horse.transform.position.x;
            if (_layout.DrawnGateAt(at) is { } number)
                isNew |= _drawnGates.TryAdd(number, (Pace)(int)gate.requiredGait);
        }
        return isNew;
    }

    private Rider RiderNow() => RiderOf(_horse);

    private CourseLayout Lay()
    {
        var game = DataManager.i;
        return new CourseLayout(
            _ride.selectedCourse,
            game.currentlySelectedCourseType,
            game.currentlySelectedCourseIndex,
            _horse,
            _ride.randomForegroundElementOrder,
            _choices
        );
    }

    /// <summary>
    /// Whether the way at the fork ahead is no longer the one in the plan. The plan follows at once,
    /// because the first fences may stand right behind the fork.
    /// </summary>
    private bool TookOtherPath()
    {
        var fork = RidePrompts.ReachedFork;
        // Each round has forks of its own, and the last one of a round stays known into the next.
        if (fork == null || fork == _passedFork || fork.sge == null || fork.sge.instantiatedFromPrefab == null)
            return false;
        // From here on the player can no longer switch.
        if (fork.sge.nextGroundInstance != null)
            _passedFork = fork;
        var key = (_ride.currentRound - 1, fork.sge.instantiatedFromPrefab.GetInstanceID());
        _choices[key] = fork.goAlternate;
        return _layout.Choice(key.Item1, key.Item2) is { } planned && planned != fork.goAlternate;
    }

    /// <summary>
    /// A horse that starts over its exercise limit gets injured at a random point between the start
    /// and twice the length of the course.
    /// </summary>
    private float InjuryChance(float place)
    {
        if (!_startsOverworked)
            return 0f;
        var length = Now?.Course.Length ?? 1f;
        var left = Math.Max(0f, length - place);
        return left / (length + left);
    }
}
