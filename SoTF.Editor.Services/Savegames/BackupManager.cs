using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using NLog;
using SoTF.Editor.Data.Enums;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Resources;
using SoTF.Editor.Data.ViewModels;

namespace SoTF.Editor.Services.Savegames;

public static class BackupManager
{
    private const string FolderTimeFormat = "yyyy-MM-dd HH-mm-ss";

    public const string ChangesFileName = "SoTF.Editor.Changes.json";

    private const string LabelFileName = "SoTF.Editor.Label.txt";
    private const string UnfinishedFileName = "SoTF.Editor.Unfinished";
    private const string EditorFilePrefix = "SoTF.Editor.";

    public const string RestoreKey = "Backups";

    private const string NameFileKey = ".name";
    private const string SaveDataSuffix = "SaveData";

    public const long SizeLimit = 500L * 1024 * 1024;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static readonly EnumerationOptions s_saveFiles = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = false,
    };

    public static readonly string BackupDirectory = Path.Combine(
        AppInfo.DocumentsDirectory,
        "Backups"
    );

    public static event Action<int>? Pruned;

    public static string FolderOf(string savegamePath)
    {
        var save = new DirectoryInfo(savegamePath);
        var mode = save.Parent;
        var steamId = mode?.Parent;
        return Path.Combine(BackupDirectory, steamId?.Name ?? "", mode?.Name ?? "", save.Name);
    }

    public static void Create(string savegamePath, Dictionary<string, List<Change>>? changes = null)
    {
        var backup = CopyAll(savegamePath);
        if (changes is { Count: > 0 })
        {
            WriteChanges(backup, changes);
        }

        TryPrune(backup);
    }

    private static void WriteChanges(string backup, Dictionary<string, List<Change>> changes)
    {
        try
        {
            File.WriteAllText(
                Path.Combine(backup, ChangesFileName),
                JsonConvert.SerializeObject(changes, Formatting.Indented, new StringEnumConverter())
            );
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, $"Failed To Write Changes Backup={backup}");
        }
    }

    public static Dictionary<string, List<Change>> ChangesOf(string backup)
    {
        var path = Path.Combine(backup, ChangesFileName);
        try
        {
            return File.Exists(path)
                ? (
                    JsonConvert.DeserializeObject<Dictionary<string, List<Change>?>>(
                        File.ReadAllText(path)
                    ) ?? []
                )
                    .Where(pair => pair.Value != null)
                    .ToDictionary(pair => pair.Key, pair => pair.Value!.OfType<Change>().ToList())
                : [];
        }
        catch (Exception exception)
            when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            s_logger.Warn(exception, $"Failed To Read Changes Backup={backup}");
            return [];
        }
    }

    public static List<Change> Compare(string savegamePath, string backup)
    {
        return
        [
            .. DifferingFiles(savegamePath, backup)
                .Select(file => new Change(DisplayNameOf(file.Key), file.Kind)),
        ];
    }

    internal static List<(string Key, ChangeKind Kind)> DifferingFiles(
        string savegamePath,
        string backup
    )
    {
        var now = ContentsOf(savegamePath);
        var then = ContentsOf(backup);
        var differences = new List<(string Key, ChangeKind Kind)>();
        foreach (var key in then.Keys.Union(now.Keys).Order(StringComparer.Ordinal))
        {
            var isNow = now.TryGetValue(key, out var current);
            var isThen = then.TryGetValue(key, out var saved);
            if (isNow && isThen && current == saved)
            {
                continue;
            }

            differences.Add(
                (
                    key,
                    !isThen ? ChangeKind.Added
                    : !isNow ? ChangeKind.Removed
                    : ChangeKind.Changed
                )
            );
        }

        return differences;
    }

    private static Dictionary<string, string> ContentsOf(string folder)
    {
        var contents = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.GetFiles(folder, "*", s_saveFiles))
        {
            var name = Path.GetRelativePath(folder, file);
            if (IsEditorFile(name))
            {
                continue;
            }

            if (name.EndsWith(NameFileKey, StringComparison.OrdinalIgnoreCase))
            {
                contents[NameFileKey] = name;
            }
            else if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using var archive = ZipFile.OpenRead(file);
                foreach (var entry in archive.Entries.Where(entry => entry.Name.Length > 0))
                {
                    using var stream = entry.Open();
                    contents[$"{name}/{entry.FullName}"] = Convert.ToHexString(
                        SHA256.HashData(stream)
                    );
                }
            }
            else
            {
                using var stream = File.OpenRead(file);
                contents[name] = Convert.ToHexString(SHA256.HashData(stream));
            }
        }

        return contents;
    }

    internal static string DisplayNameOf(string key)
    {
        if (key == NameFileKey)
        {
            return AppText.Get("SaveName");
        }

        var fileName = Path.GetFileName(key);
        if (
            fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
        )
        {
            return AppText.Get("Thumbnail");
        }

        var name = Path.GetFileNameWithoutExtension(fileName);
        if (
            name.Length > SaveDataSuffix.Length
            && name.EndsWith(SaveDataSuffix, StringComparison.Ordinal)
        )
        {
            name = name[..^SaveDataSuffix.Length];
        }

        return BackupDiff.WordStart().Replace(name.Replace('_', ' '), " ");
    }

    private static string CopyAll(string savegamePath)
    {
        return NewBackup(FolderOf(savegamePath), target =>
        {
            foreach (var file in Directory.GetFiles(savegamePath, "*", s_saveFiles))
            {
                CopyVerified(file, Path.Combine(target, Path.GetRelativePath(savegamePath, file)));
            }
        });
    }

    public static void CreateForFile(string filePath)
    {
        TryPrune(
            NewBackup(
                Path.Combine(
                    BackupDirectory,
                    Path.GetFileName(Path.GetDirectoryName(filePath)) ?? "",
                    Path.GetFileNameWithoutExtension(filePath)
                ),
                target => CopyVerified(filePath, Path.Combine(target, Path.GetFileName(filePath)))
            )
        );
    }

    private static string NewBackup(string parent, Action<string> copy)
    {
        var target = NewFolder(parent);
        var marker = Path.Combine(target, UnfinishedFileName);
        try
        {
            File.WriteAllText(marker, "");
            copy(target);
            File.Delete(marker);
        }
        catch
        {
            DeleteUnfinished(target);
            if (Directory.Exists(target))
            {
                File.WriteAllText(marker, "");
            }

            throw;
        }

        s_logger.Info($"Created Backup Path={target}");
        return target;
    }

    internal static void DeleteUnfinished(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
            else
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, $"Failed To Delete Unfinished Copy Path={path}");
        }
    }

    private static bool IsFinished(string backup)
    {
        return !File.Exists(Path.Combine(backup, UnfinishedFileName));
    }

    private static string NewFolder(string parent)
    {
        var target = Path.Combine(
            parent,
            DateTime.Now.ToString(FolderTimeFormat, CultureInfo.InvariantCulture)
        );

        var candidate = target;
        for (var attempt = 2; Directory.Exists(candidate); attempt++)
        {
            candidate = $"{target} ({attempt})";
        }

        Directory.CreateDirectory(candidate);
        return candidate;
    }

    public static void Restore(string savegamePath, string backup)
    {
        var files = Directory
            .GetFiles(backup, "*", s_saveFiles)
            .Select(file => Path.GetRelativePath(backup, file))
            .Where(name => !IsEditorFile(name))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (files.Length == 0)
        {
            throw new IOException($"Found No Files In Backup {backup}");
        }

        foreach (var name in files)
        {
            RefuseLinks(savegamePath, Path.Combine(savegamePath, name));
        }

        var safetyCopy = CopyAll(savegamePath);
        WriteChanges(
            safetyCopy,
            new()
            {
                [RestoreKey] =
                [
                    new Change(
                        AppText.Format(
                            "RestoredBackup",
                            Formatter.FormatDateTimeWithSeconds(TakenAt(backup))
                        )
                    ),
                ],
            }
        );

        var wanted = files.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var removals = Directory
            .GetFiles(savegamePath, "*", s_saveFiles)
            .Where(current => !wanted.Contains(Path.GetRelativePath(savegamePath, current)))
            .ToList();

        FileTransaction.Commit(
            [
                .. files.Select(name =>
                    (
                        Path.Combine(savegamePath, name),
                        File.Exists(Path.Combine(savegamePath, name)),
                        (Action<string>)(
                            temporary => CopyVerified(Path.Combine(backup, name), temporary)
                        )
                    )
                ),
            ],
            removals
        );
        s_logger.Info($"Restored Backup Path={backup}");

        TryPrune(safetyCopy, backup);
    }

    public static List<SavegameBackup> List(string savegamePath)
    {
        var folder = FolderOf(savegamePath);
        return Directory.Exists(folder)
            ?
            [
                .. Directory
                    .GetDirectories(folder)
                    .Where(IsFinished)
                    .OrderByDescending(TakenAt)
                    .ThenByDescending(CopyNumberOf)
                    .Select(path => new SavegameBackup(
                        path,
                        TakenAt(path),
                        SizeOrZero(path),
                        LabelOf(path)
                    )),
            ]
            : [];
    }

    private static long SizeOrZero(string backup)
    {
        try
        {
            return SizeOf(backup);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, $"Failed To Measure Backup Path={backup}");
            return 0;
        }
    }

    public static long? TotalSizeOrNull()
    {
        try
        {
            return TotalSize();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, "Failed To Measure Backups");
            return null;
        }
    }

    private static bool IsEditorFile(string name)
    {
        return !name.Contains(Path.DirectorySeparatorChar)
            && name.StartsWith(EditorFilePrefix, StringComparison.OrdinalIgnoreCase);
    }

    private static void RefuseLinks(string root, string target)
    {
        for (
            var path = target;
            path != null && path.Length > root.TrimEnd(Path.DirectorySeparatorChar).Length;
            path = Path.GetDirectoryName(path)
        )
        {
            if (
                (File.Exists(path) || Directory.Exists(path))
                && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)
            )
            {
                throw new IOException($"Found A Link At {path}, Restore Refused");
            }
        }
    }

    private static string? LabelOf(string backup)
    {
        var path = Path.Combine(backup, LabelFileName);
        try
        {
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, $"Failed To Read Label Backup={backup}");
            return "";
        }
    }

    public static SavegameBackup Pin(SavegameBackup backup, string? label)
    {
        var path = Path.Combine(backup.Path, LabelFileName);
        if (label is null)
        {
            File.Delete(path);
        }
        else
        {
            File.WriteAllText(path, label.Trim());
        }

        return backup with
        {
            Label = label?.Trim(),
        };
    }

    public static int Count(string savegamePath)
    {
        var folder = FolderOf(savegamePath);
        return Directory.Exists(folder)
            ? Directory.EnumerateDirectories(folder).Count(IsFinished)
            : 0;
    }

    private static long TotalSize()
    {
        return Directory.Exists(BackupDirectory) ? SizeOf(BackupDirectory) : 0;
    }

    public static void Delete(string backup)
    {
        var fullPath = Path.GetFullPath(backup);
        if (
            !fullPath.StartsWith(
                Path.GetFullPath(BackupDirectory) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase
            ) || !IsBackupFolder(fullPath)
        )
        {
            throw new ArgumentException($"Not A Backup {backup}", nameof(backup));
        }

        Directory.Delete(fullPath, true);
        s_logger.Info($"Deleted Backup Path={fullPath}");
    }

    private static void TryPrune(params string[] kept)
    {
        var removed = 0;
        try
        {
            removed = Prune(kept);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, "Failed To Prune Old Backups");
        }

        if (removed == 0)
        {
            return;
        }

        try
        {
            Pruned?.Invoke(removed);
        }
        catch (Exception exception)
        {
            s_logger.Warn(exception, "Failed To Report Pruned Backups");
        }
    }

    private static int Prune(string[] kept)
    {
        var total = TotalSize();
        if (total <= SizeLimit)
        {
            return 0;
        }

        var candidates = Directory
            .EnumerateDirectories(BackupDirectory, "*", SearchOption.AllDirectories)
            .Where(IsBackupFolder)
            .GroupBy(Path.GetDirectoryName)
            .SelectMany(group =>
                group.Except(group.Where(IsFinished).OrderBy(TakenAt).ThenBy(CopyNumberOf).Take(1))
            )
            .Where(folder =>
                !kept.Contains(folder, StringComparer.OrdinalIgnoreCase) && LabelOf(folder) is null
            )
            .OrderBy(TakenAt)
            .ThenBy(CopyNumberOf)
            .ToList();
        var removed = 0;
        foreach (var folder in candidates.TakeWhile(_ => total > SizeLimit))
        {
            try
            {
                var size = SizeOf(folder);
                Directory.Delete(folder, true);
                total -= size;
                removed++;
            }
            catch (Exception exception)
                when (exception is IOException or UnauthorizedAccessException)
            {
                s_logger.Warn(exception, $"Failed To Remove Old Backup Path={folder}");
            }
        }

        if (removed > 0)
        {
            s_logger.Warn(
                $"Removed Old Backups Count={removed}, LimitMegabytes={SizeLimit / 1048576}"
            );
        }

        return removed;
    }

    private static long SizeOf(string folder)
    {
        return new DirectoryInfo(folder)
            .EnumerateFiles("*", SearchOption.AllDirectories)
            .Sum(file => file.Length);
    }

    private static bool IsBackupFolder(string folder)
    {
        return TryParseTakenAt(Path.GetFileName(folder), out _);
    }

    private static int CopyNumberOf(string backup)
    {
        var name = Path.GetFileName(backup);
        return
            name.Length > FolderTimeFormat.Length
            && int.TryParse(
                name[FolderTimeFormat.Length..].Trim().Trim('(', ')'),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var number
            )
            ? number
            : 1;
    }

    private static DateTime TakenAt(string backup)
    {
        return TryParseTakenAt(Path.GetFileName(backup), out var takenAt)
            ? takenAt
            : Directory.GetCreationTime(backup);
    }

    private static bool TryParseTakenAt(string name, out DateTime takenAt)
    {
        takenAt = default;
        return name.Length >= FolderTimeFormat.Length
            && DateTime.TryParseExact(
                name[..FolderTimeFormat.Length],
                FolderTimeFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out takenAt
            );
    }

    internal static void CopyVerified(string file, string copy)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.Copy(file, copy);

        if (!File.ReadAllBytes(file).AsSpan().SequenceEqual(File.ReadAllBytes(copy)))
        {
            throw new IOException($"Copy Differs From {file}");
        }
    }
}
