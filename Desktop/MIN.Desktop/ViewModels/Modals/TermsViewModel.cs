using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MIN.Desktop.Contracts.Enums;
using MIN.Desktop.ViewModels.Base;
using MIN.Helpers.Contracts.Texts;

namespace MIN.Desktop.ViewModels.Modals;

/// <summary>
/// Модель окна условий использования
/// </summary>
public partial class TermsViewModel : ModalViewModelBase
{
    /// <summary>
    /// Версия условий
    /// </summary>
    public int Version => TermsConditions.Version;

    /// <summary>
    /// Текст условий
    /// </summary>
    public string Text => TermsConditions.Text;

    /// <summary>
    /// Режим просмотра: вместо «Принимаю»/«Отклонить» — «Закрыть»
    /// </summary>
    [ObservableProperty]
    public partial bool IsReviewMode { get; set; }

    /// <summary>
    /// Принять условия
    /// </summary>
    [RelayCommand]
    private void Accept() => Close(ButtonOptions.Ok);
}
