using MIN.Desktop.Contracts.Attributes;
using MIN.Desktop.ViewModels.Modals;
using MIN.Desktop.Views.Base;

namespace MIN.Desktop.Views.Modals;

/// <summary>
/// Окно условий использования
/// </summary>
[ModalForViewModel(typeof(TermsViewModel))]
public partial class TermsModal : ModalViewBase
{
    /// <summary>
    /// Инициализирует новый экземпляр <see cref="TermsModal"/>
    /// </summary>
    public TermsModal()
    {
        InitializeComponent();
    }
}
