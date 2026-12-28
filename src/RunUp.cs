namespace RidingPrompts;

/// <summary>
/// Leads a horse that stands too close to a jump, usually after a refusal: back until there is room,
/// then up to the pace of the jump. Each of the two steps happens once, so the hints do not go back
/// and forth between them.
/// </summary>
internal sealed class RunUp
{
    public enum Step
    {
        /// <summary>No run-up is needed, and the usual hints apply.</summary>
        None,
        BackUp,
        SpeedUp,

        /// <summary>The horse is on its way to the jump, and only the jump counts.</summary>
        Approach,
    }

    private const float BlockedSeconds = 2f;

    private Step _step;
    private bool _isMoving;
    private float _mostRoom;
    private float _madeRoomAt;

    /// <summary>The horse has refused the jump or got past it, so the next run-up starts anew.</summary>
    public void Reset() => _step = Step.None;

    /// <param name="room">Metres to the take-off.</param>
    /// <param name="needed">Metres the horse needs from standing to the pace of the jump.</param>
    /// <param name="target">The pace for the jump.</param>
    public Step Update(float room, float needed, Pace current, Pace target, float now)
    {
        // A horse with little confidence can stop on its way without refusing the jump.
        if (_isMoving && current <= Pace.Stand)
            _step = Step.None;

        if (_step == Step.None)
        {
            _isMoving = false;
            if (current > Pace.Stand || room >= needed)
                return Step.None;
            _step = Step.BackUp;
            _mostRoom = room;
            _madeRoomAt = now;
        }

        if (_step == Step.BackUp)
        {
            if (room > _mostRoom + 0.1f)
            {
                _mostRoom = room;
                _madeRoomAt = now;
            }
            // Another obstacle behind the horse can block its way back. Then it has to go with the
            // run-up it has.
            if (room >= needed || now >= _madeRoomAt + BlockedSeconds)
                _step = Step.SpeedUp;
        }

        if (_step is Step.SpeedUp or Step.Approach)
        {
            _isMoving |= current > Pace.Stand;
            _step = current >= target ? Step.Approach : Step.SpeedUp;
        }
        return _step;
    }
}
