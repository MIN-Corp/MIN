using System.ComponentModel.DataAnnotations;
using System.Linq;
using MIN.Core.Identity.Contracts.Helpers;

namespace MIN.Desktop.Infrastructure.Validators;

/// <summary>
/// Проверяет, можно ли использовать значение в качестве имени участника
/// </summary>
public sealed class ParticipantNameAttribute : TypedValidationAttribute<string>
{
    /// <inheritdoc />
    protected override ValidationResult? IsValid(string? value, ValidationContext context)
    {
        if (value == null)
        {
            return ValidationResult.Success;
        }
        if (value.Length > ParticipantNameSanitizer.MaxNameLength)
        {
            return new ValidationResult($"{context.DisplayName} не может быть больше {ParticipantNameSanitizer.MaxNameLength} символов");
        }
        var indexOfAny = value.IndexOfAny(ParticipantNameSanitizer.ForbiddenCharacters);
        return indexOfAny > -1
            ? new ValidationResult($"{context.DisplayName} не может содержать '{value[indexOfAny]}'." +
                                   $"Вот запрещённые символы: {string.Join(' ', ParticipantNameSanitizer.ForbiddenCharacters.Where(c => c > 31))}")
            : ValidationResult.Success;
    }
}
