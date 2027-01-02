namespace StudentLabor.Application;

public sealed class AppException(string code, string message, int status = 409,
    IReadOnlyDictionary<string, string[]>? fieldErrors = null, int? retryAfterSeconds = null) : Exception(message)
{
    public string Code { get; } = code;
    public int Status { get; } = status;
    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; } = fieldErrors;
    public int? RetryAfterSeconds { get; } = retryAfterSeconds;

    public static AppException Invalid(Dictionary<string, string[]> errors) =>
        new("VALIDATION_ERROR", "Vui lòng kiểm tra dữ liệu đã nhập.", 400, errors);

    public static AppException Missing(string code, string message) => new(code, message, 404);
    public static AppException Forbidden() => new("FORBIDDEN", "Bạn không có quyền thực hiện thao tác này.", 403);
}

public sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, bool HasMore, int? TotalCount = null)
{
    public const int Size = 20;

    public static int Offset(int page)
    {
        if (page is < 1 or > 5000)
            throw AppException.Invalid(new() { ["page"] = ["Trang phải nằm trong khoảng 1–5000."] });
        return (page - 1) * Size;
    }

    public static Page<T> From(List<T> rows, int page, int? totalCount = null) =>
        new(rows.Take(Size).ToArray(), page, rows.Count > Size, totalCount);
}

public static class VietnamTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(7);

    public static DateTimeOffset StartOfDay(DateOnly date) =>
        new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), Offset).ToUniversalTime();

    public static (DateTimeOffset? From, DateTimeOffset? To) Filter(DateOnly? from, DateOnly? to)
    {
        if (from > to || from is { Year: < 2000 or > 2099 } || to is { Year: < 2000 or > 2099 })
            throw AppException.Invalid(new() { ["from"] = ["Khoảng ngày phải hợp lệ trong giai đoạn 2000–2099."] });
        return (from.HasValue ? StartOfDay(from.Value) : null,
            to.HasValue ? StartOfDay(to.Value.AddDays(1)) : null);
    }
}

public sealed class InputValidation
{
    private readonly Dictionary<string, string[]> errors = [];

    public string Required(string? value, int maximum, string field)
    {
        var result = value?.Trim() ?? "";
        if (result.Length == 0 || result.Length > maximum)
            Add(field, $"Nhập từ 1 đến {maximum} ký tự.");
        return result;
    }

    public void Add(string field, string message) => errors[field] = [message];

    public void Check()
    {
        if (errors.Count > 0) throw AppException.Invalid(errors);
    }
}
