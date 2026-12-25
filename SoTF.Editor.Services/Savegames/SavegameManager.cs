using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using Microsoft.VisualBasic.FileIO;
using NLog;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Services.Settings;
using SearchOption = System.IO.SearchOption;

namespace SoTF.Editor.Services.Savegames;

public static class SavegameManager
{
    public const string SinglePlayerFolder = "SinglePlayer";
    public const string MultiplayerFolder = "Multiplayer";
    public const string MultiplayerClientFolder = "MultiplayerClient";

    private const int FirstSaveId = 1_000_000_000;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static readonly EnumerationOptions s_saveDataSearch = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
    };

    public static List<Savegame> GetSavegames()
    {
        var savesPath = GetSavePath();
        s_logger.Info($"Started Reading Savegames Path={savesPath}");
        if (!Directory.Exists(savesPath))
        {
            return [];
        }

        return
        [
            .. Directory
                .EnumerateFiles(savesPath, "SaveData.*", s_saveDataSearch)
                .Select(Path.GetDirectoryName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(TryLoad)
                .OfType<Savegame>()
                .OrderByDescending(savegame => savegame.LastSaveTime),
        ];
    }

    public static string SaveDataStamps()
    {
        var savesPath = GetSavePath();
        return Directory.Exists(savesPath)
            ? string.Join(
                "|",
                new DirectoryInfo(savesPath)
                    .EnumerateFiles("SaveData.*", s_saveDataSearch)
                    .Select(file => $"{file.FullName} {file.Length} {file.LastWriteTimeUtc.Ticks}")
            )
            : "";
    }

    private static Savegame? TryLoad(string? path)
    {
        try
        {
            return Load(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Error(exception, $"Failed To Read Savegame Path={path}");
            return null;
        }
    }

    public static bool IsGameRunning()
    {
        var processes = Process.GetProcessesByName("SonsOfTheForest");
        foreach (var process in processes)
        {
            process.Dispose();
        }

        return processes.Length > 0;
    }

    public static string GetSavePath()
    {
        var custom = UserSettings.Current.SavegamePath;
        if (string.IsNullOrWhiteSpace(custom))
        {
            return GetSavegamePathFromAppData();
        }

        if (AppInfo.SandboxRoot != null && !AppInfo.IsInSandbox(custom))
        {
            s_logger.Warn($"Ignored Saves Folder Outside The Sandbox Path={custom}");
            return GetSavegamePathFromAppData();
        }

        return custom;
    }

    public static Savegame? Load(string? path)
    {
        if (!Directory.Exists(path))
        {
            return null;
        }

        var directory = new DirectoryInfo(path);
        return new Savegame(
            directory.FullName,
            directory.Name,
            new SavegameStore(directory.FullName)
        );
    }

    public static bool IsCopy(Savegame savegame)
    {
        return UserSettings.Current.CopiedSavegames.Contains(
            savegame.FullPath,
            StringComparer.OrdinalIgnoreCase
        );
    }

    public static string Duplicate(Savegame savegame, string modeFolder)
    {
        if (savegame.IsMultiPlayerClient())
        {
            throw new IOException($"Cannot Duplicate Joined Save {savegame.FullPath}");
        }

        var source = new DirectoryInfo(savegame.FullPath);
        var steamFolder = source.Parent?.Parent
            ?? throw new IOException($"No Steam Id Folder Above {source.FullName}");
        string target;
        do
        {
            target = Path.Combine(
                steamFolder.FullName,
                modeFolder,
                Random.Shared.Next(FirstSaveId, int.MaxValue).ToString(CultureInfo.InvariantCulture)
            );
        } while (Directory.Exists(target) || File.Exists(target));

        Directory.CreateDirectory(target);
        try
        {
            foreach (var file in source.GetFiles("*", SearchOption.AllDirectories))
            {
                var copy = Path.Combine(
                    target,
                    Path.GetRelativePath(source.FullName, file.FullName)
                );
                BackupManager.CopyVerified(file.FullName, copy);
                File.SetLastWriteTimeUtc(copy, file.LastWriteTimeUtc);
            }

            Directory.SetLastWriteTimeUtc(target, source.LastWriteTimeUtc);
        }
        catch
        {
            BackupManager.DeleteUnfinished(target);
            throw;
        }

        UserSettings.Current.CopiedSavegames.Add(target);
        UserSettings.Current.Save();
        s_logger.Info($"Copied Savegame Source={source.FullName}, Target={target}");
        return target;
    }

    public static string CreateExport(string name, string extension, Action<Stream> write)
    {
        Directory.CreateDirectory(AppInfo.ExportsDirectory);
        var safeName = string.Concat(
            name.Select(character =>
                Path.GetInvalidFileNameChars().Contains(character) ? '_' : character
            )
        );
        var stem = Path.Combine(
            AppInfo.ExportsDirectory,
            $"{safeName} {DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture)}"
        );
        for (var number = 1; ; number++)
        {
            var target = number == 1 ? stem + extension : $"{stem} {number}{extension}";
            FileStream stream;
            try
            {
                stream = new FileStream(target, FileMode.CreateNew, FileAccess.ReadWrite);
            }
            catch (IOException) when (File.Exists(target))
            {
                continue;
            }

            try
            {
                using (stream)
                {
                    write(stream);
                }

                return target;
            }
            catch
            {
                BackupManager.DeleteUnfinished(target);
                throw;
            }
        }
    }

    public static string Export(Savegame savegame)
    {
        var target = CreateExport(savegame.Name, ".zip", stream =>
            ZipFile.CreateFromDirectory(
                savegame.FullPath,
                stream,
                CompressionLevel.Optimal,
                includeBaseDirectory: true
            )
        );
        s_logger.Info($"Exported Savegame Source={savegame.FullPath}, Target={target}");
        return target;
    }

    public static void DeleteCopy(Savegame savegame)
    {
        if (!IsCopy(savegame))
        {
            throw new IOException($"Not A Copy {savegame.FullPath}");
        }

        var directory = new DirectoryInfo(savegame.FullPath);
        if (AppInfo.SandboxRoot != null)
        {
            directory.Delete(true);
            s_logger.Info($"Deleted Copy Path={directory.FullName}");
            return;
        }

        FileSystem.DeleteDirectory(
            directory.FullName,
            UIOption.OnlyErrorDialogs,
            RecycleOption.SendToRecycleBin
        );
        foreach (
            var gameBackup in directory.Parent?.GetFiles($"{directory.Name}_backup_*.zip") ?? []
        )
        {
            FileSystem.DeleteFile(
                gameBackup.FullName,
                UIOption.OnlyErrorDialogs,
                RecycleOption.SendToRecycleBin
            );
        }

        s_logger.Info($"Moved Copy To The Recycle Bin Path={directory.FullName}");
    }

    private static string GetSavegamePathFromAppData()
    {
        if (AppInfo.SandboxRoot is { } sandbox)
        {
            return Path.Combine(sandbox, "Saves");
        }

        var appDataPath = Path.GetDirectoryName(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        );
        return Path.Combine(appDataPath ?? "", "LocalLow", "Endnight", "SonsOfTheForest", "Saves");
    }
}
