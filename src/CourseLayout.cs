using System;
using System.Collections.Generic;

namespace RidingPrompts;

/// <summary>
/// The track and everything on it, read from the course itself. It is complete before a ride starts, so
/// the lists for horses and courses and the ride all plan with the same data.
/// </summary>
internal sealed class CourseLayout
{
    /// <summary>The share of its strength that a horse has left at a fork, more or less.</summary>
    private const float UsualShare = 0.6f;

    private readonly CourseManager.Course _course;
    private readonly List<Jump> _jumps = new();
    private readonly List<float> _onBar = new();
    private readonly List<SidescrollerObstacle> _rolled = new();
    private readonly List<Scare> _scares = new();
    private readonly List<IReadOnlyDictionary<int, bool>> _choices = new();
    private readonly bool _isCompetition;
    private readonly float _roundLength;
    private readonly float _length;
    private readonly bool _hasForks;

    /// <param name="horse">The horse to choose the better path for at each fork.</param>
    /// <param name="order">The order of the course's random sections, once the ride has rolled it.</param>
    /// <param name="made">The choices the player has made at forks, by round and by the fork's prefab.</param>
    public CourseLayout(
        CourseManager.Course course,
        CourseType type,
        int courseIndex,
        HorseData horse,
        RandomizedOrderCourseData? order = null,
        IReadOnlyDictionary<(int Round, int Fork), bool>? made = null
    )
    {
        _course = course;
        _isCompetition = type == CourseType.COMPETITION;

        var stage = DataManager.i.data.buildings[(int)BuildingType.RIDING_ARENA].stage;
        var arena = ArenaOf(course, stage)!;
        // The bar counts the longer way of a fork. GetLength fails for such a course.
        _roundLength = arena.GetMinAndMaxLength().y;
        LengthOnBar = _roundLength * course.numRounds;

        RollJumps(courseIndex, stage);
        var rider = RidePlan.RiderOf(horse);
        var needs = new PathNeeds(rider, UsualShare * rider.MaxStrength, TimeLimit > 0f);
        for (var round = 0; round < course.numRounds; round++)
        {
            foreach (var obstacle in course.obstacles)
            {
                if (PrefabOf(obstacle, stage) is { } prefab)
                    AddJump(prefab, _length + obstacle.distanceFromStart, round * _roundLength + obstacle.distanceFromStart);
            }
            foreach (var thing in course.scaryThings)
                AddScary(thing.prefab, _length + thing.distanceFromStart);

            var madeInRound = MadeIn(round, made);
            var choices = new Dictionary<int, bool>();
            var (covered, onBar) = (0f, 0f);
            foreach (var start in Sections(arena, order))
            {
                var path = TrackPath.Best(start, needs, madeInRound);
                foreach (var (obstacle, place, placeOnBar) in path.Jumps)
                    AddJump(obstacle, _length + covered + place, round * _roundLength + onBar + placeOnBar);
                foreach (var (thing, place) in path.ScaryThings)
                    AddScary(thing, _length + covered + place);
                foreach (var (fork, alternate) in path.Choices)
                    choices[fork] = alternate;
                covered += path.Length;
                onBar += path.Span;
                _hasForks |= path.HasForks;
            }
            _choices.Add(choices);
            _length += _hasForks ? covered : _roundLength;
        }
    }

    /// <summary>Whether the listed course has a track yet. The arena courses have none until the riding arena is built.</summary>
    public static bool IsBuilt(int courseIndex) =>
        ArenaOf(CourseManager.i.GetCoursesForCurrentlySelectedType()[courseIndex], DataManager.i.data.buildings[(int)BuildingType.RIDING_ARENA].stage) != null;

    /// <summary>The course the player has selected at the given position in the current list.</summary>
    public static CourseLayout OfListed(int courseIndex, HorseData horse) =>
        new(CourseManager.i.GetCoursesForCurrentlySelectedType()[courseIndex], DataManager.i.currentlySelectedCourseType, courseIndex, horse);

    /// <summary>The length of the whole ride on the game's progress bar.</summary>
    public float LengthOnBar { get; }

    public float TimeLimit => _course.TimeLimit;

    /// <summary>The way the plan takes at a fork, or null for an unknown fork.</summary>
    public bool? Choice(int round, int fork) => round < _choices.Count && _choices[round].TryGetValue(fork, out var alternate) ? alternate : null;

