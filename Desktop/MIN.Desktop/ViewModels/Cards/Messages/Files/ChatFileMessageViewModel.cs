using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Input.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MIN.Core.Entities.Contracts.Models;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Desktop.Contracts.Interfaces;
using MIN.Desktop.Contracts.Models.Enums;
using MIN.Desktop.Infrastructure.Services;
using MIN.FileTransfer.DI.FeatureCollection;
using MIN.FileTransfer.Messaging;

namespace MIN.Desktop.ViewModels.Cards.Messages.Files;

public partial class ChatFileMessageViewModel : ChatFileBaseMessageViewModel
{
    [ObservableProperty]
    public partial string InteractionFileStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string UniversalFileStatus { get; set; } = string.Empty;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Openasinfo
    {
        public string? pszFile;
        public string? pszClass;
        public int oaifFlags;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Error)]
    private static extern int SHOpenWithDialog(IntPtr hwndParent, ref Openasinfo info);

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="ChatFileMessageViewModel"/>
    /// </summary>
    public ChatFileMessageViewModel(IFileTransferFeatureCollection fileTransferFeatureCollection,
        IDialogService dialogService,
        IEventScope roomScope,
        FileMetadataMessage fileMetadataMessage,
        Thickness timePadding,
        ParticipantInfo localParticipant,
        bool isHostMessage,
        bool removeHeaders,
        IClipboard? clipboard,
        bool isAvailableForNetwork)
        : base(fileTransferFeatureCollection, dialogService, roomScope, fileMetadataMessage,
            timePadding, localParticipant, isHostMessage, removeHeaders, clipboard, isAvailableForNetwork)
    { }

    /// <inheritdoc />
    protected override void FillLabels()
    {
        UniversalFileStatus = FileTransferFeatureCollection.FileHelperService
            .FormatFileSize(FileMetadataMessage.FileSize);
        InteractionFileStatus = CachedFormat;
    }

    /// <inheritdoc />
    protected override void OnTransferProgressUpdated(string formattedReceived, string formattedTotal)
        => UniversalFileStatus = $"{formattedReceived} / {formattedTotal}";

    /// <inheritdoc />
    protected override void OnTransferFailed(string errorMessage)
        => UniversalFileStatus = $"Ошибка: {errorMessage}";

    /// <inheritdoc />
    protected override void OnTransferAssembling()
        => UniversalFileStatus = "Сборка файла…";

    /// <inheritdoc />
    protected override void OnTransferCompleted()
        => UniversalFileStatus = FileTransferFeatureCollection.FileHelperService
            .FormatFileSize(FileMetadataMessage.FileSize);

    [RelayCommand]
    private void InteractionMouseEnter()
    {
        InteractionFileStatus = string.Empty;
        UpdateDownloadState();
    }

    [RelayCommand]
    private void InteractionMouseLeave()
    {
        if (FileDownloadState is not (FileDownloadState.IsDownloading or FileDownloadState.Assembling))
        {
            FileDownloadState = FileDownloadState.None;
        }
        InteractionFileStatus = CachedFormat;
    }

    [RelayCommand]
    private void InteractionClick()
    {
        if (IsAssembling)
        {
            return;
        }

        if (IsTransferring)
        {
            InvokeCancelRequested();
            IsTransferring = false;
            return;
        }

        if (Downloaded)
        {
            var path = FileMetadataMessage.FilePath;

            if (!Path.Exists(path))
            {
                InAppNotifier.Warning("Файл не нашёлся");
                Downloaded = false;
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            // ERROR_NO_ASSOCIATION — "Приложение не найдено"
            catch (Win32Exception)
            {
                var info = new Openasinfo { pszFile = path, oaifFlags = 0x1 | 0x4 };
                var result = SHOpenWithDialog(IntPtr.Zero, ref info);
                if (result != 0)
                {
                    InAppNotifier.Error($"Не удалось открыть файл: Приложение не выбрано");
                }
            }
            catch (Exception ex)
            {
                InAppNotifier.Error($"Не удалось открыть файл: {ex.Message}");
            }
        }
        else
        {
            InvokeDownloadRequested();
        }
    }
}
