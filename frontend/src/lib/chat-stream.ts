import { apiRequest, ApiError, type Chat, type Session } from "@/lib/api";

export async function streamChat(
  conversationId: string,
  session: Session,
  message: string,
  signal: AbortSignal,
  onProcessing: () => void,
  onAnswer: (part: string) => void,
): Promise<Chat> {
  const response = await apiRequest(
    `ai/conversations/${conversationId}/messages/stream`,
    session,
    "POST",
    { message },
    signal,
    "text/event-stream",
  );
  if (!response.body || !response.headers.get("content-type")?.startsWith("text/event-stream")) {
    throw new Error("Máy chủ chưa cung cấp luồng phản hồi hợp lệ.");
  }

  const reader = response.body.pipeThrough(new TextDecoderStream()).getReader();
  let buffer = "";
  let completed: Chat | undefined;
  try {
    for (;;) {
      const { done, value } = await reader.read();
      if (done) {
        if (completed) return completed;
        throw new Error("Luồng phản hồi đã ngắt trước khi hoàn tất.");
      }
      buffer += value;
      let separator = buffer.indexOf("\n\n");
      while (separator >= 0) {
        const frame = buffer.slice(0, separator).split("\n");
        buffer = buffer.slice(separator + 2);
        const event = frame.find((line) => line.startsWith("event: "))?.slice(7);
        const data = frame.find((line) => line.startsWith("data: "))?.slice(6);
        if (event === "processing") onProcessing();
        if (event === "answer" && data) onAnswer((JSON.parse(data) as { text: string }).text);
        if (event === "complete" && data) completed = JSON.parse(data) as Chat;
        if (event === "error" && data) {
          const error = JSON.parse(data);
          throw new ApiError(error.message, error.status, error.code, error.fieldErrors);
        }
        separator = buffer.indexOf("\n\n");
      }
    }
  } finally {
    await reader.cancel().catch(() => {});
    reader.releaseLock();
  }
}
