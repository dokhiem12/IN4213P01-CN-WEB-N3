using System.Text;

namespace StudentLabor.Application.Features.AI;

/// <summary>
/// Conservative preflight accounting for byte-level BPE models (Qwen/OpenAI).
/// Text uses its UTF-8 byte count as a token upper bound; framing has a separate
/// allowance. This is not billed usage or an exact model-specific tokenizer.
/// </summary>
public sealed class AiContextBudget(AiSettings settings)
{
    public int InputAllowance => settings.MaxContextTokens - settings.MaxOutputTokens - settings.ReservedContextTokens;

    public static long EstimateInputTokens(IReadOnlyList<AiMessage> messages, IReadOnlyList<AiTool> tools)
    {
        long tokens = 256;
        foreach (var message in messages)
        {
            tokens += 64 + Bytes(message.Role) + Bytes(message.Text) + Bytes(message.CallId);
            foreach (var call in message.Calls ?? [])
                tokens += 64 + Bytes(call.Id) + Bytes(call.Name) + Bytes(call.Arguments);
        }
        foreach (var tool in tools)
            tokens += 128 + Bytes(tool.Name) + Bytes(tool.Description) + Bytes(tool.Parameters);
        return tokens;
    }

    public void TrimHistoryAndValidate(List<AiMessage> messages, IReadOnlyList<AiTool> tools, AiMessage currentQuestion)
    {
        while (EstimateInputTokens(messages, tools) > InputAllowance)
        {
            var currentIndex = messages.FindIndex(message => ReferenceEquals(message, currentQuestion));
            // Remove complete oldest question/answer pairs. Never split tool calls
            // from their results, remove the system policy, or drop the current user.
            if (currentIndex > 2 && messages[1].Role == "user" && messages[2].Role == "assistant" &&
                messages[2].Calls is not { Count: > 0 })
                messages.RemoveRange(1, 2);
            else
                throw new AppException("AI_CONTEXT_LIMIT", "Ngữ cảnh quá dài. Vui lòng thu hẹp câu hỏi hoặc tạo hội thoại mới.", 422);
        }
    }

    private static int Bytes(string? value) => value is null ? 0 : Encoding.UTF8.GetByteCount(value);
}
