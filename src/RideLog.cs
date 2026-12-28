using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace RidingPrompts;

/// <summary>
/// Records a ride next to what the plan predicted for it, to find out where the plan is wrong. The
/// modelled strength follows the paces and jumps that were really ridden, so its error comes from
/// the strength model alone. The predicted time can only be judged at the end.
/// </summary>
internal sealed class RideLog
{
    private readonly Sidescroller _ride;
    private readonly RidePlan _plan;
    private readonly StringBuilder _rows = new("time,distance_left,jumps_left,gait,target,strength,model_strength,predicted_time\n");
    private readonly StringBuilder _jumps = new();
    private float _modelStrength;
    private float _firstPrediction;
    private float _worstStrengthError;
    private float _nextRow;
    private bool _saved;

    public RideLog(Sidescroller ride, RidePlan plan)
    {
        _ride = ride;
        _plan = plan;
        _modelStrength = ride.currentStrength;
    }

    /// <param name="seconds">Seconds after the game's own take-off point. Negative when the jump came early.</param>
    public void AddJump(SidescrollerObstacle obstacle, float seconds)
    {
        var strength = _modelStrength;
        _modelStrength -= JumpLimits.Cost(obstacle, _ride.currentGait, strength);
        var index = _ride.currentCourseObstacles.IndexOf(obstacle);
        _jumps.AppendLine(
            FormattableString.Invariant(
                $"# jump {_plan.Elapsed:F1} {obstacle.name.Replace(' ', '_')} index={index} gait={_ride.currentGait} offset={seconds:F2} strength={strength:F0}"
            )
        );
    }

    public void Update()
    {
        if (_saved)
            return;
        if (_ride.courseFinished)
        {
            Save();
            return;
        }

        var rate = PaceModel.Rate((Pace)(int)_ride.currentGait, _ride.horse.Data.GetEndurance(true));
        _modelStrength = Mathf.Clamp(_modelStrength + rate * Time.deltaTime, 0f, _ride.currentMaxStrength);

        if (Time.time < _nextRow || _plan.Elapsed <= 0f)
            return;
        _nextRow = Time.time + 0.25f;
        if (_firstPrediction == 0f)
            _firstPrediction = _plan.PlannedTime;
        _worstStrengthError = Math.Max(_worstStrengthError, Math.Abs(_modelStrength - _ride.currentStrength));
        _rows.AppendLine(
            FormattableString.Invariant(
                $"{_plan.Elapsed:F2},{_plan.DistanceLeft:F1},{_plan.JumpsLeft},{_ride.currentGait},{_plan.Target},{_ride.currentStrength:F1},{_modelStrength:F1},{_plan.PlannedTime:F1}"
            )
        );
    }

    private void Save()
    {
        _saved = true;
        var directory = Path.Combine(BepInEx.Paths.BepInExRootPath, "RidingPrompts");
        Directory.CreateDirectory(directory);
        var name = _ride.selectedCourse.name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        _rows.Append(_jumps);
        _rows.AppendLine($"# failed knocks={string.Join(",", _ride.knocks.ToArray())} falls={string.Join(",", _ride.falls.ToArray())}");
        _rows.AppendLine(
            FormattableString.Invariant(
                $"# actual_time={_plan.Elapsed:F1} first_prediction={_firstPrediction:F1} limit={_plan.Outlook.TimeLimit:F0} worst_strength_error={_worstStrengthError:F1} jumps={_plan.Jumps} placed={_ride.currentCourseObstacles.Count} too_high={_plan.Outlook.JumpsTooHigh} knocks={_ride.knocks.Count} refusals={_ride.refusals.Count} falls={_ride.falls.Count}"
            )
        );
        File.WriteAllText(Path.Combine(directory, name + ".csv"), _rows.ToString());
    }
}
