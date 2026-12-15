using System.Security.Cryptography;
using System.Text;

namespace StudentLabor.Application.Features.AI;

public sealed class KnowledgeService(IAiProvider provider, IKnowledgeRepository repository, AiSettings settings)
{
    public async Task<int> IngestAsync(KnowledgeInput input, CancellationToken ct)
    {
        EnsureConfigured();
        var validation = new InputValidation();
        input = input with
        {
            SourceLabel = validation.Required(input.SourceLabel, 120, "sourceLabel"),
            Title = validation.Required(input.Title, 200, "title"),
            Version = validation.Required(input.Version, 40, "version")
        };
        validation.Check();
        if (string.IsNullOrWhiteSpace(input.Markdown) || input.Markdown.Length > 120_000)
            throw AppException.Invalid(new() { ["document"] = ["Tài liệu Markdown phải có từ 1 đến 120.000 ký tự."] });
        var markdown = input.Markdown.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(markdown)));
        var index = new KnowledgeIndex(input, hash, settings.EmbeddingModel, settings.EmbeddingDimensions);
        if (await repository.IsActiveAsync(index, ct)) return 0;
        var requestId = Guid.NewGuid();
        var embedded = new List<EmbeddedPiece>();
        foreach (var piece in Chunk(markdown))
        {
            var vector = await provider.EmbedAsync($"{piece.Section}\n{piece.Content}", requestId, ct);
            ValidateVector(vector);
            embedded.Add(new(piece.Section, piece.Content, vector));
        }
        if (embedded.Count == 0)
            throw AppException.Invalid(new() { ["document"] = ["Không tìm thấy văn bản để lập chỉ mục."] });
        await repository.PublishAsync(index, embedded, ct);
        return embedded.Count;
    }

    public async Task<IReadOnlyList<KnowledgeHit>> SearchAsync(string query, Guid requestId, CancellationToken ct)
    {
        EnsureConfigured();
        var vector = await provider.EmbedAsync(query, requestId, ct);
        ValidateVector(vector);
        var candidates = await repository.SearchAsync(settings.EmbeddingModel, vector, settings.TopK, ct);
        return candidates.Where(x => double.IsFinite(x.CosineDistance) &&
            x.CosineDistance <= settings.MaxCosineDistance).ToArray();
    }

    internal static IEnumerable<KnowledgePiece> Chunk(string markdown)
    {
        var section = "Nội dung";
        var block = new StringBuilder();
        foreach (var line in markdown.Split('\n'))
        {
            if (line.StartsWith('#') && line.TrimStart('#').StartsWith(' '))
            {
                foreach (var piece in SplitBlock(section, block.ToString())) yield return piece;
                block.Clear();
                section = line.TrimStart('#').Trim();
                if (section.Length > 180) section = section[..180];
                continue;
            }
            block.AppendLine(line.Trim());
        }
        foreach (var piece in SplitBlock(section, block.ToString())) yield return piece;
    }

    private static IEnumerable<KnowledgePiece> SplitBlock(string section, string input)
    {
        const int max = 950;
        const int overlap = 120;
        var remaining = input.Trim();
        while (remaining.Length > max)
        {
            var end = remaining.LastIndexOfAny([' ', '\n'], max);
            if (end < max / 2) end = max;
            if (char.IsLowSurrogate(remaining[end])) end--;
            yield return new(section, remaining[..end].Trim());
            var next = remaining.IndexOfAny([' ', '\n'], end - overlap, overlap);
            if (next < 0) next = end;
            if (char.IsLowSurrogate(remaining[next])) next--;
            remaining = remaining[next..].TrimStart();
        }
        if (remaining.Length > 0) yield return new(section, remaining);
    }

    private void ValidateVector(float[] vector)
    {
        if (vector.Length != settings.EmbeddingDimensions || vector.Any(x => !float.IsFinite(x)) ||
            vector.All(x => x == 0f))
            throw new AppException("AI_EMBEDDING_INVALID", "Vector trả về không phù hợp cấu hình.", 503);
    }

    private void EnsureConfigured()
    {
        if (!settings.Configured)
            throw new AppException("AI_NOT_CONFIGURED", "Trợ lý AI chưa được cấu hình.", 503);
    }
}
