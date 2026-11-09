using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Single source of truth for in-game time (0-24h).
/// Story code controls the clock; sky, NPC schedules and UI read from it.
/// </summary>
public class GameClock : MonoBehaviour
{
    public static GameClock I { get; private set; }

    /// <summary>Fired whenever the clock crosses a whole hour. Argument is the new hour (0-23).</summary>
    public static event Action<int> OnHourPassed;

    [Range(0f, 24f)] public float hour = 7f;      // Starting time of day
    public bool flowing = false;                   // Whether time advances on its own
    public float gameMinutesPerSecond = 1f;        // Flow speed: game minutes per real second

    int lastHour;

    void Awake()
    {
        I = this;
        lastHour = (int)hour;
    }

    void Update()
    {
        if (flowing) Advance(gameMinutesPerSecond / 60f * Time.deltaTime);
    }

    void Advance(float hours)
    {
        hour = (hour + hours) % 24f;
        if ((int)hour != lastHour)
        {
            lastHour = (int)hour;
            OnHourPassed?.Invoke(lastHour);
        }
    }

    /// <summary>
    /// Smoothly jump forward to the target hour over the given seconds.
    /// Time only moves forward; jumping to an earlier hour wraps past midnight.
    /// </summary>
    public void JumpTo(float targetHour, float seconds = 4f)
    {
        StopAllCoroutines();
        float delta = (targetHour - hour + 24f) % 24f;
        if (seconds <= 0f) { Advance(delta); return; }
        StartCoroutine(JumpRoutine(delta, seconds));
    }

    IEnumerator JumpRoutine(float delta, float seconds)
    {
        bool wasFlowing = flowing;
        flowing = false;                           // Pause natural flow during the jump
        float t = 0f, done = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / seconds);
            float eased = Mathf.SmoothStep(0f, 1f, t) * delta;
            Advance(eased - done);
            done = eased;
            yield return null;
        }
        flowing = wasFlowing;
    }

    /// <summary>Start continuous time flow at the given speed.</summary>
    public void StartFlow(float minutesPerSecond)
    {
        gameMinutesPerSecond = minutesPerSecond;
        flowing = true;
    }

    /// <summary>Stop continuous time flow.</summary>
    public void StopFlow() => flowing = false;
}
