using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Application.UndoRedo;
using Civitas.Core.Generation;

namespace Civitas.Client;

/// <summary>
/// Pure DI composition root wiring application services, Godot-free presenters, and client nodes
/// without reflection-based container dependencies.
/// </summary>
internal sealed class CivitasClientCompositionRoot
{
    public CivitasClientCompositionRoot(
        ICampaignGeneratorService? campaignGenerator = null,
        ICampaignSaveService? campaignSaveService = null,
        ICampaignRestoreService? campaignRestoreService = null,
        ICampaignLedgerPresenter? ledgerPresenter = null,
        ISelectionInspectorPresenter? selectionInspectorPresenter = null,
        ILocalizationService? localizationService = null,
        IDeveloperToolsPolicy? developerToolsPolicy = null,
        IUndoRedoService? undoRedoService = null)
    {
        LocalizationService = localizationService ?? new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        CampaignGenerator = campaignGenerator ?? new AsyncCampaignGeneratorService();
        CampaignSaveService = campaignSaveService ?? new JsonCampaignSaveService();
        CampaignRestoreService = campaignRestoreService ?? new CampaignRestoreService();
        LedgerPresenter = ledgerPresenter ?? new CampaignLedgerPresenter();
        SelectionInspectorPresenter = selectionInspectorPresenter ?? new SelectionInspectorPresenter(LocalizationService);
        UndoRedoService = undoRedoService ?? new UndoRedoService(LocalizationService);
#if DEBUG
        DeveloperToolsPolicy = developerToolsPolicy ?? new DeveloperToolsPolicy(isEnabled: true);
#else
        DeveloperToolsPolicy = developerToolsPolicy ?? new DeveloperToolsPolicy(isEnabled: false);
#endif
    }

    public ILocalizationService LocalizationService { get; }

    public ICampaignGeneratorService CampaignGenerator { get; }

    public ICampaignSaveService CampaignSaveService { get; }

    public ICampaignRestoreService CampaignRestoreService { get; }

    public ICampaignLedgerPresenter LedgerPresenter { get; }

    public ISelectionInspectorPresenter SelectionInspectorPresenter { get; }

    public IDeveloperToolsPolicy DeveloperToolsPolicy { get; }

    public IUndoRedoService UndoRedoService { get; }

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
