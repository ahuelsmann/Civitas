using Civitas.Application.Audio;
using Civitas.Application.Events;
using Civitas.Application.Settings;
using Civitas.Core.Economy;
using Civitas.Core.Events;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests.Audio;

[TestFixture]
internal sealed class AudioCueDispatcherAndProfileTests
{
    private sealed class RecordingAudioService : IAudioService
    {
        public List<AudioCue> PlayedCues { get; } = [];

        public bool IsMuted { get; private set; }

        public void PlayCue(AudioCue cue) => PlayedCues.Add(cue);

        public void UpdateAmbience(AmbienceProfile profile)
        {
        }

        public void ApplySettings(UserSettings settings)
        {
        }

        public void SetMuted(bool muted) => IsMuted = muted;
    }

    [Test]
    public void AmbienceProfileCreateNormalizesWeightsAndDeduplicatesChannels()
    {
        AmbienceProfile duplicate = AmbienceProfile.Create(
            AmbienceKind.PlanetOcean,
            primaryWeight: 2.5f,
            secondary: AmbienceKind.PlanetOcean,
            secondaryWeight: 0.4f,
            targetGain: float.PositiveInfinity,
            crossfadeSeconds: -2.0f);

        AmbienceProfile fallbackToSecondary = AmbienceProfile.Create(
            AmbienceKind.None,
            primaryWeight: 0.0f,
            secondary: AmbienceKind.PlanetForest,
            secondaryWeight: 0.65f,
            targetGain: 0.8f);

        AmbienceProfile silent = AmbienceProfile.Create(AmbienceKind.None, primaryWeight: 0.0f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(duplicate.Primary, Is.EqualTo(AmbienceKind.PlanetOcean));
            Assert.That(duplicate.PrimaryWeight, Is.EqualTo(1.0f));
            Assert.That(duplicate.Secondary, Is.Null);
            Assert.That(duplicate.SecondaryWeight, Is.EqualTo(0.0f));
            Assert.That(duplicate.TargetGain, Is.EqualTo(1.0f));
            Assert.That(duplicate.CrossfadeSeconds, Is.EqualTo(0.0f));

            Assert.That(fallbackToSecondary.Primary, Is.EqualTo(AmbienceKind.PlanetForest));
            Assert.That(fallbackToSecondary.PrimaryWeight, Is.EqualTo(0.65f));
            Assert.That(fallbackToSecondary.Secondary, Is.Null);

            Assert.That(silent, Is.EqualTo(AmbienceProfile.Silent));
        }
    }

    [Test]
    public void AudioCueDispatcherMapsPlayerEventsAndIgnoresRivalEvents()
    {
        var bus = new DomainEventBus();
        var audio = new RecordingAudioService();

        using (var dispatcher = new AudioCueDispatcher(bus, audio))
        {
            dispatcher.DispatchUiAction(UiAudioAction.ButtonClick);
            dispatcher.DispatchUiAction(UiAudioAction.ScaleTransition);
            dispatcher.DispatchUiAction(UiAudioAction.UnitSelect);
            dispatcher.DispatchUiAction(UiAudioAction.SpaceUnitMove);
            bus.Publish(new UnitMovedEvent(1, 1, UnitKind.Settler, PlanetTurnSession.PlayerCivilizationId, HexCoord.Origin, HexCoord.FromOffset(1, 0), 1, 1L));
            bus.Publish(new UnitMovedEvent(1, 2, UnitKind.Warrior, "rival_1", HexCoord.Origin, HexCoord.FromOffset(2, 0), 1, 2L));
            bus.Publish(new SettlementFoundedEvent(1, HexCoord.Origin, SettlementStage.PioneerCamp, PlanetTurnSession.PlayerCivilizationId, SpecializedSiteKind.Outpost, "Alpha", 3L));
            bus.Publish(new SettlementFoundedEvent(1, HexCoord.FromOffset(3, 3), SettlementStage.City, "rival_1", null, null, 4L));
            bus.Publish(new RoadBuiltEvent(1, HexCoord.Origin, 1, PlanetTurnSession.PlayerCivilizationId, 5L));
            bus.Publish(new ImprovementBuiltEvent(1, HexCoord.Origin, TileImprovementKind.Farm, "rival_1", 6L));
            bus.Publish(new ImprovementBuiltEvent(1, HexCoord.Origin, TileImprovementKind.Mine, PlanetTurnSession.PlayerCivilizationId, 7L));
            bus.Publish(new TechUnlockedEvent(1, "tech.irrigation", "Irrigation", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 10, 8L));
            bus.Publish(new PlanetColonizedEvent(2, HexCoord.FromOffset(4, 4), "Mars", PlanetBodyKind.DesertWorld, 9L));
            bus.Publish(new TurnAdvancedEvent(2, 1, ResourceYield.Zero, 10L));
        }

        // After disposal, further events must not trigger cues.
        bus.Publish(new TurnAdvancedEvent(3, 2, ResourceYield.Zero, 11L));

        AudioCue[] expected =
        [
            AudioCue.UiClick,
            AudioCue.ScaleTransition,
            AudioCue.UnitSelect,
            AudioCue.UnitMove,
            AudioCue.UnitMove,
            AudioCue.Settle,
            AudioCue.Build,
            AudioCue.Build,
            AudioCue.TechUnlock,
            AudioCue.Settle,
            AudioCue.EndTurn,
        ];
        Assert.That(audio.PlayedCues, Is.EqualTo(expected));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            using var d = new AudioCueDispatcher(bus, audio);
            d.DispatchUiAction((UiAudioAction)999);
        });
    }

    [Test]
    public void NullAudioServiceAndGuardChecksBehaveSafely()
    {
        NullAudioService service = NullAudioService.Instance;
        service.PlayCue(AudioCue.UiClick);
        service.UpdateAmbience(AmbienceProfile.Silent);
        service.ApplySettings(UserSettings.Default);
        service.SetMuted(true);
        Assert.That(service.IsMuted, Is.True);
        service.SetMuted(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => service.UpdateAmbience(null!));
            Assert.Throws<ArgumentNullException>(() => service.ApplySettings(null!));
            Assert.Throws<ArgumentNullException>(() => _ = new AudioCueDispatcher(null!, service));
            Assert.Throws<ArgumentNullException>(() => _ = new AudioCueDispatcher(new DomainEventBus(), null!));
        }
    }
}