    /// <summary>The course as the planner needs it.</summary>
    /// <param name="placed">
    /// The jumps of a rolled course with their places in the first round, once the game has placed them.
    /// Before that they are spread evenly.
    /// </param>
    /// <param name="drawnGates">The paces that the game has drawn so far for gates without a fixed one, by number.</param>
    public Course Describe(IReadOnlyList<(SidescrollerObstacle Obstacle, float Place)>? placed = null, IReadOnlyDictionary<int, Pace>? drawnGates = null)
    {
        var jumps = new List<Jump>(_jumps);
        for (var round = 0; round < _course.numRounds; round++)
        {
            for (var i = 0; placed == null && i < _rolled.Count; i++)
                jumps.Add(FenceReader.Read(_rolled[i], _roundLength * (round + (i + 1f) / (_rolled.Count + 1f))));
            for (var i = 0; placed != null && i < placed.Count; i++)
                jumps.Add(FenceReader.Read(placed[i].Obstacle, _roundLength * round + placed[i].Place));
        }
        jumps.Sort((a, b) => a.Place.CompareTo(b.Place));

        var gates = new List<Gate>();
        for (var round = 0; round < _course.numRounds; round++)
        {
            // A gate counts when the horse's front legs reach it.
            for (var i = 0; i < _course.gaitGates.Length; i++)
            {
                var number = round * _course.gaitGates.Length + i;
                if (HasFixedPace(i) || drawnGates?.ContainsKey(number) == true)
                    gates.Add(new Gate(GatePlace(number), HasFixedPace(i) ? (Pace)(int)_course.gaitGates[i].prefab.requiredGait : drawnGates![number]));
            }
        }
        gates.Sort((a, b) => a.Place.CompareTo(b.Place));

        var goal =
            _isCompetition ? PaceGoal.Fastest
            : TimeLimit > 0f ? PaceGoal.WithinLimit
            : PaceGoal.Free;
        var fastest = _course.mode == SidescrollerMode.WALKING ? Pace.Canter : Pace.Gallop;
        return new Course(_length, goal, TimeLimit, jumps, gates, _scares, fastest, _course.isEquitation);
    }

    /// <summary>The gate at a place whose pace is drawn only when the horse gets near it, by its number in the ride, or null.</summary>
    public int? DrawnGateAt(float place)
    {
        for (var number = 0; number < _course.numRounds * _course.gaitGates.Length; number++)
        {
            if (Math.Abs(GatePlace(number) - place) < 2f)
                return HasFixedPace(number % _course.gaitGates.Length) ? null : number;
        }
        return null;
    }

    private bool HasFixedPace(int gate) => _course.gaitGates[gate].prefab is var prefab && !prefab.randomizeGait && prefab.requiredGait >= Gait.STAND;

    private float GatePlace(int number) =>
        _roundLength * (number / _course.gaitGates.Length) + _course.gaitGates[number % _course.gaitGates.Length].distanceFromStart - 0.62f;

    /// <summary>Where the jumps of the ride are on the progress bar.</summary>
    public JumpMap MapJumps(IReadOnlyList<(SidescrollerObstacle Obstacle, float Place)> placed)
    {
        var places = new List<float>(_onBar);
        for (var round = 0; round < _course.numRounds; round++)
        {
            foreach (var (_, place) in placed)
                places.Add(round * _roundLength + place);
        }
        return new JumpMap(places, _hasForks);
    }

    private static IReadOnlyDictionary<int, bool>? MadeIn(int round, IReadOnlyDictionary<(int Round, int Fork), bool>? made)
    {
        if (made == null)
            return null;
        var inRound = new Dictionary<int, bool>();
        foreach (var ((madeRound, fork), alternate) in made)
        {
            if (madeRound == round)
                inRound[fork] = alternate;
        }
        return inRound;
    }

    private static IEnumerable<SidescrollerGroundElement> Sections(SidescrollerArena arena, RandomizedOrderCourseData? order)
    {
        yield return arena.startElement;
        for (var i = 0; i < arena.randomOrderElements.Length; i++)
            yield return arena.randomOrderElements[order?.order is { } rolled && i < rolled.Length ? rolled[i] : i];
    }

    private void AddJump(SidescrollerObstacle obstacle, float place, float onBar)
    {
        _jumps.Add(FenceReader.Read(obstacle, place));
        _onBar.Add(onBar);
    }

    private void AddScary(ScaryThing thing, float place) =>
        _scares.Add(new Scare(place, thing.scariness, thing.thresholdOffset));

    /// <summary>
    /// The game rolls the jumps of a competition the day before. For any other course it does so at
    /// the start, so the first variant stands in for them.
    /// </summary>
    private void RollJumps(int courseIndex, int stage)
    {
        var groups = _course.obstaclesForProceduralGeneration;
        if (groups.Length == 0)
            return;

        var rolled = DataManager.i.data.competitionCourses;
        if (_isCompetition && rolled != null && courseIndex < rolled.Count)
        {
            var course = rolled[courseIndex];
            for (var i = 0; i < course.combinationIndices.Length; i++)
                Roll(groups[course.combinationIndices[i]].variants[course.combinationVariants[i]], stage);
            return;
        }

        foreach (var group in groups)
        {
            for (var i = 0; i < group.numOfInstancesPerCourse && group.variants.Length > 0; i++)
                Roll(group.variants[0], stage);
        }
    }

    private void Roll(CourseManager.Combination combination, int stage)
    {
        foreach (var obstacle in combination.obstacles)
        {
            if (PrefabOf(obstacle, stage) is { } prefab)
                _rolled.Add(prefab);
        }
    }

    private static SidescrollerArena? ArenaOf(CourseManager.Course course, int stage) =>
        course.arena != null ? course.arena : AtStage(course.arenasPerStage, stage);

    private static SidescrollerObstacle? PrefabOf(CourseManager.Obstacle obstacle, int stage) =>
        obstacle.prefab != null ? obstacle.prefab
        : obstacle.prefabsPerStage is { Length: > 0 } stages ? AtStage(stages, stage)
        : null;

    private static T AtStage<T>(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<T> stages, int stage)
        where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase => stages[Math.Clamp(stage, 0, stages.Length - 1)];
}
