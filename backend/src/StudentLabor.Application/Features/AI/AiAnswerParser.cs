using System.Text;
using System.Text.Json;

namespace StudentLabor.Application.Features.AI;

public sealed record ParsedAiAnswer(string Answer, Guid[] CitationChunkIds);

public static class AiAnswerParser
{
    public static ParsedAiAnswer? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 4000) return null;
        var start = text.IndexOf('{');
        if (start < 0) return null;
        var bytes = Encoding.UTF8.GetBytes(text[start..]);
        try
        {
            var reader = new Utf8JsonReader(bytes);
            using var document = JsonDocument.ParseValue(ref reader);
            var trailing = Encoding.UTF8.GetString(bytes.AsSpan((int)reader.BytesConsumed)).Trim();
            if (trailing.Length > 0 && trailing != "```") return null;
            var root = document.RootElement;
            var properties = root.EnumerateObject().ToArray();
            if (properties.Length != 2 || properties.Select(x => x.Name).Distinct().Count() != 2 ||
                !root.TryGetProperty("answer", out var answer) || answer.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(answer.GetString()) ||
                !root.TryGetProperty("citationChunkIds", out var ids) || ids.ValueKind != JsonValueKind.Array ||
                ids.GetArrayLength() > 10) return null;
            var citations = new List<Guid>();
            foreach (var id in ids.EnumerateArray())
            {
                if (id.ValueKind != JsonValueKind.String || !id.TryGetGuid(out var value) || value == Guid.Empty)
                    return null;
                citations.Add(value);
            }
            return new(answer.GetString()!.Trim(), citations.Distinct().ToArray());
        }
        catch (JsonException) { return null; }
    }
}
