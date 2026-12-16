// RuleLog.cs - debug logging for the pure code, which also runs in the unit tests without the game.

using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace BoatStoolChests.Core;

/// <summary>
///     Debug logging for the pure code (Core and the features' Domain): PROJECT_RULES 8 "every method logs". The pure
///     code is also compiled into the unit tests, which run without the game, BepInEx or KydlCore, so it cannot call
///     ModLog itself. Plugin.Awake connects this
///     to ModLog (Sink / DebugOn);
///     in the unit tests nothing is connected and every call does nothing.
/// </summary>
public static class RuleLog
{
    /// <summary>Seconds between two status lines of one key: the usual pace of per-call and per-frame lines.</summary>
    internal const double StatusSeconds = 2d;

    /// <summary>Seconds between two detail lines of one key (ToString and other chatty helpers).</summary>
    internal const double DetailSeconds = 5d;

    /// <summary>Seconds between two lines of code that runs every frame.</summary>
    internal const double FrameSeconds = 0.5d;

    /// <summary>Seconds between two lines of the busiest per-frame status key.</summary>
    internal const double FastFrameSeconds = 0.25d;

    /// <summary>The longest text <see cref="Shown" /> returns before it cuts the value.</summary>
    internal const int MaxShownLength = 160;

    /// <summary>Log lines show small lengths in centimetres: metres times this.</summary>
    internal const float CentimetresPerMetre = 100f;

    private const double MillisecondsPerSecond = 1000d;
    private static readonly Dictionary<string, long> LastWritten = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    /// <summary>Where the lines go (ModLog.Verbose in the game; null in the unit tests).</summary>
    public static Action<string> Sink { get; set; }

    /// <summary>Whether debug logging is on ([DebugLog] Enable in the game; null = off).</summary>
    public static Func<bool> DebugOn { get; set; }

    /// <summary>
    ///     True when a line would be written: callers check it before building the text, so a game with debug logging
    ///     off pays nothing.
    /// </summary>
    public static bool On => Sink != null && DebugOn != null && DebugOn();

    /// <summary>
    ///     Same as <see cref="On" /> as a method call, so mutation testing can leave the log guard out (quality.json
    ///     ignoreMethods: Stryker skips method calls, not properties; GunPowdered D-133).
    /// </summary>
    public static bool IsOn()
    {
        return On;
    }

    /// <summary>
    ///     True when <see cref="Every" /> would write a line for this key now (nothing is recorded): per-frame code
    ///     asks first and builds the text only then (PROJECT_RULES 38).
    /// </summary>
    public static bool Due(string key, double seconds)
    {
        bool due = On;
        if (due)
        {
            lock (LastWritten)
            {
                due = !LastWritten.TryGetValue(key, out long last) ||
                      Clock.ElapsedMilliseconds - last >= seconds * MillisecondsPerSecond;
            }
        }

        return due;
    }

    /// <summary>Writes the line when debug logging is on.</summary>
    public static void Verbose(string message)
    {
        if (On)
        {
            Sink(message);
        }
    }

    /// <summary>
    ///     Writes the line at most once per <paramref name="seconds" /> for this key (code that runs every frame).
    ///     Expected outcome: true when written.
    /// </summary>
    public static bool Every(string key, double seconds, string message)
    {
        bool written = false;
        if (On)
        {
            long now = Clock.ElapsedMilliseconds;
            lock (LastWritten)
            {
                bool tooSoon = LastWritten.TryGetValue(key, out long last) &&
                               now - last < seconds * MillisecondsPerSecond;
                if (!tooSoon)
                {
                    LastWritten[key] = now;
                    written = true;
                }
            }

            if (written)
            {
                Sink(message);
            }
        }

        return written;
    }

    /// <summary>
    ///     A value as one short log text: line breaks become " | ", at most 160 characters (then "... (N chars)"), and
    ///     "CHECK OFF" is written "CHECK_OFF" - a logged value (a flight recorder dump, a log line passed on) must not
    ///     count as a real failed check (rule log check common.no-check-off).
    /// </summary>
    public static string Shown(object value)
    {
        string text = value == null ? "null" : value.ToString();
        text = text.Replace("\r\n", " | ").Replace("\n", " | ").Replace("\r", " | ").Replace("CHECK OFF", "CHECK_OFF");
        return text.Length <= MaxShownLength
            ? text
            : text.Substring(0, MaxShownLength) + "... (" + text.Length + " chars)";
    }
}
