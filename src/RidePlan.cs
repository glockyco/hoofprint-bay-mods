using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace RidingPrompts;

/// <summary>
/// The plan of the running ride. It is made before the start and renewed in the background when the
/// player takes another path, when the horse's trust changes or when the time gets short.
/// </summary>
internal sealed class RidePlan
{
    private const float SecondsBetweenChecks = 3f;

    private readonly Sidescroller _ride;
    private readonly HorseData _horse;
    private readonly bool _startsOverworked;
    private readonly List<(SidescrollerObstacle, float)> _rolled;
    private readonly Dictionary<(int Round, int Fork), bool> _choices = new();
    private readonly List<Gate> _gates = new();
    private readonly JumpMap _jumpMap;
    private CourseLayout _layout;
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
        foreach (var gate in ride.currentCourseGaitGates)
            _gates.Add(new Gate(gate.transform.position.x - ride.horse.transform.position.x, (Pace)(int)gate.requiredGait));
        _jumpMap = _layout.MapJumps(_rolled);
        Now = Preparation.For(_layout.Describe(_rolled, _gates), RiderNow(), InjuryChance(0f));
        Guide = new Guide(Now.Course, Now.Rider, Now.Planner);
    }

    public Preparation Now { get; private set; }

    public Guide Guide { get; private set; }

    public float LengthOnBar => _layout.LengthOnBar;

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
        if (!tookOtherPath && Time.time < _nextCheck)
            return;
        _nextCheck = Time.time + SecondsBetweenChecks;

        // Only plain numbers go to the other thread, because it must not touch the game.
        var (now, rider, progress, injury) = (Now, RiderNow(), watch.Progress, InjuryChance(watch.State.Place));
        var course = tookOtherPath ? (_layout = Lay()).Describe(_rolled, _gates) : now.Course;
        var isNew = tookOtherPath || Math.Abs(rider.Trust - now.Rider.Trust) >= 8f || RideRules.Presses(rider.Trust) != RideRules.Presses(now.Rider.Trust);
        _work = Task.Run(() =>
        {
            if (isNew)
                return Preparation.For(course, rider, injury, progress);
            var next = now.Continue(injury, progress);
            return next.NeedsMoreHaste ? Preparation.For(course, rider, injury, progress) : next;
        });
    }

    private Rider RiderNow() => new(_horse.GetStrength(true), _horse.GetEndurance(true), _horse.trust);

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

    /// <summary>Whether the horse has just passed a fork on a way that the plan did not take.</summary>
    private bool TookOtherPath()
    {
        var fork = RidePrompts.ReachedFork;
        // Each round has forks of its own, and the last one of a round stays known into the next.
        if (fork == null || fork == _passedFork || fork.sge.nextGroundInstance == null || fork.sge.instantiatedFromPrefab == null)
            return false;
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
