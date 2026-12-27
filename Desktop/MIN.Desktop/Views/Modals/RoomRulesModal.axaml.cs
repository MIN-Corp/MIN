using MIN.Desktop.Contracts.Attributes;
using MIN.Desktop.ViewModels.Modals;
using MIN.Desktop.Views.Base;

namespace MIN.Desktop.Views.Modals;

/// <summary>
/// Окно правил комнаты для новых участников
/// </summary>
[ModalForViewModel(typeof(RoomRulesViewModel))]
public partial class RoomRulesModal : ModalViewBase
{
    /// <summary>
    /// Инициализирует новый экземпляр <see cref="RoomRulesModal"/>
    /// </summary>
    public RoomRulesModal()
    {
        InitializeComponent();
    }
}
