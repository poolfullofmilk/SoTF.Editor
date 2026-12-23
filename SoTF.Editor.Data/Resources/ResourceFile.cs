namespace SoTF.Editor.Data.Resources;

public static class ResourceFile
{
    public static string Read(string name)
    {
        using var stream = typeof(ResourceFile).Assembly.GetManifestResourceStream(
            $"{typeof(ResourceFile).Namespace}.{name}"
        ) ?? throw new FileNotFoundException($"Missing Embedded Resource {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
