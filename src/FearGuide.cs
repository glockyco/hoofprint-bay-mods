using System;

namespace RidingPrompts;

/// <summary>What the rider can do about a scary thing now.</summary>
/// <param name="IsScared">Only this counts now, even if there is nothing to press.</param>
/// <param name="Balks">The horse ignores all keys for a moment.</param>
internal readonly record struct FearAdvice(bool IsScared, HintKind Hint, string Reason, bool Balks = false);

/// <summary>
/// What helps with a scary thing. A worried horse can walk past it, but a panicking one cannot. While
/// there is a distance at which it would panic, the horse has to stop where it is only curious and get
/// praise there, because praise no longer helps once it is worried. Every key for more speed adds
/// stress near the thing, and a horse with too much of it bolts, so it has to go back in time.
/// </summary>
internal sealed class FearGuide
{
    /// <summary>This close to the thing going on is quicker than going back.</summary>
    private const float NearlyPast = 1f;

    private bool _isCalming;

    public FearAdvice Look(Sidescroller ride)
    {
        var horse = ride.horse;
        // The game marks a horse that balks or refuses as jumping, although it stands.
        if (ride.isJumping && ride.currentGait <= Gait.STAND)
            return new(true, HintKind.None, "", Balks: true);

        var thing = horse.currentlyScaryThing;
        var isNear = thing != null && thing.isActive && thing.area is Area.Notice or Area.Worry or Area.Overwhelming;
        if (horse.stressLevel <= SimulatedFear.CalmStress)
            _isCalming = false;
        else if (isNear && horse.stressLevel >= SimulatedFear.TooMuchStress && Distance(ride, 0f) > NearlyPast)
            _isCalming = true;
        if (_isCalming)
            return isNear ? new(true, HintKind.BackUp, Texts.CalmItDown) : CalmDown(ride);
        if (!isNear)
            return default;

        // A horse that does not panic walks past, at the pace that the plan already allows for.
        var scare = new Scare(0f, thing!.scariness, thing.thresholdOffset);
        if (scare.PanicDistance(horse.Data.trust) <= 0f)
            return ride.currentGait < Gait.WALK ? new(true, HintKind.Faster, Texts.WalkPast) : default;
        if (thing.area != Area.Notice)
            return new(true, HintKind.BackUp, Texts.TooClose);

        if (ride.currentGait > Gait.STAND && Distance(ride, thing.thresholdWorry) < 1f)
            return new(true, HintKind.Slower, Texts.StopBeforeWorried);
        if (horse.mood != Mood.CURIOUS)
            return default;
        // Praise calms the horse once per second. Until then it has to wait where it is.
        return new(true, horse.coroutineRelaxActive ? HintKind.None : HintKind.Praise, "");
    }

    /// <summary>Away from the thing the stress fades, and faster with praise.</summary>
    private static FearAdvice CalmDown(Sidescroller ride) =>
        ride.currentGait <= Gait.STAND ? new(true, ride.horse.mood == Mood.NORMAL ? HintKind.Praise : HintKind.None, Texts.CalmItDown) : default;

    /// <summary>Metres until this far before the thing.</summary>
    private static float Distance(Sidescroller ride, float before) =>
        ride.horse.currentlyScaryThing.transform.position.x - before - ride.horse.transform.position.x;
}
