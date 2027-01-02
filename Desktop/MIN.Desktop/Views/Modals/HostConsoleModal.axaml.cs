using MIN.Desktop.Contracts.Attributes;
using MIN.Desktop.ViewModels.Modals;
using MIN.Desktop.Views.Base;

namespace MIN.Desktop.Views.Modals;

/// <summary>
/// Окно консоли удалённых команд хоста
/// </summary>
[ModalForViewModel(typeof(HostConsoleViewModel))]
public partial class HostConsoleModal : ModalViewBase
{
    /// <summary>
    /// Инициализирует новый экземпляр <see cref="HostConsoleModal"/>
    /// </summary>
    public HostConsoleModal()
    {
        InitializeComponent();
    }
}
