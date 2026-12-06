namespace Ledger.Api.Common;

/// <summary>Collects field errors and throws one 400 with a readable, combined message.</summary>
public sealed class Validator
{
    private readonly List<string> _errors = [];

    public Validator Check(bool ok, string message)
    {
        if (!ok) _errors.Add(message);
        return this;
    }

    public string RequireText(string? value, string field, int maxLength)
    {
        var v = value?.Trim() ?? "";
        if (v.Length == 0) _errors.Add($"{field} is required.");
        else if (v.Length > maxLength) _errors.Add($"{field} must be at most {maxLength} characters.");
        return v;
    }

    public void ThrowIfInvalid()
    {
        if (_errors.Count > 0) throw ApiException.BadRequest(string.Join(" ", _errors));
    }
}
