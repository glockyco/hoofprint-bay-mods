using System.Collections.Generic;

namespace RidingPrompts;

/// <summary>
/// A plan expects every scary thing to frighten the horse, but one that the horse has passed no longer
/// does. That matters only when the horse has to go back for a run-up, so only then a new plan is made.
/// </summary>
internal sealed class PlanRenewal
{
    private readonly Course _course;
    private readonly Rider _rider;
    private readonly float _timeWeight;
    private readonly bool _isRough;
    private readonly Dictionary<int, Planner> _renewed = new();

    public PlanRenewal(Course course, Rider rider, float timeWeight, bool isRough)
    {
        (_course, _rider, _timeWeight, _isRough) = (course, rider, timeWeight, isRough);
    }

    /// <summary>The plan for a horse that goes back from here, or null if the old one still holds.</summary>
    public Planner? For(float place)
    {
        var left = _course.WithoutScaresBefore(place);
        if (left == _course)
            return null;
        if (!_renewed.TryGetValue(left.Scares.Count, out var planner))
            _renewed[left.Scares.Count] = planner = new Planner(left, _rider, _timeWeight, _isRough);
        return planner;
    }
}
