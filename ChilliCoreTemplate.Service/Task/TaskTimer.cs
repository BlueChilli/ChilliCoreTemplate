using ChilliSource.Cloud.Core.Distributed;
using Serilog.Events;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace ChilliCoreTemplate.Service;

/// <summary>
/// Times the steps of a distributed task so an alive cycle overrun can be sized, not just observed.
/// <para>
/// The task manager cancels on the gap between two <see cref="ITaskExecutionInfo.SendAliveSignal"/> calls
/// (<c>TaskSettings.AliveCycle</c>, 60 seconds unless <c>TaskConfig</c> overrides it) - not on total run time - so every
/// checkpoint records that gap and the largest one is reported as the overrun.
/// </para>
/// <para>
/// Checkpoints are placed for measurement and land far more often than the manager needs, so the signal itself is
/// throttled to <see cref="DefaultSignalThrottle"/>. Every checkpoint still records its step and reads cancellation.
/// </para>
/// <para>
/// A run that finishes inside <see cref="DefaultReportThreshold"/> is summarised at Debug - see <see cref="LogSummary"/>.
/// </para>
/// <para>
/// Only steps taking at least <see cref="DefaultStepThreshold"/> are listed, so code can be decorated with a checkpoint
/// per item without flooding the summary. A quicker step's time is carried into the next step, so the listed timings
/// still add up to the whole run.
/// </para>
/// </summary>
/// <example>
/// <code>
/// var timer = new TaskTimer(nameof(SendReminders));
/// foreach (var item in items)
/// {
///     if (timer.Cancelled(executionInfo, $"item {item.Id}")) break;
///     ...
/// }
/// timer.LogSummary();
/// </code>
/// </example>
public class TaskTimer
{
    /// <param name="Checkpoints">How many steps this timing covers: 1 plus the quicker steps carried into it.</param>
    public readonly record struct Timing(string Step, long Ms, int Checkpoints);

    /// <summary>ChilliSource's default TaskSettings.AliveCycle. Pass the real value for tasks registered with an override.</summary>
    public static readonly TimeSpan DefaultAliveCycle = TimeSpan.FromSeconds(60);

    /// <summary>Minimum spacing between alive signals. Small against the alive cycle, large against a checkpoint.</summary>
    public static readonly TimeSpan DefaultSignalThrottle = TimeSpan.FromSeconds(2);

    /// <summary>A run quicker than this is summarised at Debug. See <see cref="LogSummary"/>.</summary>
    public static readonly TimeSpan DefaultReportThreshold = TimeSpan.FromSeconds(1);

    /// <summary>A step quicker than this is counted but not listed. See <see cref="Step"/>.</summary>
    public static readonly TimeSpan DefaultStepThreshold = TimeSpan.FromMilliseconds(500);

    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private readonly List<Timing> _timings = [];
    private long _lastStepMs;
    private long _lastSignalMs;

    /// <param name="tracksAliveSignals">
    /// False for an aggregate timer whose steps each run their own <see cref="TaskTimer"/> and signal for themselves.
    /// Such a timer still checks for cancellation, but the gaps it sees are not the ones the manager measured, so it
    /// reports step durations only.
    /// </param>
    /// <param name="reportThreshold">
    /// Overrides <see cref="DefaultReportThreshold"/>. <see cref="TimeSpan.Zero"/> reports every run.
    /// </param>
    /// <param name="stepThreshold">
    /// Overrides <see cref="DefaultStepThreshold"/>. <see cref="TimeSpan.Zero"/> lists every step.
    /// </param>
    public TaskTimer(string name, TimeSpan? aliveCycle = null, bool tracksAliveSignals = true, TimeSpan? signalThrottle = null, TimeSpan? reportThreshold = null, TimeSpan? stepThreshold = null)
    {
        Name = name;
        AliveCycleMs = (long)(aliveCycle ?? DefaultAliveCycle).TotalMilliseconds;
        TracksAliveSignals = tracksAliveSignals;
        SignalThrottleMs = (long)(signalThrottle ?? DefaultSignalThrottle).TotalMilliseconds;
        ReportThresholdMs = (long)(reportThreshold ?? DefaultReportThreshold).TotalMilliseconds;
        StepThresholdMs = (long)(stepThreshold ?? DefaultStepThreshold).TotalMilliseconds;
    }

    public string Name { get; }
    public long AliveCycleMs { get; }
    public long SignalThrottleMs { get; }
    public long ReportThresholdMs { get; }
    public long StepThresholdMs { get; }
    public bool TracksAliveSignals { get; }

    /// <summary>The steps that took at least <see cref="StepThresholdMs"/>, including time carried from quicker steps.</summary>
    public IReadOnlyList<Timing> Timings => _timings;

    /// <summary>Every step recorded, listed or not.</summary>
    public int StepCount { get; private set; }

    /// <summary>The steps since the last listed one, still under <see cref="StepThresholdMs"/> together, and their time.</summary>
    public int UnlistedSteps { get; private set; }
    public long UnlistedMs { get; private set; }

    public long ElapsedMs => _sw.ElapsedMilliseconds;

    /// <summary>Milliseconds since the last alive signal. Cancellation is requested once this exceeds <see cref="AliveCycleMs"/>.</summary>
    public long SinceAliveSignalMs => _sw.ElapsedMilliseconds - _lastSignalMs;

