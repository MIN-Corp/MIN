using CommunityToolkit.Mvvm.ComponentModel;
using MIN.Desktop.ViewModels.Base;

namespace MIN.Desktop.ViewModels.Modals;

/// <summary>
/// Модель окна правил комнаты
/// </summary>
public partial class RoomRulesViewModel : ModalViewModelBase
{
    /// <summary>
    /// Название комнаты
    /// </summary>
    [ObservableProperty]
    public partial string RoomName { get; set; } = "";

    /// <summary>
    /// Текст правил комнаты
    /// </summary>
    [ObservableProperty]
    public partial string Rules { get; set; } = "";
}
