using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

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
    private readonly RideWatch _watch;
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
    private Course _course;
    private (Fork?, bool) _fork;
    private bool _closed;

    public RideLog(Sidescroller ride, RidePlan plan, RideWatch watch)
    {
        _ride = ride;
        _plan = plan;
        _watch = watch;
        _modelStrength = ride.currentStrength;
        _course = plan.Now.Course;

        var directory = Path.Combine(BepInEx.Paths.BepInExRootPath, "RidingPrompts");
        Directory.CreateDirectory(directory);
        var name = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + ride.selectedCourse.name + ".csv";
        _file = new StreamWriter(Path.Combine(directory, name)) { AutoFlush = true };

        var horse = ride.horse.Data;
        var outlook = plan.Now.Outlook;
        var version = typeof(RideLog).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        _file.WriteLine(
            FormattableString.Invariant(
                $"# ride course={ride.selectedCourse.name} mod={version} game={Application.version} help={Plugin.Help.Value} auto_jump={DataManager.i.settings.autoJump} trust={horse.trust} strength={horse.GetStrength(true):F0} endurance={horse.GetEndurance(true):F0} exercise={horse.exercise:F0} finish_chance={outlook.FinishChance:F2} mistakes={outlook.Mistakes:F1} problem={outlook.Problem} limit={outlook.TimeLimit:F0} jumps={plan.Now.Course.Jumps.Count} too_high={outlook.JumpsTooHigh}"
            )
        );
        WriteCourse();
        _file.WriteLine("time,distance_left,jumps_left,gait,target,strength,model_strength,trust,predicted_time,slowest_frame_ms,place,correction");
    }

    /// <summary>The course itself, so that the ride can be repeated in a test.</summary>
    private void WriteCourse()
    {
        _course = _plan.Now.Course;
        foreach (var line in _course.Write().TrimEnd().Split('\n'))
            _file.WriteLine("#= " + line);
    }

    /// <summary>Notes the hint when it appears, changes or disappears.</summary>
    /// <param name="isDue">Whether a jump hint says to press now. All other hints appear when their key is due.</param>
    public void Shown(HintKind kind, bool isDue, string detail, string reason)
    {
        var isAction = kind is HintKind.Jump or HintKind.OtherPath or HintKind.Praise;
        var name = kind switch
        {
            HintKind.OtherPath => "Select",
            HintKind.KeepWithFaster => "Faster",
            HintKind.KeepWithSlower => "Slower",
            _ => kind.ToString(),
        };
        var text = isAction ? (kind == HintKind.Jump && isDue ? "Jump now" : name) : $"{name} now {detail.TrimStart(':', ' ')} {reason}";
        Shown("pace", kind == HintKind.None || isAction ? "none" : text);
        Shown("action", isAction ? text : "none");
    }

    public void NoteKeys()
    {
        NoteKey(_ride.inputRidingFaster, "Faster");
        NoteKey(_ride.inputRidingSlower, "Slower");
        NoteKey(_ride.inputRidingJump, "Jump");
        NoteKey(_ride.inputRidingSelect, "Select");
        NoteKey(_ride.inputRidingPraise, "Praise");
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
        var jump = FenceReader.Read(obstacle, 0f);
        _modelStrength -= jump.Cost((Pace)(int)gait, strength);
        var flight = jump.Try((Pace)(int)gait, strength);
        var window = flight.Key;
        var timing = seconds < window.Earliest ? "early" : seconds > window.Latest ? "late" : "good";
        Event(
            "jump",
            FormattableString.Invariant($"{timing} offset={seconds:F2} gait={gait} strength={strength:F0} window={window.Earliest:F2}..{window.Latest:F2} clears={flight.IsClean} obstacle={obstacle.name.Replace(' ', '_')}")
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

        if (RidePrompts.ReachedFork is { } fork && (fork, fork.goAlternate) != _fork)
        {
            _fork = (fork, fork.goAlternate);
            Event("fork", fork.goAlternate ? "other way" : "first way");
        }
        // The player has taken another way, or the game has revealed something new.
        if (_plan.Now.Course.Jumps != _course.Jumps)
        {
            Event("plan", "new course");
            WriteCourse();
        }

        var rate = RideRules.Rate((Pace)(int)_ride.currentGait, _ride.horse.Data.GetEndurance(true));
        _modelStrength = Mathf.Clamp(_modelStrength + rate * Time.deltaTime, 0f, _ride.currentMaxStrength);

        if (Time.time < _nextRow || _watch.SecondsSinceStart <= 0f)
            return;
        _nextRow = Time.time + 0.25f;
        if (_firstPrediction == 0f)
        {
            _firstPrediction = _plan.Now.Outlook.Seconds;
            Event("start", "");
        }
        _worstStrengthError = Math.Max(_worstStrengthError, Math.Abs(_modelStrength - _ride.currentStrength));
        _file.WriteLine(
            FormattableString.Invariant(
                $"{Time.time - _opened:F2},{_plan.Now.Course.Length - _watch.State.Place:F1},{_plan.Now.Course.Jumps.Count - _plan.Now.Course.NextJump(_watch.State.Place)},{_ride.currentGait},{_shown.GetValueOrDefault("pace", "none").Split(' ')[0]},{_ride.currentStrength:F1},{_modelStrength:F1},{_ride.horse.Data.trust},{_plan.Now.Outlook.Seconds:F1},{_slowestFrame * 1000f:F0},{_watch.State.Place:F2},{_watch.Correction:F2}"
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
                $"# summary actual_time={_watch.SecondsSinceStart:F1} first_prediction={_firstPrediction:F1} worst_strength_error={_worstStrengthError:F1} strength_left={_ride.currentStrength:F0} distance_left={_plan.Now.Course.Length - _watch.State.Place:F0} knocks={_knocks} falls={_falls} refusals={_refusals} missed_gates={_ride.missedGates.Count}"
            )
        );
        _closed = true;
        _file.Dispose();
    }

    private void Shown(string slot, string hint)
    {
        if (_closed || _shown.GetValueOrDefault(slot, "none") == hint)
            return;
        _shown[slot] = hint;
        Event("hint", slot + " " + hint);
    }

    private void NoteKey(InputActionReference input, string key)
    {
        if (input.action.WasPressedThisFrame())
            Event("key", _ride.isPaused || !_ride.allowPlayerInput ? key + " ignored" : key);
    }

    private void NoteMistakes(string kind, ref int known, int count)
    {
        if (count > known)
            Event(kind, "");
        known = count;
    }
}
