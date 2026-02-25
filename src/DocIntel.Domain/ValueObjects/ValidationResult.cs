namespace DocIntel.Domain.ValueObjects;

public sealed record ValidationResult(
    bool IsValid,
    List<string> Errors,
    List<string> Warnings)
{
    public static ValidationResult Success() => new(true, [], []);
    public static ValidationResult WithWarnings(List<string> warnings) => new(true, [], warnings);
    public static ValidationResult WithErrors(List<string> errors) => new(false, errors, []);

    public static ValidationResult Combine(ValidationResult a, ValidationResult b) => new(
        a.IsValid && b.IsValid,
        [..a.Errors, ..b.Errors],
        [..a.Warnings, ..b.Warnings]);
}
