using MIN.Desktop.Contracts.Attributes;
using MIN.Desktop.ViewModels.Modals;
using MIN.Desktop.Views.Base;

namespace MIN.Desktop.Views.Modals;

/// <summary>
/// Всплывающее окно выбора действия при занятости порта при хостинге комнаты
/// </summary>
[ModalForViewModel(typeof(PortOccupiedViewModel))]
public partial class PortOccupiedModal : ModalViewBase
{
    /// <summary>
    /// Инициализирует новый экземпляр <see cref="PortOccupiedModal"/>
    /// </summary>
    public PortOccupiedModal()
    {
        InitializeComponent();
    }
}
