using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MIN.Desktop.Contracts.Enums;
using MIN.Desktop.ViewModels.Base;

namespace MIN.Desktop.ViewModels.Modals;

/// <summary>
/// Модель окна выбора действия при занятости порта при хостинге комнаты
/// </summary>
public partial class PortOccupiedViewModel : ModalViewModelBase
{
    /// <summary>
    /// Желанный порт
    /// </summary>
    [ObservableProperty]
    public partial string Notification { get; set; } = string.Empty;

    /// <summary>
    /// Выбор действия
    /// </summary>
    public PortOccupiedChoice Choice { get; private set; } = PortOccupiedChoice.Cancel;

    /// <summary>
    /// Построить текст уведомления из порта
    /// </summary>
    public void BuildNotificationMessage(ushort preferredPort)
    {
        Notification = $"Порт {preferredPort} занят другой комнатой, или другим приложением. " +
                     $"Хотите выбрать {preferredPort}+1 (следующий) порт? Если да, вам стоит предупредить всех участников.";
    }

    [RelayCommand]
    private void Cancel()
    {
        Choice = PortOccupiedChoice.Cancel;
        CloseByCode();
    }

    [RelayCommand]
    private void UseNextFree()
    {
        Choice = PortOccupiedChoice.UseNextFree;
        CloseByCode();
    }
}
