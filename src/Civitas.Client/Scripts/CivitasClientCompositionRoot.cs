using Civitas.Application.Events;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Application.Settings;
using Civitas.Application.UndoRedo;
using Civitas.Core.Generation;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Pure DI composition root wiring application services, Godot-free presenters, and client nodes
/// without reflection-based container dependencies.
/// </summary>
internal sealed class CivitasClientCompositionRoot
{
    public const string UserSettingsResourcePath = "user://settings.json";

    public CivitasClientCompositionRoot(
        ICampaignGeneratorService? campaignGenerator = null,
        ICampaignSaveService? campaignSaveService = null,
        ICampaignRestoreService? campaignRestoreService = null,
        ICampaignLedgerPresenter? ledgerPresenter = null,
        ISelectionInspectorPresenter? selectionInspectorPresenter = null,
        ILocalizationService? localizationService = null,
        IDeveloperToolsPolicy? developerToolsPolicy = null,
        IUndoRedoService? undoRedoService = null,
        IDomainEventBus? domainEventBus = null,
        ICampaignEventLogService? campaignEventLog = null,
        IUserSettingsService? userSettingsService = null)
    {
        UserSettingsService = userSettingsService ?? new UserSettingsService(
            new JsonFileUserSettingsStore(ProjectSettings.GlobalizePath(UserSettingsResourcePath)));
        LocalizationService = localizationService ?? new EmbeddedJsonLocalizationService(UserSettingsService.Current.GetLanguage());
        CampaignGenerator = campaignGenerator ?? new AsyncCampaignGeneratorService();
        CampaignSaveService = campaignSaveService ?? new JsonCampaignSaveService();
        CampaignRestoreService = campaignRestoreService ?? new CampaignRestoreService();
        LedgerPresenter = ledgerPresenter ?? new CampaignLedgerPresenter();
        SelectionInspectorPresenter = selectionInspectorPresenter ?? new SelectionInspectorPresenter(LocalizationService);
        UndoRedoService = undoRedoService ?? new UndoRedoService(LocalizationService);
        if (domainEventBus is not null &&
            campaignEventLog is not null &&
            !ReferenceEquals(domainEventBus, campaignEventLog.EventBus))
        {
            throw new ArgumentException(
                "Provided campaignEventLog must use the same IDomainEventBus instance as domainEventBus.",
                nameof(campaignEventLog));
        }

        IDomainEventBus resolvedBus = domainEventBus ?? campaignEventLog?.EventBus ?? new DomainEventBus();
        DomainEventBus = resolvedBus;
        CampaignEventLog = campaignEventLog ?? new CampaignEventLogService(LocalizationService, resolvedBus);
#if DEBUG
        DeveloperToolsPolicy = developerToolsPolicy ?? new DeveloperToolsPolicy(isEnabled: true);
#else
        DeveloperToolsPolicy = developerToolsPolicy ?? new DeveloperToolsPolicy(isEnabled: false);
#endif
    }

    public IUserSettingsService UserSettingsService { get; }

    public ILocalizationService LocalizationService { get; }

    public ICampaignGeneratorService CampaignGenerator { get; }

    public ICampaignSaveService CampaignSaveService { get; }

    public ICampaignRestoreService CampaignRestoreService { get; }

    public ICampaignLedgerPresenter LedgerPresenter { get; }

    public ISelectionInspectorPresenter SelectionInspectorPresenter { get; }

    public IDeveloperToolsPolicy DeveloperToolsPolicy { get; }

    public IUndoRedoService UndoRedoService { get; }

    public IDomainEventBus DomainEventBus { get; }

    public ICampaignEventLogService CampaignEventLog { get; }

    public WorldMapSceneBuilder CreateWorldMapSceneBuilder(WorldSeed? initialSeed = null) =>
        new(initialSeed, LedgerPresenter, CampaignGenerator, LocalizationService);

    public CommandLedgerHud CreateCommandLedgerHud()
    {
        var hud = new CommandLedgerHud { Name = "CommandLedgerHud" };
        hud.SetLocalizationService(LocalizationService);
        hud.SetSelectionInspectorPresenter(SelectionInspectorPresenter);
        hud.SetUndoRedoService(UndoRedoService);
        return hud;
    }

    public SpaceOperationsHud CreateSpaceOperationsHud()
    {
        var hud = new SpaceOperationsHud { Name = "SpaceOperationsHud" };
        hud.SetLocalizationService(LocalizationService);
        return hud;
    }

    public PauseGameMenuOverlay CreatePauseGameMenuOverlay()
    {
        var overlay = new PauseGameMenuOverlay { Name = "PauseGameMenuOverlay" };
        overlay.SetLocalizationService(LocalizationService);
        return overlay;
    }

#if DEBUG
    public FigureToolboxOverlay CreateFigureToolboxOverlay()
    {
        var overlay = new FigureToolboxOverlay { Name = "FigureToolboxOverlay" };
        overlay.SetLocalizationService(LocalizationService);
        return overlay;
    }

    public DeveloperToolsOverlay CreateDeveloperToolsOverlay()
    {
        var overlay = new DeveloperToolsOverlay { Name = "DeveloperToolsOverlay" };
        overlay.SetLocalizationService(LocalizationService);
        return overlay;
    }
#endif

    public static MultiScaleCameraRig CreateCameraRig() =>
        new() { Name = "MultiScaleCameraRig" };
}
