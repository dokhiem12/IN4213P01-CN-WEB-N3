namespace StudentLabor.Infrastructure.AI;
public sealed class AiPolicyOptions
{
    public int TopK { get; set; } = 6;
    // Measured with embeddinggemma:300m on short Vietnamese questions: 0.45 dropped most correct sections (README, "AiPolicy").
    public double MaxCosineDistance { get; set; } = 0.6;
    public int PendingMinutes { get; set; } = 5;
    public int RequestTimeoutSeconds { get; set; } = 30;
    public int MaxToolRounds { get; set; } = 4;
    public int MaxInputCharacters { get; set; } = 4000;
    public int MaxContextTokens { get; set; } = 32768;
    public int ReservedContextTokens { get; set; } = 1024;

    public void Validate()
    {
        if (TopK is < 1 or > 10 || !double.IsFinite(MaxCosineDistance) || MaxCosineDistance is < 0 or > 2 ||
            PendingMinutes is < 1 or > 15 || RequestTimeoutSeconds is < 1 or > 60 ||
            MaxToolRounds is < 1 or > 4 || MaxInputCharacters is < 1 or > 4000 ||
            MaxContextTokens is < 2048 or > 131072 || ReservedContextTokens is < 128 or > 8192 ||
            ReservedContextTokens + 1024 >= MaxContextTokens)
            throw new InvalidOperationException("Invalid AiPolicy configuration.");
    }
}
