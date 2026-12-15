using Civitas.Application.Localization;
using Civitas.Application.Settings;
using Civitas.Core.Simulation;
using NUnit.Framework;

namespace Civitas.Application.Tests.Settings;

[TestFixture]
internal sealed class UserSettingsServiceTests
{
    private static readonly float[] ExpectedPostLockOrder = [1.25f, 1.50f, 1.75f];
    [Test]
    public void DefaultSnapshotHasExpectedSafeValuesAndTypedHelpers()
    {
        UserSettings defaults = UserSettings.Default;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(defaults.LanguageCode, Is.EqualTo("de-DE"));
            Assert.That(defaults.DefaultViewMode, Is.EqualTo("3D"));
            Assert.That(defaults.ZoomSpeed, Is.EqualTo(1.0f));
            Assert.That(defaults.PanSpeed, Is.EqualTo(1.0f));
            Assert.That(defaults.DayNightCycleMode, Is.EqualTo("Auto"));
            Assert.That(defaults.DayDurationSeconds, Is.EqualTo(60.0f));
            Assert.That(defaults.DuskDurationSeconds, Is.EqualTo(5.0f));
            Assert.That(defaults.NightDurationSeconds, Is.EqualTo(15.0f));
            Assert.That(defaults.DawnDurationSeconds, Is.EqualTo(5.0f));
            Assert.That(defaults.GetDayNightCycleDurations().TotalSeconds, Is.EqualTo(85.0f));
            Assert.That(defaults.MasterVolume, Is.EqualTo(0.8f));
            Assert.That(defaults.MusicVolume, Is.EqualTo(0.6f));
            Assert.That(defaults.SfxVolume, Is.EqualTo(0.8f));
            Assert.That(defaults.WindowStartMode, Is.EqualTo("Maximized"));
            Assert.That(defaults.UiThemeId, Is.EqualTo("TacticalNeon"));
            Assert.That(defaults.UiScalePercent, Is.EqualTo(100));
            Assert.That(defaults.TerrainSurfaceStyle, Is.EqualTo("Stylized"));
            Assert.That(defaults.GetLanguage(), Is.EqualTo(CivitasLanguage.German));
            Assert.That(defaults.GetCameraViewMode(), Is.EqualTo(CameraViewMode.Isometric25D));
            Assert.That(defaults.Normalize(), Is.SameAs(defaults));
        }
    }

    [Test]
    public void NormalizeClampsOutOfRangeAndNonFiniteNumbersAndCanonicalizesStrings()
    {
        var raw = new UserSettings
        {
            LanguageCode = "  english ",
            DefaultViewMode = "2d",
            ZoomSpeed = 99.0f,
            PanSpeed = -4.0f,
            DayNightCycleMode = "  dAwN ",
            DayDurationSeconds = 1200.0f,
            DuskDurationSeconds = -3.0f,
            NightDurationSeconds = float.NaN,
            DawnDurationSeconds = float.PositiveInfinity,
            MasterVolume = float.NaN,
            MusicVolume = float.PositiveInfinity,
            SfxVolume = -0.5f,
            WindowStartMode = "fullscreen",
            UiThemeId = "  imperial brass ",
            UiScalePercent = 78,
            TerrainSurfaceStyle = "  pbr textured ",
        };

        UserSettings normalized = raw.Normalize();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(normalized.LanguageCode, Is.EqualTo("en-US"));
            Assert.That(normalized.DefaultViewMode, Is.EqualTo("2D"));
            Assert.That(normalized.ZoomSpeed, Is.EqualTo(UserSettings.MaxSpeed));
            Assert.That(normalized.PanSpeed, Is.EqualTo(UserSettings.MinSpeed));
            Assert.That(normalized.DayNightCycleMode, Is.EqualTo("Dawn"));
            Assert.That(normalized.DayDurationSeconds, Is.EqualTo(UserSettings.MaxDayDurationSeconds));
            Assert.That(normalized.DuskDurationSeconds, Is.EqualTo(UserSettings.MinDuskDurationSeconds));
            Assert.That(normalized.NightDurationSeconds, Is.EqualTo(UserSettings.DefaultNightDurationSeconds));
            Assert.That(normalized.DawnDurationSeconds, Is.EqualTo(UserSettings.DefaultDawnDurationSeconds));
            Assert.That(normalized.MasterVolume, Is.EqualTo(UserSettings.DefaultMasterVolume));
            Assert.That(normalized.MusicVolume, Is.EqualTo(UserSettings.DefaultMusicVolume));
            Assert.That(normalized.SfxVolume, Is.EqualTo(UserSettings.MinVolume));
            Assert.That(normalized.WindowStartMode, Is.EqualTo("Fullscreen"));
            Assert.That(normalized.UiThemeId, Is.EqualTo("ImperialBrass"));
            Assert.That(normalized.UiScalePercent, Is.EqualTo(80));
            Assert.That(normalized.TerrainSurfaceStyle, Is.EqualTo("PbrTextured"));
            Assert.That(normalized.GetLanguage(), Is.EqualTo(CivitasLanguage.English));
            Assert.That(normalized.GetCameraViewMode(), Is.EqualTo(CameraViewMode.TopDown2D));
        }

        var invalidStrings = new UserSettings
        {
            LanguageCode = "fr-FR",
            DefaultViewMode = "4D",
            ZoomSpeed = float.NegativeInfinity,
            PanSpeed = float.NaN,
            DayNightCycleMode = "Midnight",
            DayDurationSeconds = 1.0f,
            DuskDurationSeconds = 999.0f,
            NightDurationSeconds = float.NegativeInfinity,
            DawnDurationSeconds = float.NaN,
            MasterVolume = 5.0f,
            MusicVolume = 0.25f,
            SfxVolume = float.NegativeInfinity,
            WindowStartMode = "Minimized",
            UiThemeId = "Cyberpunk",
            UiScalePercent = 250,
            TerrainSurfaceStyle = "Voxel",
        };

        UserSettings fallback = invalidStrings.Normalize();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(fallback.LanguageCode, Is.EqualTo("de-DE"));
            Assert.That(fallback.DefaultViewMode, Is.EqualTo("3D"));
            Assert.That(fallback.ZoomSpeed, Is.EqualTo(UserSettings.DefaultZoomSpeed));
            Assert.That(fallback.PanSpeed, Is.EqualTo(UserSettings.DefaultPanSpeed));
            Assert.That(fallback.DayNightCycleMode, Is.EqualTo("Auto"));
            Assert.That(fallback.DayDurationSeconds, Is.EqualTo(UserSettings.MinDayDurationSeconds));
            Assert.That(fallback.DuskDurationSeconds, Is.EqualTo(UserSettings.MaxDuskDurationSeconds));
            Assert.That(fallback.NightDurationSeconds, Is.EqualTo(UserSettings.DefaultNightDurationSeconds));
            Assert.That(fallback.DawnDurationSeconds, Is.EqualTo(UserSettings.DefaultDawnDurationSeconds));
            Assert.That(fallback.MasterVolume, Is.EqualTo(UserSettings.MaxVolume));
            Assert.That(fallback.MusicVolume, Is.EqualTo(0.25f));
            Assert.That(fallback.SfxVolume, Is.EqualTo(UserSettings.DefaultSfxVolume));
            Assert.That(fallback.WindowStartMode, Is.EqualTo("Maximized"));
            Assert.That(fallback.UiThemeId, Is.EqualTo("TacticalNeon"));
            Assert.That(fallback.UiScalePercent, Is.EqualTo(UserSettings.MaxUiScalePercent));
            Assert.That(fallback.TerrainSurfaceStyle, Is.EqualTo("Stylized"));
        }
    }

    [Test]
    public async Task JsonFileUserSettingsStoreRoundTripsAtomicallyWithoutStrayTempFiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "CivitasSettingsTests", Guid.NewGuid().ToString("N"));
        string filePath = Path.Combine(tempDir, "nested", "settings.json");

        try
        {
            using var store = new JsonFileUserSettingsStore(filePath);

            UserSettings missingLoad = await store.LoadAsync().ConfigureAwait(false);
            Assert.That(missingLoad, Is.EqualTo(UserSettings.Default));
            Assert.That(File.Exists(filePath), Is.False);

            var custom = new UserSettings
            {
                LanguageCode = "en-US",
                DefaultViewMode = "2D",
                ZoomSpeed = 1.75f,
                PanSpeed = 0.85f,
                DayNightCycleMode = "Night",
                DayDurationSeconds = 90.0f,
                DuskDurationSeconds = 12.0f,
                NightDurationSeconds = 30.0f,
                DawnDurationSeconds = 8.0f,
                MasterVolume = 0.45f,
                MusicVolume = 0.20f,
                SfxVolume = 0.95f,
                WindowStartMode = "Windowed",
                UiThemeId = "DeepSpaceEmerald",
                UiScalePercent = 85,
                TerrainSurfaceStyle = "PbrTextured",
            };

            await store.SaveAsync(custom).ConfigureAwait(false);
            UserSettings loaded = await store.LoadAsync().ConfigureAwait(false);

            string directory = Path.GetDirectoryName(filePath)!;
            using (Assert.EnterMultipleScope())
            {
                Assert.That(File.Exists(filePath), Is.True);
                Assert.That(Directory.GetFiles(directory, "*.tmp"), Is.Empty);
                Assert.That(loaded, Is.EqualTo(custom));
            }

            UserSettings updated = custom with { DayNightCycleMode = "Dusk", MasterVolume = 1.0f, UiThemeId = "HighContrast", UiScalePercent = 115 };
            await store.SaveAsync(updated).ConfigureAwait(false);
            UserSettings reloaded = await store.LoadAsync().ConfigureAwait(false);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(reloaded, Is.EqualTo(updated));
                Assert.That(Directory.GetFiles(directory, "*.tmp"), Is.Empty);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("null")]
    [TestCase("{ \"languageCode\": ")]
    [TestCase("{ not valid json }")]
    [TestCase("[1, 2, 3]")]
    [TestCase("{\"zoomSpeed\": \"not-a-float\"}")]
    [TestCase("{\"dayDurationSeconds\": \"not-a-float\"}")]
    public async Task JsonFileUserSettingsStoreFallsBackToDefaultsOnCorruptOrNullJson(string content)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "CivitasSettingsTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string filePath = Path.Combine(tempDir, "settings.json");

        try
        {
            await File.WriteAllTextAsync(filePath, content).ConfigureAwait(false);
            using var store = new JsonFileUserSettingsStore(filePath);

            UserSettings loaded = await store.LoadAsync().ConfigureAwait(false);
            Assert.That(loaded, Is.EqualTo(UserSettings.Default));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Test]
    public async Task JsonFileUserSettingsStoreNormalizesHandEditedPartialAndOutOfRangeJson()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "CivitasSettingsTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string filePath = Path.Combine(tempDir, "settings.json");

        const string handEditedJson = """
            {
              // User hand-edited comment & trailing comma
              "languageCode": "en",
              "defaultViewMode": "2d",
              "zoomSpeed": 12.5,
              "panSpeed": 0.1,
              "dayNightCycleMode": "dusk",
              "dayDurationSeconds": 9999.0,
              "duskDurationSeconds": -5.0,
              "nightDurationSeconds": 25.0,
              "masterVolume": 2.0,
              "windowStartMode": "windowed",
              "uiThemeId": "deep space emerald",
              "uiScalePercent": 20,
              "terrainSurfaceStyle": "pbr",
            }
            """;

        try
        {
            await File.WriteAllTextAsync(filePath, handEditedJson).ConfigureAwait(false);
            using var store = new JsonFileUserSettingsStore(filePath);

            UserSettings loaded = await store.LoadAsync().ConfigureAwait(false);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(loaded.LanguageCode, Is.EqualTo("en-US"));
                Assert.That(loaded.DefaultViewMode, Is.EqualTo("2D"));
                Assert.That(loaded.ZoomSpeed, Is.EqualTo(UserSettings.MaxSpeed));
                Assert.That(loaded.PanSpeed, Is.EqualTo(UserSettings.MinSpeed));
                Assert.That(loaded.DayNightCycleMode, Is.EqualTo("Dusk"));
                Assert.That(loaded.DayDurationSeconds, Is.EqualTo(UserSettings.MaxDayDurationSeconds));
                Assert.That(loaded.DuskDurationSeconds, Is.EqualTo(UserSettings.MinDuskDurationSeconds));
                Assert.That(loaded.NightDurationSeconds, Is.EqualTo(25.0f));
                Assert.That(loaded.DawnDurationSeconds, Is.EqualTo(UserSettings.DefaultDawnDurationSeconds));
                Assert.That(loaded.MasterVolume, Is.EqualTo(UserSettings.MaxVolume));
                Assert.That(loaded.MusicVolume, Is.EqualTo(UserSettings.DefaultMusicVolume));
                Assert.That(loaded.SfxVolume, Is.EqualTo(UserSettings.DefaultSfxVolume));
                Assert.That(loaded.WindowStartMode, Is.EqualTo("Windowed"));
                Assert.That(loaded.UiThemeId, Is.EqualTo("DeepSpaceEmerald"));
                Assert.That(loaded.UiScalePercent, Is.EqualTo(UserSettings.MinUiScalePercent));
                Assert.That(loaded.TerrainSurfaceStyle, Is.EqualTo("PbrTextured"));
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Test]
    public async Task UserSettingsServiceManagesLoadUpdateEventsAndResetToDefaults()
    {
        var store = new InMemoryUserSettingsStore(
            new UserSettings { LanguageCode = "en-US", MasterVolume = 0.5f });
        using var service = new UserSettingsService(store);

        var notifications = new List<UserSettings>();
        service.SettingsChanged += (_, settings) => notifications.Add(settings);

        UserSettings loaded = await service.LoadAsync().ConfigureAwait(false);
        Assert.That(loaded.LanguageCode, Is.EqualTo("en-US"));
        Assert.That(service.Current, Is.EqualTo(loaded));
        Assert.That(notifications, Has.Count.EqualTo(1));

        // Duplicate/no-op update must neither persist nor fire SettingsChanged.
        UserSettings unchanged = await service.UpdateAsync(s => s).ConfigureAwait(false);
        Assert.That(unchanged, Is.EqualTo(loaded));
        Assert.That(store.SaveCount, Is.EqualTo(0));
        Assert.That(notifications, Has.Count.EqualTo(1));

        // Out-of-range values are normalized on UpdateAsync and SaveAsync.
        UserSettings updated = await service.UpdateAsync(s => s with
        {
            ZoomSpeed = 4.0f,
            DayNightCycleMode = "Dawn",
            SfxVolume = -1.0f,
        }).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(updated.ZoomSpeed, Is.EqualTo(UserSettings.MaxSpeed));
            Assert.That(updated.DayNightCycleMode, Is.EqualTo("Dawn"));
            Assert.That(updated.SfxVolume, Is.EqualTo(UserSettings.MinVolume));
            Assert.That(service.Current, Is.EqualTo(updated));
            Assert.That(store.SaveCount, Is.EqualTo(1));
            Assert.That(notifications, Has.Count.EqualTo(2));
        }

        // Direct SaveAsync normalizes and raises SettingsChanged.
        await service.SaveAsync(updated with { WindowStartMode = "Fullscreen" }).ConfigureAwait(false);
        Assert.That(service.Current.WindowStartMode, Is.EqualTo("Fullscreen"));
        Assert.That(store.SaveCount, Is.EqualTo(2));
        Assert.That(notifications, Has.Count.EqualTo(3));

        // ResetToDefaultsAsync restores defaults, persists, and raises SettingsChanged.
        UserSettings reset = await service.ResetToDefaultsAsync().ConfigureAwait(false);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(reset, Is.EqualTo(UserSettings.Default));
            Assert.That(service.Current, Is.EqualTo(UserSettings.Default));
            Assert.That(await store.LoadAsync().ConfigureAwait(false), Is.EqualTo(UserSettings.Default));
            Assert.That(store.SaveCount, Is.EqualTo(3));
            Assert.That(notifications, Has.Count.EqualTo(4));
            Assert.That(notifications[^1], Is.EqualTo(UserSettings.Default));
        }

        // Subsequent reset is a no-op for notifications.
        await service.ResetToDefaultsAsync().ConfigureAwait(false);
        Assert.That(notifications, Has.Count.EqualTo(4));
    }

    [Test]
    public async Task UserSettingsServiceConcurrentUpdatesAndValidationAreSafe()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "CivitasSettingsTests", Guid.NewGuid().ToString("N"));
        string filePath = Path.Combine(tempDir, "settings.json");

        try
        {
            using var store = new JsonFileUserSettingsStore(filePath);
            using var service = new UserSettingsService(store);
            var observedNotifications = new List<UserSettings>();
            var notificationLock = new object();
            service.SettingsChanged += (_, settings) =>
            {
                lock (notificationLock)
                {
                    observedNotifications.Add(settings);
                }
            };

            Task[] tasks =
            [
                service.UpdateAsync(s => s with { ZoomSpeed = 1.5f }),
                service.UpdateAsync(s => s with { PanSpeed = 2.0f }),
                service.UpdateAsync(s => s with { MusicVolume = 0.35f }),
                service.UpdateAsync(s => s with { DayNightCycleMode = "Night" }),
            ];
            await Task.WhenAll(tasks).ConfigureAwait(false);

            UserSettings persisted = await store.LoadAsync().ConfigureAwait(false);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(persisted.ZoomSpeed, Is.EqualTo(1.5f));
                Assert.That(persisted.PanSpeed, Is.EqualTo(2.0f));
                Assert.That(persisted.MusicVolume, Is.EqualTo(0.35f));
                Assert.That(persisted.DayNightCycleMode, Is.EqualTo("Night"));
                Assert.That(service.Current, Is.EqualTo(persisted));
                Assert.That(observedNotifications, Has.Count.EqualTo(4));
                Assert.That(observedNotifications[^1], Is.EqualTo(persisted));
            }

            await Assert.ThrowsAsync<InvalidOperationException>(
                async () => await service.UpdateAsync(_ => null!).ConfigureAwait(false)).ConfigureAwait(false);
            await Assert.ThrowsAsync<ArgumentNullException>(
                async () => await service.UpdateAsync(null!).ConfigureAwait(false)).ConfigureAwait(false);
            await Assert.ThrowsAsync<ArgumentNullException>(
                async () => await service.SaveAsync(null!).ConfigureAwait(false)).ConfigureAwait(false);

            using var cts = new CancellationTokenSource();
            await cts.CancelAsync().ConfigureAwait(false);
            await Assert.CatchAsync<OperationCanceledException>(
                async () => await service.LoadAsync(cts.Token).ConfigureAwait(false)).ConfigureAwait(false);
            await Assert.CatchAsync<OperationCanceledException>(
                async () => await store.SaveAsync(UserSettings.Default, cts.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Test]
    public async Task UserSettingsServicePublishesPostLockInStrictOrderAndDoesNotStrandQueuedEvents()
    {
        var store = new InMemoryUserSettingsStore();
        using var service = new UserSettingsService(store);
        var observedOrder = new List<float>();
        var firstCallbackEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirstCallback = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool triggeredReentrant = false;
        int throwsRemaining = 2;

        service.SettingsChanged += (_, settings) =>
        {
            observedOrder.Add(settings.ZoomSpeed);
            if (!triggeredReentrant && settings.ZoomSpeed.Equals(1.25f))
            {
                triggeredReentrant = true;
                // Re-entrant update directly inside subscriber must not deadlock _operationLock.
                service.UpdateAsync(s => s with { ZoomSpeed = 1.50f })
                    .WaitAsync(TimeSpan.FromSeconds(5))
                    .GetAwaiter()
                    .GetResult();
            }

            if (settings.ZoomSpeed.Equals(1.25f))
            {
                firstCallbackEntered.TrySetResult();
                releaseFirstCallback.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            }

            if (throwsRemaining > 0)
            {
                throwsRemaining--;
                throw new InvalidOperationException("Simulated subscriber failure.");
            }
        };

        Task<UserSettings> firstUpdate = Task.Run(() => service.UpdateAsync(s => s with { ZoomSpeed = 1.25f }));
        try
        {
            await firstCallbackEntered.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

            // Concurrent external commit while first callback is blocked: must also succeed without deadlock.
            UserSettings thirdResult = await service.UpdateAsync(s => s with { ZoomSpeed = 1.75f })
                .WaitAsync(TimeSpan.FromSeconds(5))
                .ConfigureAwait(false);
            Assert.That(thirdResult.ZoomSpeed, Is.EqualTo(1.75f));
        }
        finally
        {
            releaseFirstCallback.TrySetResult();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await firstUpdate.ConfigureAwait(false)).ConfigureAwait(false);

        // Even with two consecutive subscriber exceptions, the third committed notification still arrives in order.
        Assert.That(observedOrder, Is.EqualTo(ExpectedPostLockOrder));
        Assert.That(service.Current.ZoomSpeed, Is.EqualTo(1.75f));
    }
}
