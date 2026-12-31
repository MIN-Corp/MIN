using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MIN.Core.Events.Contracts.Interfaces;
using MIN.Core.Events.Events;
using MIN.Desktop.ViewModels.Base;

namespace MIN.Desktop.ViewModels.Modals;

/// <summary>
/// Модель консоли удалённых команд хоста: журнал вывода сверху, строка ввода снизу
/// </summary>
public partial class HostConsoleViewModel : ModalViewModelBase, IDisposable
{
    private readonly IEventBus eventBus;
    private IEventScope? roomScope;

    /// <summary>
    /// Журнал консоли
    /// </summary>
    [ObservableProperty]
    public partial string ConsoleText { get; set; } = string.Empty;

    /// <summary>
    /// Введённая команда
    /// </summary>
    [ObservableProperty]
    public partial string CommandInput { get; set; } = string.Empty;

    /// <summary>
    /// Событие по нажатию на кнопку
    /// </summary>
    public Func<string, Task>? OnCommandSent { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="HostConsoleViewModel"/>
    /// </summary>
    public HostConsoleViewModel(IEventBus eventBus)
    {
        this.eventBus = eventBus;
    }

    partial void OnCommandInputChanged(string value) => SendCommandCommand.NotifyCanExecuteChanged();

    private bool IsCommandValid() => !string.IsNullOrWhiteSpace(CommandInput);

    /// <summary>
    /// Инициализировать консоль для комнаты (повторный вызов при возврате в окно безопасен)
    /// </summary>
    public void Init(Guid roomId)
    {
        roomScope?.Dispose();
        roomScope = eventBus.CreateScope(roomId);
        roomScope.Subscribe<AdminCommandResponseEvent>(OnResponse);

        if (ConsoleText.Length == 0)
        {
            Append("Консоль команд хоста. Доступные команды: kick, ban, unban, blacklist, participants, clear, help");
        }
    }

    /// <summary>
    /// Отправить введённую команду хосту
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsCommandValid))]
    private async Task SendCommand()
    {
        var command = CommandInput.Trim();
        if (command.Length == 0)
        {
            return;
        }

        CommandInput = string.Empty;
        Append($"> {command}");

        try
        {
            if (OnCommandSent != null)
            {
                await OnCommandSent.Invoke(command);
            }
        }
        catch (Exception ex)
        {
            Append($"[ошибка] {ex.Message}");
        }
    }

    private Task OnResponse(AdminCommandResponseEvent eventMessage, CancellationToken cancellationToken)
    {
        Append(eventMessage.IsSuccess ? eventMessage.Output : $"[отказ] {eventMessage.Output}");
        return Task.CompletedTask;
    }

    private void Append(string line)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => Append(line));
            return;
        }

        ConsoleText = ConsoleText.Length == 0 ? line : $"{ConsoleText}{Environment.NewLine}{line}";
    }

    /// <inheritdoc cref="IDisposable.Dispose"/>
    public override void Dispose()
    {
        base.Dispose();
        roomScope?.Dispose();
    }
}
