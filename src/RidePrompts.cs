using System;
using UnityEngine;

namespace RidingPrompts;

/// <summary>Lives on the ride and passes the game's events to the session, which does the work.</summary>
public sealed class RidePrompts : MonoBehaviour
{
    /// <summary>The fork whose path the player can switch, set when the horse reaches or leaves it.</summary>
    internal static Fork? ReachedFork;

    /// <summary>How the ride ended, or null while it lasts.</summary>
    internal static string? Ending;

    /// <summary>The pace the player last asked for, and when it takes effect.</summary>
    internal static Pace PaceAskedFor;
    internal static float PaceChangeDue;

    private RideSession? _session;

    public RidePrompts(IntPtr pointer)
        : base(pointer) { }

    private void Start()
    {
        Ending = null;
        ReachedFork = null;
        PaceChangeDue = 0f;
        var tutorial = FindAnyObjectByType<SidescrollerTutorial>(FindObjectsInactive.Include);
        // The tutorial shows the same hints itself.
        if (tutorial == null || tutorial.gameObject.activeInHierarchy)
        {
            enabled = false;
            return;
        }
        _session = new RideSession(GetComponent<Sidescroller>(), tutorial);
    }

    private void Update() => _session?.Update();

    private void OnDestroy() => _session?.Close();
}
