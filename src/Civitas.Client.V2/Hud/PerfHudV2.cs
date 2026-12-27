using System.Globalization;
using Godot;

namespace Civitas.Client.V2.Hud;

internal sealed partial class PerfHudV2 : CanvasLayer
{
    private Label _titleLabel = null!;
    private Label _metricsLabel = null!;
    private Label _modeLabel = null!;
    private Label _hardwareLabel = null!;
    private double _accum;
    private int _frames;

    public double LastFps { get; private set; }
    public double LastFrameMs { get; private set; }
    public int LastDrawCalls { get; private set; }
    public long LastPrimitives { get; private set; }
    public double LastVramMb { get; private set; }

    public override void _Ready()
    {
        Name = "PerfHudV2";
        Layer = 10;

        var panel = new PanelContainer
        {
            Position = new Vector2(16, 16),
        };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.06f, 0.08f, 0.11f, 0.78f),
            BorderColor = new Color(0.55f, 0.66f, 0.76f, 0.35f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 8,
            ContentMarginBottom = 8,
        };
        panel.AddThemeStyleboxOverride("panel", style);
        AddChild(panel);

        var vbox = new VBoxContainer();
        panel.AddChild(vbox);

        _titleLabel = new Label
        {
            Text = "CIVITAS V2 — STYLE B2 (REAL EARTH 4X)",
        };
        _titleLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.84f, 0.56f));
        _titleLabel.AddThemeFontSizeOverride("font_size", 13);
        vbox.AddChild(_titleLabel);

        _metricsLabel = new Label { Text = "Measuring..." };
        _metricsLabel.AddThemeColorOverride("font_color", new Color(0.88f, 0.93f, 0.97f));
        _metricsLabel.AddThemeFontSizeOverride("font_size", 13);
        vbox.AddChild(_metricsLabel);

        _modeLabel = new Label { Text = "[0] Stadt [1] Planet [2] System [3] Galaxie | [F8] Licht [G] Hex" };
        _modeLabel.AddThemeColorOverride("font_color", new Color(0.65f, 0.74f, 0.82f));
        _modeLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(_modeLabel);

        _hardwareLabel = new Label { Text = "HW: Detecting..." };
        _hardwareLabel.AddThemeColorOverride("font_color", new Color(0.58f, 0.82f, 0.74f));
        _hardwareLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(_hardwareLabel);
    }

    public void SetHardwareBudgetSummary(string summary)
    {
        if (_hardwareLabel is not null)
        {
            _hardwareLabel.Text = summary;
        }
    }

    public void SetTitle(string titleText)
    {
        if (_titleLabel is not null)
        {
            _titleLabel.Text = titleText;
        }
    }

    public void UpdateModeStatus(string cameraName, string atmosphereName, bool hexGridVisible, bool tacticalVisible)
    {
        string gridState = hexGridVisible ? "ON" : "OFF";
        string tacState = tacticalVisible ? "ON" : "OFF";
        _modeLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Cam: {cameraName} | Atmo: {atmosphereName} | Hex: {gridState} | Tactical: {tacState}  ([1/2/3] [F8] [G] [T])");
    }

    public void SampleNow(double instantDeltaSeconds)
    {
        double monitorFps = Performance.GetMonitor(Performance.Monitor.TimeFps);
        double frameMs = instantDeltaSeconds > 0.0001
            ? instantDeltaSeconds * 1000.0
            : (monitorFps > 0.0 ? 1000.0 / monitorFps : 0.0);
        double fps = instantDeltaSeconds > 0.0001 ? 1.0 / instantDeltaSeconds : monitorFps;
        int drawCalls = (int)Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        long primitives = (long)Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
        double vramMb = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / (1024.0 * 1024.0);

        LastFps = fps;
        LastFrameMs = frameMs;
        LastDrawCalls = drawCalls;
        LastPrimitives = primitives;
        LastVramMb = vramMb;

        _metricsLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"FPS: {fps:F1} ({frameMs:F2} ms) | Draws: {drawCalls} | Tris: {primitives:N0} | VRAM: {vramMb:F1} MB");
    }

    public override void _Process(double delta)
    {
        _accum += delta;
        _frames++;
        if (_accum >= 0.25)
        {
            double avgDelta = _accum / Math.Max(_frames, 1);
            SampleNow(avgDelta);
            _accum = 0.0;
            _frames = 0;
        }
    }
}
