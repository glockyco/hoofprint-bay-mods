using System.Collections.Generic;

namespace RidingPrompts;

/// <summary>
/// Something behind the horse may stop it where the plan expects room. That matters only when the horse has
/// to go back for a run-up, so only then a new plan is made.
/// </summary>
internal sealed class PlanRenewal
{
    private readonly Course _course;
    private readonly Rider _rider;
    private readonly float _timeWeight;
    private readonly bool _isRough;
    private readonly Dictionary<float, Planner> _renewed = new();

    public PlanRenewal(Course course, Rider rider, float timeWeight, bool isRough)
    {
        (_course, _rider, _timeWeight, _isRough) = (course, rider, timeWeight, isRough);
    }

    /// <summary>The plan for a horse that goes back, or null if the old one still holds.</summary>
    /// <param name="stopsAt">Where something has stopped the horse on its way back, or 0.</param>
    public Planner? For(float stopsAt)
    {
        if (stopsAt <= 0f)
            return null;
        if (!_renewed.TryGetValue(stopsAt, out var planner))
            _renewed[stopsAt] = planner = new Planner(_course with { StopsAt = stopsAt }, _rider, _timeWeight, _isRough);
        return planner;
    }
}
