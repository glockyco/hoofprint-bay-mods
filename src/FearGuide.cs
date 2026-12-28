namespace RidingPrompts;

/// <summary>
/// What helps with a scary thing. A worried horse can walk past it, but a panicking one cannot. While
/// there is a distance at which it would panic, the horse has to stop where it is only curious and get
/// praise there, because praise no longer helps once it is worried.
/// </summary>
internal static class FearGuide
{
    /// <returns>Whether only this counts now, with the key that helps and the reason.</returns>
    public static (bool IsScared, HintKind Hint, string Reason) Look(Sidescroller ride)
    {
        var horse = ride.horse;
        var thing = horse.currentlyScaryThing;
        if (thing == null || !thing.isActive || thing.area is not (Area.Notice or Area.Worry or Area.Overwhelming))
            return default;
        // A horse that does not panic walks past, at the pace that the plan already allows for.
        if (Fright.PanicDistance(thing, horse.Data.trust) <= 0f)
            return ride.currentGait < Gait.WALK ? (true, HintKind.Faster, Texts.WalkPast) : default;
        if (thing.area != Area.Notice)
            return (true, HintKind.BackUp, Texts.TooClose);

        var distance = thing.transform.position.x - thing.thresholdWorry - horse.transform.position.x;
        if (ride.currentGait > Gait.STAND && distance < 1f)
            return (true, HintKind.Slower, Texts.StopBeforeWorried);
        if (horse.mood != Mood.CURIOUS)
            return default;
        // Praise calms the horse once per second. Until then it has to wait where it is.
        return (true, horse.coroutineRelaxActive ? HintKind.None : HintKind.Praise, "");
    }
}
