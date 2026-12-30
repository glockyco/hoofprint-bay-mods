using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GroomingHints;

/// <summary>One of the four grooming tools, and the places on the mare and her foal that it still has to clean.</summary>
internal sealed class GroomingTool
{
    public GroomingTool(StableBrush brush) => Brush = brush;

    public StableBrush Brush { get; }

    public bool IsInHand => DataManager.i.objectInHand == Brush.gameObject;

    /// <summary>How large a light on one of its spots should be. The spots in a hoof are small and close together.</summary>
    public float LightSize => Brush.influencedDirtType == DirtType.HOOF ? 0.33f : 0.55f;

    /// <summary>The places to clean. A hoof can also hide a lost thing, which the player should find without help.</summary>
    public List<Collider2D> PlacesLeft() => PlacesLeft(Brush.horse).Concat(PlacesLeft(Brush.foal)).ToList();

    private IEnumerable<Collider2D> PlacesLeft(StableHorse? horse)
    {
        // Without a foal, its place in the stable has no data.
        var data = horse?.data;
        if (data == null)
            return Enumerable.Empty<Collider2D>();
        var (dirty, places) = Brush.influencedDirtType switch
        {
            DirtType.HOOF => (data.hoofDirts, horse!.hoofDirts.ToArray()),
            DirtType.BODY_DIRT => (data.bodyDirts, horse!.bodyDirtLocations.ToArray()),
            DirtType.BODY_ROUGH_FUR => (data.bodyRoughFurs, horse!.bodyDirtLocations.ToArray()),
            _ => (data.maneAndTailDirts, horse!.maneDirts.Concat(horse.tailDirts).ToArray()),
        };
        return GroomingHints.Spots.Left(dirty.ToArray(), places.Length).Select(spot => places[spot]);
    }
}
