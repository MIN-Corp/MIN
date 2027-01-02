namespace MIN.FileTransfer.Messaging.Enums;

/// <summary>
/// Направление передачи файла
/// </summary>
public enum FileTransferDirection
{
    /// <summary>
    /// Выгрузить файл на сервер
    /// </summary>
    Upload,

    /// <summary>
    /// Загрузить файл с сервера
    /// </summary>
    Download,
}
