using System;
using UnityEngine;

namespace RidingPrompts;

/// <summary>Highlights the correction button that fixes each of the student's posture errors.</summary>
public sealed class LessonPrompts : MonoBehaviour
{
    private static readonly Color HighlightColor = new(1f, 0.72f, 0.25f);

    private RidingLesson _lesson = null!;

    public LessonPrompts(IntPtr pointer)
        : base(pointer) { }

    private void Awake() => _lesson = GetComponent<RidingLesson>();

    private void Update()
    {
        var lesson = _lesson.chosenLesson;
        if (lesson == null)
            return;

        var show = Plugin.Lessons.Value && Plugin.Help.Value != HelpLevel.Off && _lesson.running && !_lesson.isPaused;
        // Prompt before the error reaches the threshold from which the game counts it as wrong.
        var threshold = lesson.correctVsWrongThreshold * 0.5f;
        var pulse = 1.1f + 0.08f * Mathf.Sin(Time.time * 10f);

        // The buttons come in pairs per RiderError: the negative direction, then the positive one.
        for (var i = 0; i < _lesson.playerInputButtons.Length; i++)
        {
            var error = _lesson.errorIntensities[i / 2];
            var needed = show && (i % 2 == 0 ? error > threshold : error < -threshold);
            var button = _lesson.playerInputButtons[i];
            button.image.color = needed ? HighlightColor : Color.white;
            button.transform.localScale = Vector3.one * (needed ? pulse : 1f);
        }
    }
}
