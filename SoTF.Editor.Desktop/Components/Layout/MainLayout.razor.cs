using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MudBlazor;
using NLog;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.ViewModels;
using SoTF.Editor.Desktop.Components.Shared.Dialogs;
using SoTF.Editor.Desktop.Interop;
using SoTF.Editor.Services.Integration;
using SoTF.Editor.Services.Pages;
using SoTF.Editor.Services.Savegames;
using SoTF.Editor.Services.Settings;

namespace SoTF.Editor.Desktop.Components.Layout;

public sealed partial class MainLayout : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static readonly PageLink[][] s_pageGroups =
    [
        [new("/", "Savegames", Icons.Material.Rounded.Folder, false)],
        [
            new("Player", "Player", Icons.Material.Rounded.Person, true),
            new("Inventory", "Inventory", Icons.Material.Rounded.Backpack, true),
            new("Progress", "Progress", Icons.Material.Rounded.EmojiEvents, true),
            new("Followers", "Followers", Icons.Material.Rounded.Group, true, true),
        ],
        [
            new("Storage", "Storage", Icons.Material.Rounded.Inventory2, true, true),
            new("Structures", "Structures", Icons.Material.Rounded.Cabin, true, true),
            new("Npcs", "Npcs", Icons.Material.Rounded.Pets, true, true),
            new("Map", "Map", Icons.Material.Rounded.Map, true),
        ],
        [
            new("Game", "Game", Icons.Material.Rounded.SportsEsports, true, true),
            new("Tools", "Tools", Icons.Material.Rounded.Handyman, true),
        ],
    ];

    private static readonly PageLink[] s_pages = [.. s_pageGroups.SelectMany(group => group)];

    public static IReadOnlyList<PageLink> Pages => s_pages;

    [Inject]
    public required MainViewModel MainViewModel { get; set; }

    [Inject]
    public required IDialogService DialogService { get; set; }

    [Inject]
    public required NavigationManager NavigationManager { get; set; }

    [Inject]
    public required ISnackbar Snackbar { get; set; }

    [Inject]
    public required IJSRuntime JavaScript { get; set; }

    private PageErrorBoundary? _errorBoundary;
    private bool _isBusy;
    private ReleaseInfo? _availableUpdate;
    private readonly CancellationTokenSource _watching = new();
    private string? _seenStamps;
    private string? _handledStamps;

    private bool HasSavegame => MainViewModel.SelectedSavegame != null;

    private bool HasBackups =>
        MainViewModel.SelectedSavegame is { } savegame
        && BackupManager.Count(savegame.FullPath) > 0;

    private bool IsDisabled(PageLink link)
    {
        return (link.NeedsSavegame && !HasSavegame)
            || (link.NeedsWorld && MainViewModel.IsClientSave);
    }

    private string? UpdateDotClass => _availableUpdate is null ? null : "update-dot";

    protected override void OnInitialized()
    {
        MainViewModel.Changed += OnChanged;
        MainViewModel.OpenRequested += OnOpenRequested;
        MainViewModel.RestoreRequested += OnRestoreRequested;
        BackupManager.Pruned += OnBackupsPruned;
    }

    protected override void OnParametersSet()
    {
        _errorBoundary?.Recover();
    }

    private void OnBackupsPruned(int count)
    {
        _ = InvokeAsync(() =>
            Snackbar.Add(
                AppText.Format(
                    "BackupsPruned",
                    count,
                    Formatter.FormatSize(BackupManager.SizeLimit)
                ),
                Severity.Warning
            )
        );
    }

    private bool IsActive(PageLink link)
    {
        var path = NavigationManager.ToBaseRelativePath(NavigationManager.Uri).Split('?')[0];
        return string.Equals(path, link.Href.Trim('/'), StringComparison.OrdinalIgnoreCase);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            var token = _watching.Token;
            _ = Task.Run(() => Polling.EveryTwoSecondsAsync(() => WatchAsync(token), token));

            await JavaScript.InvokeVoidAsync(
                "sotfShell.setLanguage",
                AppText.Culture.Name,
                AppText.Get("SomethingWentWrong"),
                AppText.Get("Reload")
            );
            await CheckForUpdatesAsync(false);
        }
    }

    #region Watch Methods
    private async Task WatchAsync(CancellationToken token)
    {
        var isGameRunning = SavegameManager.IsGameRunning();
        var savegame = MainViewModel.SelectedSavegame;
        var stamps = savegame?.SavegameStore.Stamps();
        await InvokeAsync(() => OnWatchedAsync(isGameRunning, savegame, stamps, token));
    }

    private async Task OnWatchedAsync(
        bool isGameRunning,
        Savegame? savegame,
        string? stamps,
        CancellationToken token
    )
    {
        if (isGameRunning != MainViewModel.IsGameRunning)
        {
            MainViewModel.IsGameRunning = isGameRunning;
            StateHasChanged();
        }

        var hasSettled = stamps == _seenStamps;
        _seenStamps = stamps;
        if (
            _isBusy
            || !hasSettled
            || stamps is null
            || stamps == _handledStamps
            || savegame != MainViewModel.SelectedSavegame
            || savegame?.SavegameStore.HasChanged(stamps) != true
            || await JavaScript.InvokeAsync<bool>("sotfShell.isInUse", cancellationToken: token)
        )
        {
            return;
        }

        _handledStamps = stamps;
        if (MainViewModel.HasUnsavedChanges())
        {
            Snackbar.Add(AppText.Get("GameSavedOverEdits"), Severity.Warning, options =>
            {
                options.RequireInteraction = true;
                options.Action = AppText.Get("Reload");
                options.OnClick = _ =>
                    MainViewModel.SelectedSavegame == savegame ? ReloadAsync() : Task.CompletedTask;
            });
            return;
        }

        if (await TryBusyAsync(savegame, MainViewModel.ReloadSavegame, "UnableToOpen"))
        {
            s_logger.Info($"Reloaded Savegame After The Game Saved Path={savegame.FullPath}");
            Snackbar.Add(AppText.Get("ReloadedAfterGameSave"), Severity.Info);
        }
    }
    #endregion

    private void OnChanged()
    {
        _ = InvokeAsync(StateHasChanged);
    }

    private void RecoverFromError()
    {
        _errorBoundary?.Recover();
    }

    #region Savegame Methods
    private async Task SaveAsync()
    {
        if (MainViewModel.SelectedSavegame is not { } savegame)
        {
            return;
        }

        try
        {
            var stamps = savegame.SavegameStore.Stamps();
            if (
                savegame.SavegameStore.HasChanged(stamps)
                && !await DialogService.ConfirmAsync(
                    AppText.Get("OverwriteExternalChangesTitle"),
                    AppText.Get("OverwriteExternalChangesText")
                )
            )
            {
                return;
            }

            if (
                await ConfirmSaveAsync() is not { } changes
                || MainViewModel.SelectedSavegame != savegame
            )
            {
                return;
            }

            if (savegame.SavegameStore.Stamps() != stamps)
            {
                Snackbar.Add(AppText.Get("GameSavedMeanwhile"), Severity.Warning);
                return;
            }

            var saved = false;
            await RunBusyAsync(() => saved = MainViewModel.SaveChanges(changes, stamps));
            if (!saved)
            {
                Snackbar.Add(AppText.Get("NoChanges"), Severity.Info);
                return;
            }

            Snackbar.Add(AppText.Get("ChangesSaved"), Severity.Success);
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Failed To Save");
            Snackbar.Add(AppText.Get("UnableToSave"), Severity.Error);
            return;
        }

        await TryBusyAsync(savegame, MainViewModel.ReloadSavegame, "UnableToOpen");
    }

    private async Task<Dictionary<string, List<Change>>?> ConfirmSaveAsync()
    {
        var changedPages = s_pages.Where(page => MainViewModel.HasChanges(page.Href)).ToList();
        if (changedPages.Count == 0)
        {
            return [];
        }

        var dialog = await DialogService.ShowAsync<SaveChangesDialog>(
            AppText.Get("SaveChangesTitle"),
            new DialogParameters<SaveChangesDialog>
            {
                { saveDialog => saveDialog.Pages, changedPages },
            },
            new DialogOptions { MaxWidth = MaxWidth.ExtraSmall }
        );
        return
            await dialog.Result
                is { Canceled: false, Data: Dictionary<string, List<Change>> changes }
            ? changes
            : null;
    }

    private void OnOpenRequested(Savegame? savegame)
    {
        _ = InvokeAsync(() => OpenAsync(savegame));
    }

    private async Task OpenAsync(Savegame? savegame)
    {
        if (savegame is null)
        {
            Snackbar.Add(AppText.Get("NoSavegames"), Severity.Warning);
            return;
        }

        if (await TryOpenAsync(savegame) && IsActive(s_pages[0]))
        {
            NavigationManager.NavigateTo("Player");
        }
    }

    private async Task<bool> TryOpenAsync(Savegame savegame)
    {
        return await DialogService.ConfirmDiscardAsync(MainViewModel)
            && await TryBusyAsync(
                savegame,
                () => MainViewModel.SelectSavegame(savegame),
                "UnableToOpen"
            );
    }

    private void OnRestoreRequested(Savegame savegame)
    {
        _ = InvokeAsync(() => RestoreFromCardAsync(savegame));
    }

    private async Task RestoreFromCardAsync(Savegame savegame)
    {
        if (MainViewModel.SelectedSavegame?.FullPath != savegame.FullPath)
        {
            if (!await DialogService.ConfirmDiscardAsync(MainViewModel))
            {
                return;
            }

            await TryBusyAsync(
                savegame,
                () => MainViewModel.SelectSavegame(savegame),
                "UnableToOpen"
            );
        }

        await RestoreBackupAsync(savegame);
    }

    private async Task RevertPageAsync(PageLink page)
    {
        var dialog = await DialogService.ShowAsync<SaveChangesDialog>(
            AppText.Get("RevertPage"),
            new DialogParameters<SaveChangesDialog>
            {
                { revertDialog => revertDialog.Pages, [page] },
                { revertDialog => revertDialog.Revert, true },
            },
            new DialogOptions { MaxWidth = MaxWidth.ExtraSmall }
        );
        if (await dialog.Result is { Canceled: false })
        {
            MainViewModel.RevertPage(page.Href);
        }
    }

    private async Task ReloadAsync()
    {
        if (
            MainViewModel.SelectedSavegame is { } savegame
            && await DialogService.ConfirmDiscardAsync(MainViewModel)
        )
        {
            await TryBusyAsync(savegame, MainViewModel.ReloadSavegame, "UnableToOpen");
        }
    }

    private async Task<bool> TryBusyAsync(Savegame savegame, Action work, string failureKey)
    {
        try
        {
            await RunBusyAsync(work);
            return true;
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Failed To Load Savegame");
            MainViewModel.SelectSavegame(null);
            Snackbar.Add(AppText.Get(failureKey), Severity.Error, options =>
            {
                options.RequireInteraction = true;
                options.Action = AppText.Get("OpenBackupFolder");
                options.OnClick = _ =>
                {
                    OpenBackupFolderOf(savegame.FullPath);
                    return Task.CompletedTask;
                };
            });
            NavigationManager.NavigateTo("/");
            return false;
        }
    }

    private async Task RunBusyAsync(Action work)
    {
        _isBusy = true;
        StateHasChanged();
        await Task.Yield();
        try
        {
            work();
        }
        finally
        {
            _isBusy = false;
            StateHasChanged();
        }
    }

    private void OpenSavegameFolder()
    {
        if (MainViewModel.SelectedSavegame is { } savegame)
        {
            Explorer.OpenFolder(savegame.FullPath);
        }
    }

    private void OpenBackupFolder()
    {
        if (MainViewModel.SelectedSavegame is { } savegame)
        {
            OpenBackupFolderOf(savegame.FullPath);
        }
    }

    private static void OpenBackupFolderOf(string savegamePath)
    {
        var folder = BackupManager.FolderOf(savegamePath);
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Error(exception, $"Failed To Open Backup Folder Path={folder}");
            return;
        }

        Explorer.OpenFolder(folder);
    }

    private async Task RestoreBackupAsync()
    {
        if (MainViewModel.SelectedSavegame is { } savegame)
        {
            await RestoreBackupAsync(savegame);
        }
    }

    private async Task RestoreBackupAsync(Savegame savegame)
    {
        var backups = BackupManager.List(savegame.FullPath);
        if (backups.Count == 0)
        {
            return;
        }

        var dialog = await DialogService.ShowAsync<RestoreBackupDialog>(
            AppText.Get("RestoreBackupTitle"),
            new DialogParameters<RestoreBackupDialog>
            {
                { restoreDialog => restoreDialog.Backups, backups },
                { restoreDialog => restoreDialog.SavegamePath, savegame.FullPath },
            },
            new DialogOptions { MaxWidth = MaxWidth.ExtraSmall }
        );
        if (
            await dialog.Result is not { Canceled: false, Data: SavegameBackup backup }
            || !await DialogService.ConfirmDiscardAsync(MainViewModel)
        )
        {
            return;
        }

        if (
            await TryBusyAsync(
                savegame,
                () =>
                {
                    BackupManager.Restore(savegame.FullPath, backup.Path);
                    MainViewModel.SelectSavegame(SavegameManager.Load(savegame.FullPath));
                },
                "UnableToRestoreBackup"
            )
        )
        {
            Snackbar.Add(
                AppText.Format(
                    "RestoredBackup",
                    Formatter.FormatDateTimeWithSeconds(backup.TakenAt)
                ),
                Severity.Success
            );
        }
    }
    #endregion

    #region Help Methods
    private async Task ShowAboutAsync()
    {
        await DialogService.ShowAsync<AboutDialog>(AppText.Get("About"));
    }

    private async Task CheckForUpdatesAsync(bool invokedManually)
    {
        var latest = await Updater.CheckAsync();
        if (latest is null)
        {
            if (invokedManually)
            {
                Snackbar.Add(AppText.Get("UnableToCheckForUpdates"), Severity.Warning);
            }

            return;
        }

        if (latest.Version > AppInfo.Version)
        {
            _availableUpdate = latest;
            StateHasChanged();
            await UpdateDialog.ShowAsync(DialogService, latest);
        }
        else if (invokedManually)
        {
            Snackbar.Add(AppText.Get("AlreadyLatestVersion"), Severity.Success);
        }
    }
    #endregion

    public void Dispose()
    {
        MainViewModel.Changed -= OnChanged;
        MainViewModel.OpenRequested -= OnOpenRequested;
        MainViewModel.RestoreRequested -= OnRestoreRequested;
        BackupManager.Pruned -= OnBackupsPruned;
        _watching.Cancel();
        _watching.Dispose();
        GC.SuppressFinalize(this);
    }

    public sealed record PageLink(
        string Href,
        string LabelKey,
        string Icon,
        bool NeedsSavegame,
        bool NeedsWorld = false
    );
}
