using System.Globalization;
using System.Reflection;
using MIN.Cli.Contracts.Attributes;
using MIN.Cli.Contracts.Exceptions;

namespace MIN.Cli.Infrastructure.Services;

/// <summary>
/// Привязывает токены аргументов к шаблонному типу команды
/// </summary>
public static class CliArgsBinder
{
    /// <summary>
    /// Создать экземпляр шаблона из токенов; бросает <see cref="CliArgsException"/> при ошибках
    /// </summary>
    public static T Bind<T>(IReadOnlyList<string> tokens) where T : new()
    {
        var template = new T();
        var properties = typeof(T).GetProperties()
            .Where(p => p.CanWrite)
            .ToList();

        var options = properties
            .Select(p => new OptionBinding(p, p.GetCustomAttribute<CliOptionAttribute>()))
            .Where(b => b.Attribute != null)
            .Select(b => b with { Attribute = b.Attribute! })
            .ToDictionary(b => b.Attribute!.Name, StringComparer.OrdinalIgnoreCase);

        var positionals = properties
            .Select(p => new PositionalBinding(p, p.GetCustomAttribute<CliPositionalAttribute>()))
            .Where(b => b.Attribute != null)
            .Select(b => b with { Attribute = b.Attribute! })
            .OrderBy(b => b.Attribute!.Index)
            .ToList();

        var filledOptions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var positionalValues = new List<string>();

        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];

            if (token.StartsWith("--", StringComparison.Ordinal))
            {
                i = BindOption(template, options, filledOptions, token, tokens, i);
            }
            else
            {
                positionalValues.Add(token);
            }
        }

        for (var i = 0; i < positionalValues.Count; i++)
        {
            if (i >= positionals.Count)
            {
                throw new CliArgsException($"Лишний аргумент: {positionalValues[i]}");
            }

            var positional = positionals[i];
            positional.Property.SetValue(template, ConvertValue(positional.Property, positionalValues[i], positional.Attribute!.Index.ToString(CultureInfo.InvariantCulture)));
        }

        foreach (var positional in positionals.Where(positional => positional.Attribute!.Required && positionalValues.Count <= positional.Attribute.Index))
        {
            throw new CliArgsException($"Отсутствует обязательный аргумент: {positional.Attribute!.Meta ?? positional.Property.Name}");
        }

        foreach (var option in options.Values.Where(option => option.Attribute!.Required && !filledOptions.Contains(option.Attribute.Name)))
        {
            throw new CliArgsException($"Отсутствует обязательный параметр: --{option.Attribute!.Name}");
        }

        return template;
    }

    /// <summary>
    /// Построить строку использования по шаблонному типу (для help и ошибок)
    /// </summary>
    public static string BuildUsage(Type templateType)
    {
        var positionals = templateType.GetProperties()
            .Select(p => p.GetCustomAttribute<CliPositionalAttribute>())
            .Where(a => a != null)
            .Cast<CliPositionalAttribute>()
            .OrderBy(a => a.Index)
            .ToList();

        var options = templateType.GetProperties()
            .Select(p => (Property: p, Attribute: p.GetCustomAttribute<CliOptionAttribute>()))
            .Where(x => x.Attribute != null)
            .ToList();

        var parts = (from positional in positionals let meta = positional.Meta ?? "аргумент" select positional.Required ? $"<{meta}>" : $"[{meta}]").ToList();

        foreach (var (property, attribute) in options)
        {
            var isBool = Nullable.GetUnderlyingType(property.PropertyType) == typeof(bool)
                || property.PropertyType == typeof(bool);
            var usage = isBool
                ? $"--{attribute!.Name}"
                : $"--{attribute!.Name} <{attribute.Meta ?? "значение"}>";
            parts.Add(attribute.Required ? usage : $"[{usage}]");
        }

        return string.Join(' ', parts);
    }

    private static int BindOption(
        object template,
        IReadOnlyDictionary<string, OptionBinding> options,
        ISet<string> filledOptions,
        string token,
        IReadOnlyList<string> tokens,
        int index)
    {
        var namePart = token[2..];
        string? inlineValue = null;
        var eqIndex = namePart.IndexOf('=');

        if (eqIndex >= 0)
        {
            inlineValue = namePart[(eqIndex + 1)..];
            namePart = namePart[..eqIndex];
        }

        if (!options.TryGetValue(namePart, out var option))
        {
            throw new CliArgsException($"Неизвестный параметр: --{namePart}");
        }

        var propertyType = option.Property.PropertyType;
        var isBool = propertyType == typeof(bool) || Nullable.GetUnderlyingType(propertyType) == typeof(bool);

        if (isBool)
        {
            var value = inlineValue ?? "true";
            option.Property.SetValue(template, ConvertValue(option.Property, value, namePart));
            filledOptions.Add(namePart);
            return index;
        }

        string valueToken;

        if (inlineValue != null)
        {
            valueToken = inlineValue;
        }
        else if (index + 1 < tokens.Count && !tokens[index + 1].StartsWith("--", StringComparison.Ordinal))
        {
            valueToken = tokens[index + 1];
            index++;
        }
        else
        {
            throw new CliArgsException($"Параметр --{namePart} ожидает значение");
        }

        option.Property.SetValue(template, ConvertValue(option.Property, valueToken, namePart));
        filledOptions.Add(namePart);
        return index;
    }

    private static object ConvertValue(PropertyInfo property, string value, string name)
    {
        var targetType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

        try
        {
            return targetType == typeof(string) ? value : Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
        }
        catch (Exception)
        {
            throw new CliArgsException($"Неверное значение для {name}: {value}");
        }
    }

    private sealed record OptionBinding(PropertyInfo Property, CliOptionAttribute? Attribute);

    private sealed record PositionalBinding(PropertyInfo Property, CliPositionalAttribute? Attribute);
}
