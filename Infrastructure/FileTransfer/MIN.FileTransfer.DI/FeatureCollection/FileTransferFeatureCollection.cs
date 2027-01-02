using MIN.FileTransfer.Services.Contracts.Interfaces;

namespace MIN.FileTransfer.DI.FeatureCollection;

/// <inheritdoc cref="IFileTransferFeatureCollection"/>
public class FileTransferFeatureCollection : IFileTransferFeatureCollection
{
    /// <inheritdoc cref="IChatFileService"/>
    public IChatFileService Chat { get; }

    /// <inheritdoc cref="IFileHelperService"/>
    public IFileHelperService Helper { get; }

    /// <inheritdoc cref="IFileStorageService"/>
    public IFileStorageService Storage { get; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="FileTransferFeatureCollection"/>
    /// </summary>
    public FileTransferFeatureCollection(IChatFileService chat,
        IFileHelperService helper,
        IFileStorageService storage)
    {
        Chat = chat;
        Helper = helper;
        Storage = storage;
    }
}
