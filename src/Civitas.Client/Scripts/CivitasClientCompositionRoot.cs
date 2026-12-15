using Civitas.Application.Audio;
using Civitas.Application.Catalogs;
using Civitas.Application.Events;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Application.Settings;
using Civitas.Application.UndoRedo;
using Civitas.Core.Catalogs;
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
        IUserSettingsService? userSettingsService = null,
        IGameContentCatalog? contentCatalog = null,
        IAudioService? audioService = null)
    {
        UserSettingsService = userSettingsService ?? new UserSettingsService(
            new JsonFileUserSettingsStore(ProjectSettings.GlobalizePath(UserSettingsResourcePath)));
        string? catalogLoadError = null;
        string? localizationLoadError = null;
        string? catalogRoot = LoadDefaultRoot();
        ContentCatalog = contentCatalog ?? LoadDefaultContentCatalog(catalogRoot, out catalogLoadError);
        LocalizationService = localizationService ?? LoadDefaultLocalizationService(
            catalogRoot,
            UserSettingsService.Current.GetLanguage(),
            out localizationLoadError);
        CatalogLoadErrorMessage = CombineLoadErrors(catalogLoadError, localizationLoadError);
        CampaignGenerator = campaignGenerator ?? new AsyncCampaignGeneratorService(ContentCatalog);
        CampaignSaveService = campaignSaveService ?? new JsonCampaignSaveService();
        CampaignRestoreService = campaignRestoreService ?? new CampaignRestoreService(ContentCatalog);
        LedgerPresenter = ledgerPresenter ?? new CampaignLedgerPresenter(LocalizationService);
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
        AudioService = audioService ?? new GodotAudioService { Name = "GodotAudioService" };
        AudioCueDispatcher = new AudioCueDispatcher(resolvedBus, AudioService);
#if DEBUG
        DeveloperToolsPolicy = developerToolsPolicy ?? new DeveloperToolsPolicy(isEnabled: true);
#else
        DeveloperToolsPolicy = developerToolsPolicy ?? new DeveloperToolsPolicy(isEnabled: false);
#endif
    }

    public IUserSettingsService UserSettingsService { get; }

    public IGameContentCatalog ContentCatalog { get; }

    public string? CatalogLoadErrorMessage { get; }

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

    public IAudioService AudioService { get; }

    public IAudioCueDispatcher AudioCueDispatcher { get; }

    public WorldMapSceneBuilder CreateWorldMapSceneBuilder(WorldSeed? initialSeed = null) =>
        new(initialSeed, LedgerPresenter, CampaignGenerator, LocalizationService, ContentCatalog);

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

    public TileYieldResourceOverlay CreateTileYieldResourceOverlay()
    {
        var overlay = new TileYieldResourceOverlay { Name = "TileYieldResourceOverlay" };
        overlay.SetLocalizationService(LocalizationService);
        return overlay;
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

    private static string? LoadDefaultRoot() => ResolveCatalogRootDirectory();

    private static GameContentCatalog LoadDefaultContentCatalog(string? root, out string? errorMessage)
    {
        if (root is null)
        {
            errorMessage = null;
            GD.PushWarning("Data catalog directory 'data/catalogs' was not found. Falling back to built-in defaults.");
            return GameContentCatalog.CreateDefault();
        }

        try
        {
            errorMessage = null;
            return new JsonGameContentCatalogLoader(root)
                .LoadFromSubdirectory(root, Path.Combine("data", "catalogs"), CatalogLoadMode.MergeWithDefaults);
        }
        catch (Exception ex) when (ex is GameContentCatalogValidationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            errorMessage = $"Failed to load external data catalogs from '{root}': {ex.Message} Falling back to built-in defaults.";
            GD.PushError(errorMessage);
            return GameContentCatalog.CreateDefault();
        }
    }

    private static EmbeddedJsonLocalizationService LoadDefaultLocalizationService(
        string? root,
        CivitasLanguage initialLanguage,
        out string? errorMessage)
    {
        if (root is null)
        {
            errorMessage = null;
            return new EmbeddedJsonLocalizationService(initialLanguage);
        }

        try
        {
            errorMessage = null;
            IReadOnlyDictionary<CivitasLanguage, IReadOnlyDictionary<string, string>> overrides =
                new JsonGameContentCatalogLoader(root)
                    .LoadLocalizationOverrides(Path.Combine(root, "data", "catalogs"));
            return new EmbeddedJsonLocalizationService(initialLanguage, overrides);
        }
        catch (Exception ex) when (ex is GameContentCatalogValidationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            errorMessage = $"Failed to load external localization overrides from '{root}': {ex.Message} Using embedded localization defaults.";
            GD.PushError(errorMessage);
            return new EmbeddedJsonLocalizationService(initialLanguage);
        }
    }

    private static string? CombineLoadErrors(string? first, string? second) =>
        string.IsNullOrWhiteSpace(first)
            ? (string.IsNullOrWhiteSpace(second) ? null : second)
            : (string.IsNullOrWhiteSpace(second) ? first : $"{first}{System.Environment.NewLine}{second}");

    private static string? ResolveCatalogRootDirectory()
    {
        string baseCandidate = Path.Combine(AppContext.BaseDirectory, "data", "catalogs");
        if (ExistsOrInaccessible(baseCandidate))
        {
            return AppContext.BaseDirectory;
        }

        try
        {
            if (Engine.GetMainLoop() is not null)
            {
                string? resRoot = ProjectSettings.GlobalizePath("res://");
                DirectoryInfo? dir = string.IsNullOrWhiteSpace(resRoot) ? null : new DirectoryInfo(resRoot);
                for (int depth = 0; dir is not null && dir.Parent is not null && depth < 4; depth++, dir = dir.Parent)
                {
                    if (ExistsOrInaccessible(Path.Combine(dir.FullName, "data", "catalogs")))
                    {
                        return dir.FullName;
                    }

                    if (File.Exists(Path.Combine(dir.FullName, "Civitas.slnx")))
                    {
                        break;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            // Ignore probing errors outside an initialized Godot main loop.
        }

        return null;
    }

    private static bool ExistsOrInaccessible(string path)
    {
        try
        {
            _ = File.GetAttributes(path);
            return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }
}
