using System;
using MIN.Desktop.Contracts.Attributes;
using MIN.Desktop.ViewModels.Modals;
using MIN.Desktop.Views.Base;

namespace MIN.Desktop.Views.Modals;

/// <summary>
/// Всплывающее окно обновления
/// </summary>
[ModalForViewModel(typeof(UpdateModalViewModel))]
public partial class UpdateModalView : ModalViewBase
{
    /// <summary>
    /// Инициализирует новый экземпляр <see cref="UpdateModalView"/>
    /// </summary>
    public UpdateModalView()
    {
        InitializeComponent();
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        (DataContext as UpdateModalViewModel)?.NotifyWindowClosed();
    }
}
