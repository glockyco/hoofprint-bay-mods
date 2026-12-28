using System.Collections.Generic;

namespace RidingPrompts;

/// <summary>
/// A plan expects every scary thing to frighten the horse, but one that the horse has passed no longer
/// does. And something behind the horse may stop it where the plan expects room. Both matter only when the
/// horse has to go back for a run-up, so only then a new plan is made.
/// </summary>
internal sealed class PlanRenewal
{
    private readonly Course _course;
    private readonly Rider _rider;
    private readonly float _timeWeight;
    private readonly bool _isRough;
    private readonly Dictionary<(int, float), Planner> _renewed = new();

    public PlanRenewal(Course course, Rider rider, float timeWeight, bool isRough)
    {
        (_course, _rider, _timeWeight, _isRough) = (course, rider, timeWeight, isRough);
    }

    /// <summary>The plan for a horse that goes back from here, or null if the old one still holds.</summary>
    /// <param name="stopsAt">Where something has stopped the horse on its way back, or 0.</param>
    public Planner? For(float place, float stopsAt = 0f)
    {
        var left = _course.WithoutScaresBefore(place);
        if (stopsAt > 0f)
            left = left with { StopsAt = stopsAt };
        if (left == _course)
            return null;
        if (!_renewed.TryGetValue((left.Scares.Count, stopsAt), out var planner))
            _renewed[(left.Scares.Count, stopsAt)] = planner = new Planner(left, _rider, _timeWeight, _isRough);
        return planner;
    }
}
