using System.Diagnostics;
using System.Globalization;
using System.Text;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Opt-in <see cref="Stopwatch"/> phase logger for scale transitions (enable with <c>--profile-transitions</c>).
/// Records where time goes when entering a scale: world generation, continuous-terrain field, mesh build, node creation.
/// </summary>
internal sealed class ScaleTransitionProfiler
{
    private readonly Stopwatch _total = Stopwatch.StartNew();
    private readonly Stopwatch _phase = Stopwatch.StartNew();
    private readonly StringBuilder _phases = new();
    private readonly string _label;

    public ScaleTransitionProfiler(string label)
    {
        _label = label;
    }

    public static bool IsEnabled { get; set; }

    public double ElapsedMilliseconds => _total.Elapsed.TotalMilliseconds;

    public void Mark(string phase)
    {
        if (!IsEnabled)
        {
            return;
        }

        if (_phases.Length > 0)
        {
            _phases.Append(", ");
        }

        _phases.Append(string.Create(CultureInfo.InvariantCulture, $"{phase} {_phase.Elapsed.TotalMilliseconds:F1} ms"));
        _phase.Restart();
    }

    public void Report()
    {
        if (!IsEnabled)
        {
            return;
        }

        GD.Print(string.Create(
            CultureInfo.InvariantCulture,
            $"[perf] {_label}: total {_total.Elapsed.TotalMilliseconds:F1} ms ({_phases})"));
    }
}
