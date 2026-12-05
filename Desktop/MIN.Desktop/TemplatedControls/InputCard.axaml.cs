using Avalonia;
using Avalonia.Controls;

namespace MIN.Desktop.TemplatedControls;

/// <summary>
/// Карточка поля ввода: иконка с заголовком, произвольное содержимое и описание
/// </summary>
public class InputCard : ContentControl
{
    /// <summary>
    /// Свойство заголовка
    /// </summary>
    public readonly static StyledProperty<string> HeaderProperty =
        AvaloniaProperty.Register<InputCard, string>(nameof(Header), string.Empty);

    /// <summary>
    /// Свойство пути к иконке
    /// </summary>
    public readonly static StyledProperty<string?> IconPathProperty =
        AvaloniaProperty.Register<InputCard, string?>(nameof(IconPath));

    /// <summary>
    /// Свойство описания под содержимым
    /// </summary>
    public readonly static StyledProperty<string?> InfoProperty =
        AvaloniaProperty.Register<InputCard, string?>(nameof(Info));

    /// <summary>
    /// Заголовок карточки
    /// </summary>
    public string Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    /// <summary>
    /// Путь к иконке рядом с заголовком
    /// </summary>
    public string? IconPath
    {
        get => GetValue(IconPathProperty);
        set => SetValue(IconPathProperty, value);
    }

    /// <summary>
    /// Описание, выводимое под содержимым
    /// </summary>
    public string? Info
    {
        get => GetValue(InfoProperty);
        set => SetValue(InfoProperty, value);
    }
}
