using System.Text;

namespace CSharpTranslationComponent.Core;

public interface ILanguagePreference
{
    string? Read();
    void Write(string languageCode);
}

/// <summary>Stores only a locale code; the caller supplies a per-user path.</summary>
public sealed class FileLanguagePreference(string path) : ILanguagePreference
{
    public string? Read()
    {
        if (!File.Exists(path)) return null;
        if (new FileInfo(path).Length > 256) throw new FormatException("Invalid language preference.");
        return File.ReadAllText(path, Encoding.UTF8).Trim();
    }

    public void Write(string languageCode)
    {
        string fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        string temporaryPath = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, languageCode, new UTF8Encoding(false));
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }
}
