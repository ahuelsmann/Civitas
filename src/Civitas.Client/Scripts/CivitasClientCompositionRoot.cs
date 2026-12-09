using Civitas.Application.Presentation;
using Civitas.Application.Services;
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
        ISelectionInspectorPresenter? selectionInspectorPresenter = null)
    {
        CampaignGenerator = campaignGenerator ?? new AsyncCampaignGeneratorService();
        CampaignSaveService = campaignSaveService ?? new JsonCampaignSaveService();
        CampaignRestoreService = campaignRestoreService ?? new CampaignRestoreService();
        LedgerPresenter = ledgerPresenter ?? new CampaignLedgerPresenter();
        SelectionInspectorPresenter = selectionInspectorPresenter ?? new SelectionInspectorPresenter();
    }

    public ICampaignGeneratorService CampaignGenerator { get; }

    public ICampaignSaveService CampaignSaveService { get; }

    public ICampaignRestoreService CampaignRestoreService { get; }

    public ICampaignLedgerPresenter LedgerPresenter { get; }

    public ISelectionInspectorPresenter SelectionInspectorPresenter { get; }

    public WorldMapSceneBuilder CreateWorldMapSceneBuilder(WorldSeed? initialSeed = null) =>
        new(initialSeed, LedgerPresenter, CampaignGenerator);

    public CommandLedgerHud CreateCommandLedgerHud()
    {
        var hud = new CommandLedgerHud { Name = "CommandLedgerHud" };
        hud.SetSelectionInspectorPresenter(SelectionInspectorPresenter);
        return hud;
    }

    public static SpaceOperationsHud CreateSpaceOperationsHud() =>
        new() { Name = "SpaceOperationsHud" };

    public static PauseGameMenuOverlay CreatePauseGameMenuOverlay() =>
        new() { Name = "PauseGameMenuOverlay" };

    public static MultiScaleCameraRig CreateCameraRig() =>
        new() { Name = "MultiScaleCameraRig" };
}
