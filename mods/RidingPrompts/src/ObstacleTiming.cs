using System.Collections.Generic;
using UnityEngine;

namespace RidingPrompts;

/// <summary>
/// Finds the take-off points the game itself uses. Each obstacle has one trigger for walk, trot and
/// canter and one for gallop. Auto-jump jumps when the horse touches the trigger for its pace.
/// </summary>
internal sealed class ObstacleTiming
{
    /// <summary>World-space distances from the obstacle's origin to the left edge of each trigger.</summary>
    private readonly record struct Offsets(float WalkToCanter, float Gallop, float Refusal);

    private readonly Dictionary<int, Offsets> _offsets = new();
    private readonly Transform _horse;
    private readonly float _horseFront;

    public ObstacleTiming(SidescrollerHorse horse)
    {
        _horse = horse.transform;
        _horseFront = Edges(horse.colliderFrontLegs)?.Right - _horse.position.x ?? 0f;
    }

    public float HorseFront => _horse.position.x + _horseFront;

    /// <summary>Distance from the horse to the take-off point. Negative once it has passed it.</summary>
    public float DistanceToTakeOff(SidescrollerObstacle obstacle, Gait gait)
    {
        var offsets = Get(obstacle);
        return obstacle.transform.position.x + (gait >= Gait.GALLOP ? offsets.Gallop : offsets.WalkToCanter) - HorseFront;
    }

    /// <summary>Distance from the horse to the point where it refuses the obstacle.</summary>
    public float DistanceToRefusal(SidescrollerObstacle obstacle) =>
        obstacle.transform.position.x + Get(obstacle).Refusal - HorseFront;

    private Offsets Get(SidescrollerObstacle obstacle)
    {
        var id = obstacle.GetInstanceID();
        if (_offsets.TryGetValue(id, out var offsets))
            return offsets;

        float walkToCanter = 0f, gallop = 0f, refusal = 0f;
        foreach (var collider in obstacle.GetComponentsInChildren<Collider2D>())
        {
            var tag = collider.tag;
            if (tag is not ("JumpoffWTC" or "JumpoffGallop" or "Refusal") || Edges(collider) is not { } edges)
                continue;
            var offset = edges.Left - obstacle.transform.position.x;
            if (tag == "JumpoffWTC")
                walkToCanter = offset;
            else if (tag == "JumpoffGallop")
                gallop = offset;
            else
                refusal = offset;
        }

        return _offsets[id] = new Offsets(walkToCanter, gallop, refusal);
    }

    /// <summary>
    /// Finds a box collider's extent. The game's build has no Collider2D.bounds, so the width comes
    /// from the collider's mesh. The mesh's position lags behind for an obstacle that was just
    /// placed, so the centre comes from the transform.
    /// </summary>
    private static (float Left, float Right)? Edges(Collider2D collider)
    {
        var mesh = collider.CreateMesh(true, true);
        if (mesh == null)
            return null;
        var halfWidth = mesh.bounds.extents.x;
        Object.Destroy(mesh);
        var centre = collider.transform.TransformPoint(collider.offset).x;
        return (centre - halfWidth, centre + halfWidth);
    }
}
