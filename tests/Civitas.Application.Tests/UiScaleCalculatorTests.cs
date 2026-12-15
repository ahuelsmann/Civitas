using Civitas.Application.Presentation;
using Civitas.Application.Settings;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class UiScaleCalculatorTests
{
    [TestCase(1.0f, 96, 1920.0f, 1080.0f, 100, 1.00f, TestName = "1080p_At_100Dpi_100Ui")]
    [TestCase(1.25f, 120, 1920.0f, 1080.0f, 100, 1.25f, TestName = "1080p_At_125Dpi_100Ui")]
    [TestCase(1.00f, 96, 2560.0f, 1440.0f, 100, 1.15f, TestName = "1440p_At_100Dpi_100Ui")]
    [TestCase(1.25f, 120, 2560.0f, 1440.0f, 100, 1.25f, TestName = "1440p_At_125Dpi_100Ui")]
    [TestCase(1.50f, 144, 3840.0f, 2160.0f, 100, 1.50f, TestName = "4K_At_150Dpi_100Ui_Harmonized")]
    [TestCase(2.00f, 192, 3840.0f, 2160.0f, 100, 2.00f, TestName = "4K_At_200Dpi_100Ui")]
    [TestCase(1.00f, 96, 3840.0f, 2160.0f, 100, 1.50f, TestName = "4K_At_100Dpi_100Ui_NotMicroscopic")]
    [TestCase(1.00f, 96, 2560.0f, 1080.0f, 100, 1.00f, TestName = "Ultrawide_2560x1080_At_100Dpi")]
    [TestCase(1.25f, 120, 3440.0f, 1440.0f, 100, 1.25f, TestName = "Ultrawide_3440x1440_At_125Dpi")]
    [TestCase(1.50f, 144, 1280.0f, 720.0f, 100, 1.00f, TestName = "720p_At_150Dpi_CappedToPreventOverflow")]
    [TestCase(1.50f, 144, 1920.0f, 719.0f, 100, 0.95f, TestName = "Sub720pHeight_At_150Dpi_DoesNotSpike")]
    [TestCase(1.50f, 144, 1600.0f, 900.0f, 100, 1.25f, TestName = "900p_At_150Dpi_QuantizedNeverExceedsCap")]
    [TestCase(0.0f, 120, 1920.0f, 1080.0f, 100, 1.25f, TestName = "DpiFallback_WhenScreenScaleZero")]
    [TestCase(1.25f, 0, 1920.0f, 1080.0f, 100, 1.25f, TestName = "ScreenScaleUsed_WhenDpiZero")]
    [TestCase(3.00f, 288, 7680.0f, 4320.0f, 100, 2.50f, TestName = "8K_At_300Dpi_ClampedToMaxScale")]
    [TestCase(1.00f, 96, 1920.0f, 1080.0f, 75, 0.75f, TestName = "1080p_At_100Dpi_75Ui")]
    [TestCase(1.00f, 96, 1920.0f, 1080.0f, 125, 1.25f, TestName = "1080p_At_100Dpi_125Ui")]
    [TestCase(1.25f, 120, 1920.0f, 1080.0f, 80, 1.00f, TestName = "1080p_At_125Dpi_80Ui")]
    [TestCase(1.50f, 144, 1920.0f, 1080.0f, 125, 1.50f, TestName = "1080p_At_150Dpi_125Ui_ViewportCapped")]
    [TestCase(1.25f, 120, 2560.0f, 1440.0f, 80, 1.00f, TestName = "1440p_At_125Dpi_80Ui")]
    [TestCase(1.25f, 120, 2560.0f, 1440.0f, 120, 1.50f, TestName = "1440p_At_125Dpi_120Ui")]
    [TestCase(1.50f, 144, 3840.0f, 2160.0f, 75, 1.10f, TestName = "4K_At_150Dpi_75Ui")]
    [TestCase(1.50f, 144, 3840.0f, 2160.0f, 125, 1.85f, TestName = "4K_At_150Dpi_125Ui")]
    [TestCase(2.00f, 192, 3840.0f, 2160.0f, 75, 1.50f, TestName = "4K_At_200Dpi_75Ui")]
    [TestCase(2.00f, 192, 3840.0f, 2160.0f, 125, 2.50f, TestName = "4K_At_200Dpi_125Ui")]
    [TestCase(1.00f, 96, 1920.0f, 1080.0f, 50, 0.75f, TestName = "OutOfRangeLow_UiScale_NormalizedTo75")]
    [TestCase(1.00f, 96, 1920.0f, 1080.0f, 200, 1.25f, TestName = "OutOfRangeHigh_UiScale_NormalizedTo125")]
    public void CalculateContentScaleFactorHandlesWindowsResolutionsDpiAndUserUiScale(
        float screenScale,
        int screenDpi,
        float windowWidth,
        float windowHeight,
        int uiScalePercent,
        float expectedScale)
    {
        float actual = UiScaleCalculator.CalculateContentScaleFactor(
            screenScale,
            screenDpi,
            windowWidth,
            windowHeight,
            uiScalePercent);
        Assert.That(actual, Is.EqualTo(expectedScale).Within(0.001f));
        Assert.That(UserSettings.NormalizeUiScalePercent(uiScalePercent), Is.InRange(UserSettings.MinUiScalePercent, UserSettings.MaxUiScalePercent));
    }

    [TestCase(0.0f, 0, 0.0f, 0.0f, TestName = "Headless_ZeroViewport")]
    [TestCase(-1.0f, -96, -1920.0f, -1080.0f, TestName = "Invalid_NegativeInputs")]
    [TestCase(float.NaN, 96, float.NaN, 1080.0f, TestName = "Invalid_NaNInputs")]
    [TestCase(float.PositiveInfinity, 96, 1920.0f, float.PositiveInfinity, TestName = "Invalid_InfinityInputs")]
    public void CalculateContentScaleFactorFallsBackToDefaultScaleOnInvalidOrHeadlessInputs(
        float screenScale,
        int screenDpi,
        float windowWidth,
        float windowHeight)
    {
        float actual = UiScaleCalculator.CalculateContentScaleFactor(screenScale, screenDpi, windowWidth, windowHeight);
        Assert.That(actual, Is.EqualTo(UiScaleCalculator.DefaultScale));
    }
}
