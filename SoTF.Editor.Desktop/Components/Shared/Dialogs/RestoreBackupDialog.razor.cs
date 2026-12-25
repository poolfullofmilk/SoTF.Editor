using Microsoft.AspNetCore.Components;
using MudBlazor;
using Newtonsoft.Json;
using NLog;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models;
using SoTF.Editor.Data.ViewModels;
using SoTF.Editor.Desktop.Components.Shared.Common;
using SoTF.Editor.Desktop.Theming;
using SoTF.Editor.Services.Savegames;

namespace SoTF.Editor.Desktop.Components.Shared.Dialogs;

public sealed partial class RestoreBackupDialog
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    [Inject]
    public required IDialogService DialogService { get; set; }

    [Inject]
    public required ISnackbar Snackbar { get; set; }

    [Inject]
    public required GameData GameData { get; set; }

    [CascadingParameter]
    public required IMudDialogInstance MudDialog { get; set; }

    [Parameter]
    public required List<SavegameBackup> Backups { get; set; }

    [Parameter]
    public required string SavegamePath { get; set; }

    private SavegameBackup? _selected;
    private Dictionary<string, List<Change>> _savedChanges = [];
    private Dictionary<string, List<Change>>? _differences;

    private bool _compareFailed;
    private int _comparison;

    private readonly bool _gameRunning = SavegameManager.IsGameRunning();

    private bool _showDifferences;

    private Dictionary<string, List<Change>> ShownChanges =>
        _showDifferences ? _differences ?? [] : _savedChanges;

    private string? ViewText =>
        _showDifferences ? DifferencesText
        : _savedChanges.Count == 0 ? AppText.Get("ChangesNotRecorded")
        : null;

    private string ViewClass =>
        ViewText is null
            ? "inset rounded-panel pa-4 fit overflow-y-auto"
            : "inset rounded-panel pa-4 flex-shrink-0";

    private static int CountOf(Dictionary<string, List<Change>> changes)
    {
        return changes.Values.SelectMany(list => list).Sum(change => change.Count ?? 1);
    }

    private string? DifferencesText
    {
        get
        {
            if (_compareFailed)
            {
                return AppText.Get("UnableToCompare");
            }

            if (_differences is null)
            {
                return AppText.Get("Comparing");
            }

            return _differences.Count == 0 ? AppText.Get("SameAsNow") : null;
        }
    }

    private async Task SelectAsync(SavegameBackup backup)
    {
        var comparison = ++_comparison;
        _selected = backup;
        _savedChanges = BackupManager.ChangesOf(backup.Path);
        _showDifferences = _savedChanges.Count == 0;
        _differences = null;
        _compareFailed = false;

        try
        {
            var differences = await Task.Run(() =>
                DifferenceList.Describe(SavegamePath, backup.Path, GameData)
            );
            if (comparison == _comparison)
            {
                _differences = differences;
            }
        }
        catch (Exception exception)
            when (exception
                    is IOException
                        or UnauthorizedAccessException
                        or InvalidDataException
                        or JsonException
            )
        {
            s_logger.Warn(exception, "Failed To Compare Backup");
            _compareFailed |= comparison == _comparison;
        }
    }

    private long? _totalSize = BackupManager.TotalSizeOrNull();

    private string? UsageText =>
        _totalSize is { } totalSize
            ? AppText.Format(
                "BackupUsage",
                Formatter.FormatSize(totalSize),
                Formatter.FormatSize(BackupManager.SizeLimit)
            )
            : null;

    private bool _deleting;
    private readonly HashSet<SavegameBackup> _marked = [];

    private bool IsPicked(SavegameBackup backup)
    {
        return _deleting ? _marked.Contains(backup) : backup == _selected;
    }

    private string ListStyle => Backups.Count > 2 ? "min-height:132px" : "flex-shrink:0";

    private string RowClass(SavegameBackup backup)
    {
        var locked = _deleting && backup == Backups[0] ? " not-held" : "";
        var timeline = _deleting ? "" : " timeline-row";
        return AppTheme.ListRowClass(IsPicked(backup)) + locked + timeline;
    }

    private string RowIcon(SavegameBackup backup)
    {
        if (backup == Backups[0])
        {
            return Icons.Material.Rounded.Lock;
        }

        return _marked.Contains(backup)
            ? Icons.Material.Rounded.CheckBox
            : Icons.Material.Rounded.CheckBoxOutlineBlank;
    }

    private string DetailOf(SavegameBackup backup)
    {
        var age =
            backup == Backups[0] ? AppText.Get("Newest")
            : backup == Backups[^1] ? AppText.Get("Oldest")
            : null;
        return Formatter.JoinParts(
            Formatter.FormatSize(backup.Size),
            age,
            string.IsNullOrEmpty(backup.Label) ? null : backup.Label
        );
    }

    private async Task ClickAsync(SavegameBackup backup)
    {
        if (!_deleting)
        {
            if (backup == _selected)
            {
                _selected = null;
                _comparison++;
                return;
            }

            await SelectAsync(backup);
            return;
        }

        if (backup != Backups[0] && !_marked.Remove(backup))
        {
            _marked.Add(backup);
        }
    }

    private void StartDeleting()
    {
        _deleting = true;
        _marked.Clear();
    }

    private void StopDeleting()
    {
        _deleting = false;
        _marked.Clear();
    }

    private IEnumerable<SavegameBackup> AllButNewest =>
        Backups.Skip(1).Where(backup => !backup.IsPinned);

    private bool AllButNewestMarked => AllButNewest.All(_marked.Contains);

    private void MarkAllButNewest()
    {
        _marked.UnionWith(AllButNewest);
    }

    private async Task DeleteMarkedAsync()
    {
        if (
            !await DialogService.ConfirmAsync(
                AppText.Format("DeleteCount", _marked.Count),
                AppText.Format("DeleteBackupsConfirm", _marked.Count),
                true
            )
        )
        {
            return;
        }

        var failed = 0;
        foreach (var backup in _marked.Where(backup => backup != Backups[0]))
        {
            try
            {
                BackupManager.Delete(backup.Path);
            }
            catch (Exception exception)
                when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                s_logger.Error(exception, "Failed To Delete Backup");
                failed++;
            }
        }

        Backups = BackupManager.List(SavegamePath);
        _totalSize = BackupManager.TotalSizeOrNull();
        if (_selected is { } selected && !Backups.Exists(backup => backup.Path == selected.Path))
        {
            _selected = null;
        }

        StopDeleting();
        if (failed > 0)
        {
            Snackbar.Add(AppText.Get("UnableToDeleteBackup"), Severity.Error);
        }
    }

    private string? PinStyle => _selected?.IsPinned == true ? "color:var(--tonal-info-text)" : null;

    private void TogglePin()
    {
        if (_selected is { } selected)
        {
            SetPin(selected, selected.IsPinned ? null : "");
        }
    }

    private void SetLabel(string? label)
    {
        if (_selected is { } selected && (label ?? "") != (selected.Label ?? ""))
        {
            SetPin(selected, label ?? "");
        }
    }

    private void SetPin(SavegameBackup backup, string? label)
    {
        try
        {
            var pinned = BackupManager.Pin(backup, label);
            Backups[Backups.IndexOf(backup)] = pinned;
            _selected = pinned;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Error(exception, "Failed To Pin Backup");
            Snackbar.Add(AppText.Get("UnableToPinBackup"), Severity.Error);
        }
    }

    private void Restore()
    {
        MudDialog.Close(DialogResult.Ok(_selected));
    }
}
