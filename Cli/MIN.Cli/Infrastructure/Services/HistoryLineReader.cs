using MIN.Cli.Contracts.Interfaces;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Построчный ввод с постоянной историей: стрелки, Home/End, Backspace/Delete, Ctrl+C
/// </summary>
public class HistoryLineReader
{
    private const int PollIntervalMilliseconds = 50;

    private readonly IInputHistory history;
    private readonly ICliLifetime lifetime;
    private readonly List<string> historyList = [];
    private string liveBuffer = string.Empty;
    private string buffer = string.Empty;
    private int cursor;
    private int historyIndex;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="HistoryLineReader"/>
    /// </summary>
    public HistoryLineReader(IInputHistory history, ICliLifetime lifetime)
    {
        this.history = history;
        this.lifetime = lifetime;
        ReloadHistory();
    }

    /// <summary>
    /// Прочитать строку с поддержкой истории; null при Ctrl+C / Ctrl+D / конце ввода
    /// </summary>
    public string? Read()
    {
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine();
        }

        Console.TreatControlCAsInput = true;

        buffer = string.Empty;
        cursor = 0;
        historyIndex = historyList.Count;
        var startX = Console.CursorLeft;
        var startY = Console.CursorTop;

        Redraw(startX, startY);

        // Читаем через опрос KeyAvailable, а не блокирующий ReadKey:
        // отмену (SIGINT / docker stop) иначе не заметить до нажатия клавиши
        while (!lifetime.ReplToken.IsCancellationRequested)
        {
            if (!Console.KeyAvailable)
            {
                Thread.Sleep(PollIntervalMilliseconds);
                continue;
            }

            var key = Console.ReadKey(intercept: true);

            switch (key.Key)
            {
                case ConsoleKey.Enter:
                    Console.Out.Write(Environment.NewLine);

                    if (buffer.Length <= 0)
                    {
                        return buffer;
                    }

                    history.Add(buffer);
                    ReloadHistory();

                    return buffer;

                case ConsoleKey.Backspace:
                    if (cursor > 0)
                    {
                        buffer = buffer[..(cursor - 1)] + buffer[cursor..];
                        cursor--;
                        Redraw(startX, startY);
                    }

                    break;

                case ConsoleKey.Delete:
                    if (cursor < buffer.Length)
                    {
                        buffer = buffer[..cursor] + buffer[(cursor + 1)..];
                        Redraw(startX, startY);
                    }

                    break;

                case ConsoleKey.LeftArrow:
                    if (cursor > 0)
                    {
                        cursor--;
                        Redraw(startX, startY);
                    }

                    break;

                case ConsoleKey.RightArrow:
                    if (cursor < buffer.Length)
                    {
                        cursor++;
                        Redraw(startX, startY);
                    }

                    break;

                case ConsoleKey.Home:
                    cursor = 0;
                    Redraw(startX, startY);
                    break;

                case ConsoleKey.End:
                    cursor = buffer.Length;
                    Redraw(startX, startY);
                    break;

                case ConsoleKey.UpArrow:
                    if (historyList.Count == 0)
                    {
                        break;
                    }

                    if (historyIndex == historyList.Count)
                    {
                        liveBuffer = buffer;
                    }

                    historyIndex = Math.Max(0, historyIndex - 1);
                    buffer = historyList[historyIndex];
                    cursor = buffer.Length;
                    Redraw(startX, startY);
                    break;

                case ConsoleKey.DownArrow:
                    if (historyIndex >= historyList.Count)
                    {
                        break;
                    }

                    historyIndex++;

                    buffer = historyIndex == historyList.Count ? liveBuffer : historyList[historyIndex];

                    cursor = buffer.Length;
                    Redraw(startX, startY);
                    break;

                case ConsoleKey.C when key.Modifiers.HasFlag(ConsoleModifiers.Control):
                    Console.Out.Write(Environment.NewLine);

                    if (lifetime.ReplToken.IsCancellationRequested)
                    {
                        Environment.Exit(1);
                    }

                    lifetime.RequestExit();
                    return null;

                case ConsoleKey.D when key.Modifiers.HasFlag(ConsoleModifiers.Control) && buffer.Length == 0:
                    Console.Out.Write(Environment.NewLine);
                    return null;

                case ConsoleKey.Tab:
                    break; // автодополнение — позже

                default:
                    if (!char.IsControl(key.KeyChar))
                    {
                        buffer = buffer[..cursor] + key.KeyChar + buffer[cursor..];
                        cursor++;
                        Redraw(startX, startY);
                    }

                    break;
            }
        }

        // Токен отмены сработал (SIGINT / docker stop): выходим из чтения,
        // чтобы REPL дошёл до сохранения .mr-файлов комнат
        Console.Out.Write(Environment.NewLine);
        return null;
    }

    private void ReloadHistory()
    {
        historyList.Clear();
        historyList.AddRange(history.Entries);
    }

    private void Redraw(int startX, int startY)
    {
        var width = Math.Max(Console.BufferWidth, 1);

        MoveTo(startX, startY);
        Console.Out.Write(new string(' ', width - startX));

        MoveTo(startX, startY);
        Console.Out.Write(buffer);

        var offset = startX + cursor;
        MoveTo(offset % width, startY + (offset / width));
    }

    private static void MoveTo(int left, int top)
    {
        try
        {
            Console.SetCursorPosition(
                Math.Clamp(left, 0, Console.BufferWidth - 1),
                Math.Clamp(top, 0, Console.BufferHeight - 1));
        }
        catch (ArgumentOutOfRangeException)
        {
            // Не удалось спозиционировать курсор — редкий пограничный случай
        }
    }
}
