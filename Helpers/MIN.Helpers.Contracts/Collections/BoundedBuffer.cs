namespace MIN.Helpers.Contracts.Collections;

/// <summary>
/// Потокобезопасная ограниченная коллекция: при переполнении самые старые элементы вытесняются
/// </summary>
public sealed class BoundedBuffer<T>
{
    private readonly Queue<T> items = new();
    private readonly object lockObj = new();

    /// <summary>
    /// Максимальное количество элементов
    /// </summary>
    public int Capacity { get; }

    /// <summary>
    /// Текущее количество элементов
    /// </summary>
    public int Count
    {
        get
        {
            lock (lockObj)
            {
                return items.Count;
            }
        }
    }

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="BoundedBuffer{T}"/>
    /// </summary>
    /// <param name="capacity">Максимальное количество элементов</param>
    public BoundedBuffer(int capacity)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Ёмкость должна быть положительной");
        }

        Capacity = capacity;
    }

    /// <summary>
    /// Добавить элемент, вытеснив самый старый при переполнении
    /// </summary>
    public void Add(T item)
    {
        lock (lockObj)
        {
            if (items.Count == Capacity)
            {
                items.Dequeue();
            }

            items.Enqueue(item);
        }
    }

    /// <summary>
    /// Снимок содержимого от старых к новым
    /// </summary>
    public IReadOnlyList<T> Snapshot()
    {
        lock (lockObj)
        {
            return items.ToArray();
        }
    }

    /// <summary>
    /// Очистить содержимое
    /// </summary>
    public void Clear()
    {
        lock (lockObj)
        {
            items.Clear();
        }
    }
}
