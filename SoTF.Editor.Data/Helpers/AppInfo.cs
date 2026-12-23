using System.Reflection;

namespace SoTF.Editor.Data.Helpers;

public static class AppInfo
{
    public const string DisplayName = "SoTF Editor";
    public const string Author = "poolfullofmilk";
    public const string RepositoryUrl = "https://github.com/poolfullofmilk/SoTF.Editor";
    public const string LatestReleaseUrl = RepositoryUrl + "/releases/latest";
    private const string RepositoryApiUrl =
        "https://api.github.com/repos/" + Author + "/SoTF.Editor/";
    public const string ReleaseApiUrl = RepositoryApiUrl + "releases/tags/";
    public const string CompareApiUrl = RepositoryApiUrl + "compare/";
    public const string NoticesUrl = RepositoryUrl + "/blob/master/THIRD-PARTY-NOTICES.txt";

    public static Version Version { get; } =
        Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0);

    public static string? Commit { get; } =
        Assembly
            .GetEntryAssembly()
            ?.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "Commit")
            ?.Value;

    public static string VersionText { get; } = Version.ToString(Version.Build > 0 ? 3 : 2);

#if DEBUG
    public const string FolderName = "SoTF.Editor Debug";
#else
    public const string FolderName = "SoTF.Editor";
#endif

    public static readonly string? SandboxRoot = Environment.GetEnvironmentVariable(
        "SOTF_EDITOR_ROOT"
    )
        is { Length: > 0 } root
        ? Path.GetFullPath(root)
        : null;

    public static bool IsInSandbox(string path)
    {
        return SandboxRoot is { } sandbox
            && Path.GetFullPath(path)
                .StartsWith(
                    sandbox.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase
                );
    }

    public static readonly string DataDirectory = Path.Combine(
        SandboxRoot is { } sandbox
            ? Path.Combine(sandbox, "AppData")
            : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        FolderName
    );

    public static readonly string DocumentsDirectory = Path.Combine(
        SandboxRoot is { } sandbox
            ? Path.Combine(sandbox, "Documents")
            : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        FolderName
    );

    public static readonly string ExportsDirectory = Path.Combine(DocumentsDirectory, "Exports");

    public static readonly string LoadoutsDirectory = Path.Combine(DocumentsDirectory, "Loadouts");
}
