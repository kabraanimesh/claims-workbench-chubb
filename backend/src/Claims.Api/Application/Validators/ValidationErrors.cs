using Claims.Api.Application.Common;

namespace Claims.Api.Application.Validators;

/// <summary>Collects field errors and turns them into one 400 <see cref="Error"/>.</summary>
internal sealed class ValidationErrors
{
    private readonly Dictionary<string, List<string>> _fields = new(StringComparer.Ordinal);

    public ValidationErrors Require(bool condition, string field, string message)
    {
        if (!condition)
        {
            if (!_fields.TryGetValue(field, out var list)) _fields[field] = list = [];
            list.Add(message);
        }
        return this;
    }

    public Error? ToError() => _fields.Count == 0
        ? null
        : Error.Validation("validation.failed", "One or more fields are invalid.",
            _fields.ToDictionary(f => f.Key, f => f.Value.ToArray(), StringComparer.Ordinal));
}
