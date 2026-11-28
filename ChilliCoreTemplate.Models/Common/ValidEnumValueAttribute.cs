using System;
using System.ComponentModel.DataAnnotations;

namespace ChilliCoreTemplate.Models;

/// <summary>
/// Rejects enum values that are not defined on the enum (e.g. an out of range number bound from a request).
/// A null value is valid; combine with [Required] to reject it.
/// </summary>
//https://stackoverflow.com/questions/50365711/how-to-handle-enum-as-string-binding-failure-when-enum-value-does-not-parse
public class ValidEnumValueAttribute : ValidationAttribute
{
    protected override ValidationResult IsValid(object value, ValidationContext validationContext)
    {
        if (value == null) return ValidationResult.Success;

        Type enumType = value.GetType();
        if (!enumType.IsEnum) return ValidationResult.Success;

        bool valid = Enum.IsDefined(enumType, value);

        if (!valid)
        {
            return new ValidationResult($"{value} is not a valid value for type {enumType.Name}");
        }

        return ValidationResult.Success;
    }
}
