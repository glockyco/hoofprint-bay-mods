using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace RidingPrompts;

/// <summary>
/// Records what the player saw and pressed during a ride, next to what the plan predicted for it.
/// tools/ride_report.py sums the files up. Every line is written at once, so a ride that ends with a
/// crash or a closed game is kept as well. All times are seconds since the ride screen opened.
/// </summary>
internal sealed class RideLog
{
    private readonly Sidescroller _ride;
    private readonly RidePlan _plan;
    private readonly StreamWriter _file;
    private readonly float _opened = Time.time;
    private readonly Dictionary<string, string> _shown = new();

    /// <summary>
    /// The strength model fed with the paces and jumps that were really ridden, so its error comes
    /// from the model alone.
    /// </summary>
    private float _modelStrength;
    private float _worstStrengthError;
    private float _firstPrediction;
    private float _nextRow;
    private float _slowestFrame;
    private int _knocks;
    private int _falls;
    private int _refusals;
    private bool _closed;

    public RideLog(Sidescroller ride, RidePlan plan)
    {
        _ride = ride;
        _plan = plan;
        _modelStrength = ride.currentStrength;

        var directory = Path.Combine(BepInEx.Paths.BepInExRootPath, "RidingPrompts");
        Directory.CreateDirectory(directory);
        var name = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + ride.selectedCourse.name + ".csv";
        _file = new StreamWriter(Path.Combine(directory, name)) { AutoFlush = true };

        var horse = ride.horse.Data;
        var version = typeof(RideLog).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        _file.WriteLine(
            FormattableString.Invariant(
                $"# ride course={ride.selectedCourse.name} mod={version} game={Application.version} help={Plugin.Help.Value} auto_jump={DataManager.i.settings.autoJump} trust={horse.trust} strength={horse.GetStrength(true):F0} endurance={horse.GetEndurance(true):F0} exercise={horse.exercise:F0} finish_chance={plan.Outlook.FinishChance:F2} problem={plan.Outlook.Problem} limit={plan.Outlook.TimeLimit:F0} jumps={plan.Jumps} too_high={plan.Outlook.JumpsTooHigh}"
            )
        );
        _file.WriteLine("time,distance_left,jumps_left,gait,target,strength,model_strength,trust,predicted_time,slowest_frame_ms");
    }

    /// <summary>Notes a hint when it appears, changes or disappears.</summary>
    /// <param name="slot">The place on the screen, because one hint of each kind can be visible at a time.</param>
    public void Shown(string slot, string hint)
    {
        if (_closed || _shown.GetValueOrDefault(slot, "none") == hint)
            return;
        _shown[slot] = hint;
        Event("hint", slot + " " + hint);
    }

    public void Event(string kind, string detail)
    {
        if (!_closed)
            _file.WriteLine(FormattableString.Invariant($"# {Time.time - _opened:F2} {kind} {detail}"));
    }

    /// <param name="seconds">Seconds after the game's own take-off point. Negative when the jump came early.</param>
    public void AddJump(SidescrollerObstacle obstacle, float seconds)
    {
        var strength = _modelStrength;
        var gait = _ride.currentGait;
        _modelStrength -= JumpLimits.Cost(obstacle, gait, strength);
        var window = JumpWindow.For(obstacle.name, (Pace)(int)gait);
        var timing = seconds < window.Earliest ? "early" : seconds > window.Latest ? "late" : "good";
        Event(
            "jump",
            FormattableString.Invariant($"{timing} offset={seconds:F2} gait={gait} strength={strength:F0} window={window.Earliest:F2}..{window.Latest:F2} obstacle={obstacle.name.Replace(' ', '_')}")
        );
    }

    public void Update()
    {
        if (_closed)
            return;
        NoteMistakes("knock", ref _knocks, _ride.knocks.Count);
        NoteMistakes("fall", ref _falls, _ride.falls.Count);
        NoteMistakes("refusal", ref _refusals, _ride.refusals.Count);
        _slowestFrame = Math.Max(_slowestFrame, Time.unscaledDeltaTime);
        if (_ride.courseFinished)
            return;

        var rate = PaceModel.Rate((Pace)(int)_ride.currentGait, _ride.horse.Data.GetEndurance(true));
        _modelStrength = Mathf.Clamp(_modelStrength + rate * Time.deltaTime, 0f, _ride.currentMaxStrength);

        if (Time.time < _nextRow || _plan.Elapsed <= 0f)
            return;
        _nextRow = Time.time + 0.25f;
        if (_firstPrediction == 0f)
        {
            _firstPrediction = _plan.PlannedTime;
            Event("start", "");
        }
        _worstStrengthError = Math.Max(_worstStrengthError, Math.Abs(_modelStrength - _ride.currentStrength));
        _file.WriteLine(
            FormattableString.Invariant(
                $"{Time.time - _opened:F2},{_plan.DistanceLeft:F1},{_plan.JumpsLeft},{_ride.currentGait},{_plan.Target},{_ride.currentStrength:F1},{_modelStrength:F1},{_ride.horse.Data.trust},{_plan.PlannedTime:F1},{_slowestFrame * 1000f:F0}"
            )
        );
        _slowestFrame = 0f;
    }

    /// <param name="ending">The game's reason when the ride failed, "finished", or "left" when the player went away.</param>
    public void Close(string ending)
    {
        if (_closed)
            return;
        _shown.Clear();
        Event("end", ending);
        _file.WriteLine(
            FormattableString.Invariant(
                $"# summary actual_time={_plan.Elapsed:F1} first_prediction={_firstPrediction:F1} worst_strength_error={_worstStrengthError:F1} strength_left={_ride.currentStrength:F0} distance_left={_plan.DistanceLeft:F0} knocks={_knocks} falls={_falls} refusals={_refusals} missed_gates={_ride.missedGates.Count}"
            )
        );
        _closed = true;
        _file.Dispose();
    }

    private void NoteMistakes(string kind, ref int known, int count)
    {
        if (count > known)
            Event(kind, "");
        known = count;
    }
}
