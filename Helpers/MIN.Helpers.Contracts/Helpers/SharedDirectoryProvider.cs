namespace MIN.Helpers.Contracts.Helpers;

/// <summary>
/// Помощник в получении папки, где хранятся общие данные
/// </summary>
public static class SharedDirectoryProvider
{
    /// <summary>
    /// Получить путь к папке, где хранятся общие данные
    /// </summary>
    public static string GetSharedDirectory()
    {
        var roamingDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MIN", "Shared");
        var legacyDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MIN", "Shared");

        if (Directory.Exists(roamingDirectory) || !Directory.Exists(legacyDirectory))
        {
            return roamingDirectory;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(roamingDirectory)!);
            Directory.Move(legacyDirectory, roamingDirectory);
            return roamingDirectory;
        }
        catch (Exception)
        {
            return legacyDirectory;
        }
    }
}
