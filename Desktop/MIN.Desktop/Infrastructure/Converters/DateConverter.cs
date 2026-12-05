using System;
using System.Globalization;

namespace MIN.Desktop.Infrastructure.Converters;

/// <summary>
/// Режим форматирования времени
/// </summary>
internal enum DateMode
{
    /// <summary>
    /// Относительно от текущего времени
    /// </summary>
    Relative,

    /// <summary>
    /// Короткая дата
    /// </summary>
    Short
}

/// <summary>
/// Форматирует связанное значение в виде относительной строки даты, полученной из значения типа DateTime.
/// </summary>
internal sealed class DateConverter : Converter<DateConverter>
{
    private const float DaysInYear = 365.2425f;
    private const float MeanDaysInMonth = DaysInYear / 12f;

    /// <summary>
    /// Культура форматирования дат
    /// </summary>
    private readonly static CultureInfo russianCulture = CultureInfo.GetCultureInfo("ru-RU");

    public override object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var mode = parameter is DateMode dm ? dm : DateMode.Relative;

        return value switch
        {
            DateTime dateTime => Format(dateTime, mode),
            DateTimeOffset dateTimeOffset => Format(dateTimeOffset.DateTime, mode),
            DateOnly dateOnly => Format(dateOnly.ToDateTime(TimeOnly.MinValue), mode),
            string text when DateTimeOffset.TryParse(text, out var offset) => Format(offset.DateTime, mode),
            _ => throw new ArgumentException($"Value must be DateTime, DateTimeOffset, DateOnly, or parsable string", nameof(value))
        };
    }

    private string Format(DateTime date, DateMode mode)
    {
        var delta = DateTimeOffset.UtcNow - date;

        return mode switch
        {
            DateMode.Short => FormatShort(date, delta),
            _ => FormatRelative(delta)
        };
    }

    private static string FormatShort(DateTime date, TimeSpan delta) =>
        delta switch
        {
            { TotalDays: < 1 } => date.ToString("t", russianCulture),
            { TotalDays: < 2 } => date.ToString("dddd", russianCulture),
            { TotalDays: < MeanDaysInMonth } => date.ToString("M", russianCulture),
            _ => date.ToString("d", russianCulture),
        };

    private static string FormatRelative(TimeSpan delta) =>
        delta switch
        {
            { TotalSeconds: < 1 } => "сейчас",
            { TotalSeconds: < 2 } => "секунду назад",
            { TotalMinutes: < 1 } => $"{(int)delta.TotalSeconds} секунд назад",
            { TotalMinutes: < 2 } => "минуту назад",
            { TotalMinutes: < 45 } => $"{(int)delta.TotalMinutes} минут назад",
            { TotalHours: < 1.5 } => "час назад",
            { TotalDays: < 1 } => $"{(int)delta.TotalHours} часов назад",
            { TotalDays: < 2 } => "вчера",
            { TotalDays: < MeanDaysInMonth } => $"{(int)delta.TotalDays} дней назад",
            { TotalDays: < MeanDaysInMonth * 2 } => "месяц назад",
            { TotalDays: < DaysInYear } => $"{(int)(delta.TotalDays / MeanDaysInMonth)} месяцев назад",
            { TotalDays: < DaysInYear * 2 } => "год назад",
            _ => $"{(int)(delta.TotalDays / DaysInYear)} лет назад"
        };
}
