namespace MIN.Helpers.Updates.Contracts.Models;

/// <summary>
/// Описание релиза
/// </summary>
public class ReleaseInfo
{
    /// <summary>
    /// Описание релиза
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Ссылка на страницу релиза
    /// </summary>
    public string? Url { get; set; }
}
