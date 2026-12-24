using System;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MIN.Desktop.ViewModels.Pages;
using MIN.Desktop.Views.Base;

namespace MIN.Desktop.Views.Views.Left;

/// <summary>
/// Страница боковой панели
/// </summary>
public partial class SettingsSideBarView : RoutableViewBase<SettingsSideBarViewModel>
{
    private readonly DispatcherTimer logTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private bool suppressClick;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="SettingsSideBarView"/>
    /// </summary>
    public SettingsSideBarView()
    {
        InitializeComponent();
        logTimer.Tick += LogTimerOnTick;

        ReportIssueButton.AddHandler(PointerPressedEvent, IssueButton_OnPointerPressed,
            RoutingStrategies.Bubble, handledEventsToo: true);
        ReportIssueButton.AddHandler(PointerReleasedEvent, IssueButton_OnPointerReleased,
            RoutingStrategies.Bubble, handledEventsToo: true);
        ReportIssueButton.AddHandler(PointerCaptureLostEvent, IssueButton_OnPointerCaptureLost,
            RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>
    /// Открывает окно логов после удержания кнопки в течение 3 секунд
    /// </summary>
    private async void LogTimerOnTick(object? sender, EventArgs e)
    {
        logTimer.Stop();
        suppressClick = true;

        if (DataContext is not SettingsSideBarViewModel vm)
        {
            return;
        }

        await vm.OpenLogsAsync();
    }

    /// <summary>
    /// Запускает таймер удержания кнопки
    /// </summary>
    private void IssueButton_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        suppressClick = false;
        logTimer.Stop();
        logTimer.Start();
    }

    /// <summary>
    /// Останавливает таймер при отпускании кнопки
    /// </summary>
    private void IssueButton_OnPointerReleased(object? sender, PointerReleasedEventArgs e)
        => logTimer.Stop();

    /// <summary>
    /// Останавливает таймер при потере захвата курсора
    /// </summary>
    private void IssueButton_OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
        => logTimer.Stop();

    /// <summary>
    /// Открывает ссылку на issues, если кнопка не была удержана 3 секунды
    /// </summary>
    private void IssueButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (suppressClick)
        {
            suppressClick = false;
            return;
        }

        if (DataContext is not SettingsSideBarViewModel vm)
        {
            return;
        }

        vm.AnnounceErrorAtIssuesCommand.Execute(null);
    }
}
