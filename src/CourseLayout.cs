using System;
using System.Collections.Generic;

namespace RidingPrompts;

/// <summary>
/// The track and the jumps of a course, read from the course itself. It is complete before a ride
/// starts, so the lists for horses and courses and the ride all plan with the same data.
/// </summary>
internal sealed class CourseLayout
{
    private readonly CourseManager.Course _course;
    private readonly List<SidescrollerObstacle> _jumps = new();
    private readonly List<float> _places = new();
    private readonly List<(float Place, SidescrollerObstacle Jump)> _placedJumps = new();
    private readonly List<SidescrollerObstacle> _rolledJumps = new();
    private readonly List<ScaryThing> _scaryThings = new();
    private float _span;

    /// <param name="horse">The horse to choose the better path for at each fork.</param>
    /// <param name="order">The order of the course's random sections, once the ride has rolled it.</param>
    public CourseLayout(CourseManager.Course course, CourseType type, int courseIndex, HorseData horse, RandomizedOrderCourseData? order = null)
    {
        _course = course;
        IsCompetition = type == CourseType.COMPETITION;

        var stage = DataManager.i.data.buildings[(int)BuildingType.RIDING_ARENA].stage;
        var arena = course.arena != null ? course.arena : AtStage(course.arenasPerStage, stage);
        // Paths at forks differ in length, and GetLength fails for such a course.
        Length = arena.GetMinAndMaxLength().y * course.numRounds;

        foreach (var obstacle in course.obstacles)
        {
            if (Add(obstacle, stage) is { } jump)
                _placedJumps.Add((obstacle.distanceFromStart, jump));
            _places.Add(obstacle.distanceFromStart);
        }
        AddProceduralJumps(courseIndex, stage);
        foreach (var thing in course.scaryThings)
            _scaryThings.Add(thing.prefab);
        var needs = new PathNeeds(horse.GetStrength(true), horse.trust, TimeLimit > 0f);
        AddPath(TrackPath.Best(arena.startElement, needs));
        for (var i = 0; i < arena.randomOrderElements.Length; i++)
            AddPath(TrackPath.Best(arena.randomOrderElements[order?.order is { } rolled && i < rolled.Length ? rolled[i] : i], needs));
        if (course.isEquitation)
            Gates = CreateGatePlan();
    }

    /// <summary>The course the player has selected at the given position in the current list.</summary>
    public static CourseLayout OfListed(int courseIndex, HorseData horse) =>
        new(CourseManager.i.GetCoursesForCurrentlySelectedType()[courseIndex], DataManager.i.currentlySelectedCourseType, courseIndex, horse);

    public bool IsCompetition { get; }

    /// <summary>The length of the whole ride on the longest path.</summary>
    public float Length { get; }

    public float TimeLimit => _course.TimeLimit;

    public int Rounds => _course.numRounds;

    /// <summary>The jumps of one round.</summary>
    public IReadOnlyList<SidescrollerObstacle> JumpsPerRound => _jumps;

    public int Jumps => _jumps.Count * Rounds;

    /// <summary>Where the jumps of the ride are.</summary>
    /// <param name="placedAtStart">Jumps of a rolled course, which the game places on the first round before the start.</param>
    public JumpMap MapJumps(IEnumerable<float> placedAtStart)
    {
        var places = new List<float>(_places);
        places.AddRange(placedAtStart);
        return new JumpMap(places, Length / Rounds, Rounds, HasForks);
    }

    /// <summary>
    /// The jumps of the ride with their places, nearest first. The game places the jumps of a rolled
    /// course only when the ride starts.
    /// </summary>
    /// <param name="withRolled">Include those jumps, spread evenly.</param>
    public IReadOnlyList<RestRule.Jump> DescribeJumps(float maxStrength, bool withRolled)
    {
        var round = Length / Rounds;
        var placed = new List<(float Place, SidescrollerObstacle Jump)>(_placedJumps);
        for (var i = 0; withRolled && i < _rolledJumps.Count; i++)
            placed.Add((round * (i + 1) / (_rolledJumps.Count + 1), _rolledJumps[i]));
        placed.Sort((a, b) => a.Place.CompareTo(b.Place));

        var jumps = new List<RestRule.Jump>();
        for (var lap = 0; lap < Rounds; lap++)
        {
            foreach (var (place, jump) in placed)
                jumps.Add(JumpLimits.Describe(jump, lap * round + place, maxStrength, Pace.Trot));
        }
        return jumps;
    }

    public bool HasForks { get; private set; }

    /// <summary>What may frighten the horse in one round.</summary>
    public IReadOnlyList<ScaryThing> ScaryThingsPerRound => _scaryThings;

    /// <summary>The prediction for a Caprilli test, where gates set the pace.</summary>
    public GatePlan? Gates { get; }

    private GatePlan CreateGatePlan()
    {
        var gates = new List<(float, Pace)>();
        foreach (var gate in _course.gaitGates)
            gates.Add((gate.distanceFromStart, (Pace)(int)gate.prefab.requiredGait));
        return new GatePlan(gates, Length / Rounds, Rounds, ValueLibrary.i.gaitSpeeds);
    }

    /// <summary>
    /// The game rolls the jumps of a competition the day before. For any other course it does so at
    /// the start, so the first variant stands in for them.
    /// </summary>
    private void AddProceduralJumps(int courseIndex, int stage)
    {
        var groups = _course.obstaclesForProceduralGeneration;
        if (groups.Length == 0)
            return;

        var rolled = DataManager.i.data.competitionCourses;
        if (IsCompetition && rolled != null && courseIndex < rolled.Count)
        {
            var course = rolled[courseIndex];
            for (var i = 0; i < course.combinationIndices.Length; i++)
                AddCombination(groups[course.combinationIndices[i]].variants[course.combinationVariants[i]], stage);
            return;
        }

        foreach (var group in groups)
        {
            for (var i = 0; i < group.numOfInstancesPerCourse && group.variants.Length > 0; i++)
                AddCombination(group.variants[0], stage);
        }
    }

    private void AddCombination(CourseManager.Combination combination, int stage)
    {
        foreach (var obstacle in combination.obstacles)
        {
            if (Add(obstacle, stage) is { } jump)
                _rolledJumps.Add(jump);
        }
    }

    private void AddPath(TrackPath path)
    {
        for (var i = 0; i < Math.Min(path.Jumps.Count, path.Places.Count); i++)
            _placedJumps.Add((_span + path.Places[i], path.Jumps[i]));
        _jumps.AddRange(path.Jumps);
        foreach (var place in path.Places)
            _places.Add(_span + place);
        _span += path.Span;
        HasForks |= path.HasForks;
        _scaryThings.AddRange(path.ScaryThings);
    }

    private SidescrollerObstacle? Add(CourseManager.Obstacle obstacle, int stage)
    {
        var jump =
            obstacle.prefab != null ? obstacle.prefab
            : obstacle.prefabsPerStage is { Length: > 0 } stages ? AtStage(stages, stage)
            : null;
        if (jump != null)
            _jumps.Add(jump);
        return jump;
    }

    private static T AtStage<T>(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<T> stages, int stage)
        where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase => stages[Math.Clamp(stage, 0, stages.Length - 1)];
}
