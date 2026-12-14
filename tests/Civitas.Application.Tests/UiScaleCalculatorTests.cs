using Civitas.Application.Presentation;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class UiScaleCalculatorTests
{
    [TestCase(1.0f, 96, 1920.0f, 1080.0f, 1.00f, TestName = "1080p_At_100Percent")]
    [TestCase(1.25f, 120, 1920.0f, 1080.0f, 1.25f, TestName = "1080p_At_125Percent")]
    [TestCase(1.25f, 120, 2560.0f, 1440.0f, 1.25f, TestName = "1440p_At_125Percent")]
    [TestCase(1.50f, 144, 3840.0f, 2160.0f, 1.75f, TestName = "4K_At_150Percent")]
    [TestCase(2.00f, 192, 3840.0f, 2160.0f, 2.00f, TestName = "4K_At_200Percent")]
    [TestCase(1.00f, 96, 3840.0f, 2160.0f, 1.75f, TestName = "4K_At_100Percent_NotMicroscopic")]
    [TestCase(1.00f, 96, 2560.0f, 1080.0f, 1.00f, TestName = "Ultrawide_2560x1080_At_100Percent")]
    [TestCase(1.25f, 120, 3440.0f, 1440.0f, 1.25f, TestName = "Ultrawide_3440x1440_At_125Percent")]
    [TestCase(1.50f, 144, 1280.0f, 720.0f, 1.00f, TestName = "720p_At_150Percent_CappedToPreventOverflow")]
    [TestCase(1.50f, 144, 1920.0f, 719.0f, 1.00f, TestName = "Sub720pHeight_At_150Percent_DoesNotSpike")]
    [TestCase(1.50f, 144, 1600.0f, 900.0f, 1.25f, TestName = "900p_At_150Percent_QuantizedNeverExceedsCap")]
    [TestCase(0.0f, 120, 1920.0f, 1080.0f, 1.25f, TestName = "DpiFallback_WhenScreenScaleZero")]
    [TestCase(1.25f, 0, 1920.0f, 1080.0f, 1.25f, TestName = "ScreenScaleUsed_WhenDpiZero")]
    [TestCase(3.00f, 288, 7680.0f, 4320.0f, 2.25f, TestName = "8K_At_300Percent_ClampedToMaxScale")]
    public void CalculateContentScaleFactorHandlesWindowsResolutionsAndDpi(
        float screenScale,
        int screenDpi,
        float windowWidth,
        float windowHeight,
        float expectedScale)
    {
        float actual = UiScaleCalculator.CalculateContentScaleFactor(screenScale, screenDpi, windowWidth, windowHeight);
        Assert.That(actual, Is.EqualTo(expectedScale).Within(0.001f));
    }

    [TestCase(0.0f, 0, 0.0f, 0.0f, TestName = "Headless_ZeroViewport")]
    [TestCase(-1.0f, -96, -1920.0f, -1080.0f, TestName = "Invalid_NegativeInputs")]
    [TestCase(float.NaN, 96, float.NaN, 1080.0f, TestName = "Invalid_NaNInputs")]
    [TestCase(float.PositiveInfinity, 96, 1920.0f, float.PositiveInfinity, TestName = "Invalid_InfinityInputs")]
    public void CalculateContentScaleFactorFallsBackToMinScaleOnInvalidOrHeadlessInputs(
        float screenScale,
        int screenDpi,
        float windowWidth,
        float windowHeight)
    {
        float actual = UiScaleCalculator.CalculateContentScaleFactor(screenScale, screenDpi, windowWidth, windowHeight);
        Assert.That(actual, Is.EqualTo(UiScaleCalculator.MinScale));
    }
}