    /// <summary>How many alive signals were actually sent, as opposed to checkpoints reached.</summary>
    public int AliveSignalCount { get; private set; }

    /// <summary>
    /// The longest time since an alive signal seen at any checkpoint, and the step that observed it. This is the
    /// quantity the manager cancels on, so it is recorded whether or not the checkpoint went on to signal.
    /// </summary>
    public long MaxSignalGapMs { get; private set; }
    public string MaxSignalGapStep { get; private set; }

    /// <summary>True once a gap between alive signals has run past the alive cycle, i.e. the task was late enough to be cancelled.</summary>
    public bool Overran => TracksAliveSignals && MaxSignalGapMs > AliveCycleMs;

    /// <summary>
    /// Whether the run lasted long enough to be worth reporting. An overrun always is - though by definition it
    /// cannot have been quick.
    /// </summary>
    public bool WorthReporting => Overran || ElapsedMs >= ReportThresholdMs;

    /// <summary>
    /// Records the time taken since the last listed step (or since the timer started). Listed in <see cref="Timings"/>
    /// once that reaches <see cref="StepThresholdMs"/>; until then the time carries forward to the next step.
    /// </summary>
    public long Step(string step)
    {
        var now = _sw.ElapsedMilliseconds;
        var taken = now - _lastStepMs;
        StepCount++;
        UnlistedSteps++;

        if (taken < StepThresholdMs)
        {
            UnlistedMs = taken;
            return taken;
        }

        _timings.Add(new Timing(step, taken, UnlistedSteps));
        _lastStepMs = now;
        UnlistedSteps = 0;
        UnlistedMs = 0;
        return taken;
    }

    /// <summary>
    /// Records <paramref name="step"/>, keeps the task alive and reports whether it must stop now.
    /// The alive signal is only sent when <see cref="SignalThrottleMs"/> has passed since the last one; cancellation is
    /// read every time. Returns false when <paramref name="executionInfo"/> is null, so task methods called
    /// interactively behave as before.
    /// </summary>
    public bool Cancelled(ITaskExecutionInfo executionInfo, string step)
    {
        var taken = Step(step);

        if (executionInfo == null) return false;

        var gap = SinceAliveSignalMs;
        if (TracksAliveSignals && gap > MaxSignalGapMs)
        {
            MaxSignalGapMs = gap;
            MaxSignalGapStep = step;
        }

        if (gap >= SignalThrottleMs)
        {
            executionInfo.SendAliveSignal();
            _lastSignalMs = _sw.ElapsedMilliseconds;
            AliveSignalCount++;
        }

        if (!executionInfo.IsCancellationRequested) return false;

        if (TracksAliveSignals)
        {
            Serilog.Log.Error("{Task} cancelled at [{Step}]. Gap since last alive signal {GapMs} ms ({OverMs} ms over the {AliveCycleMs} ms cycle). Elapsed {ElapsedMs} ms. {@Timings}",
                Name, step, gap, Math.Max(0, gap - AliveCycleMs), AliveCycleMs, ElapsedMs, _timings);
        }
        else
        {
            Serilog.Log.Error("{Task} cancelled after [{Step}] which took {StepMs} ms. Elapsed {ElapsedMs} ms. Remaining steps skipped. {@Timings}",
                Name, step, taken, ElapsedMs, _timings);
        }

        return true;
    }

    /// <summary>
    /// Logs the collected step timings once the task method finishes.
    /// <para>
    /// A run under <see cref="ReportThresholdMs"/> logs at Debug, as most task runs find nothing to do and return in
    /// milliseconds. A longer run logs at Information. A run that overran its alive cycle is raised to Error, because
    /// that is the failure being diagnosed, so it reaches the ErrorLogs sink.
    /// </para>
    /// </summary>
    public void LogSummary()
    {
        var level = WorthReporting ? LogEventLevel.Information : LogEventLevel.Debug;

        //An aggregate timer cannot see an overrun - each step runs its own timer and reports its own.
        if (!TracksAliveSignals)
        {
            Serilog.Log.Write(level, "{Task} finished in {ElapsedMs} ms. {UnlistedSteps} steps ({UnlistedMs} ms) after the last listed one. {@Timings}",
                Name, ElapsedMs, UnlistedSteps, UnlistedMs, _timings);
            return;
        }

        const string template = "{Task} finished in {ElapsedMs} ms. Worst alive signal gap {MaxGapMs} ms at [{MaxGapStep}] against a {AliveCycleMs} ms cycle, {AliveSignals} signals over {Checkpoints} checkpoints. {UnlistedSteps} steps ({UnlistedMs} ms) after the last listed one. {@Timings}";

        if (Overran) level = LogEventLevel.Error;

        Serilog.Log.Write(level, template, Name, ElapsedMs, MaxSignalGapMs, MaxSignalGapStep, AliveCycleMs, AliveSignalCount, StepCount, UnlistedSteps, UnlistedMs, _timings);
    }

    public override string ToString() => $"{Name}: {ElapsedMs} ms [{String.Join(", ", _timings.Select(x => $"{x.Step}={x.Ms}ms ({x.Checkpoints} steps)"))}] + {UnlistedSteps} steps ({UnlistedMs}ms)";
}
