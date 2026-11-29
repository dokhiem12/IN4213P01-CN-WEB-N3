using System.Text.RegularExpressions;

namespace StudentLabor.Application.Features.AI;

public static partial class AiTextSafety
{
    public static string Redact(string text) => SensitivePattern().Replace(text, "[đã ẩn]");

    [GeneratedRegex(@"(?:(?:Bearer\s+)?eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}|freellmapi-[A-Za-z0-9_-]{16,}|sk-[A-Za-z0-9_-]{16,}|[\w.+-]+@[\w.-]+\.[A-Za-z]{2,}|\b\d{9,15}\b)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking, 100)]
    private static partial Regex SensitivePattern();
}
