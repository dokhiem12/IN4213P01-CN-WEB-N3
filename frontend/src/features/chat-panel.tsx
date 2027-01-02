"use client";

import { activityTitle, activityLocation } from "@/lib/display-labels";
import Link from "next/link";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { Plus, Send, MessageSquare, Sparkles } from "lucide-react";
import { Button } from "@/components/ui/button";
import { PageHeading } from "@/components/ui/page-heading";
import { streamChat } from "@/lib/chat-stream";
import { useData } from "@/lib/use-data";
import { api, laborCreditLabel, labels, time, type Session, type Page, type Chat } from "@/lib/api";
import { Feedback, Pagination } from "@/features/portal-shared";
import { VerifiedCards } from "@/features/verified-cards";

export function ChatPanel({ session }: { session: Session }) {
  const composerInput = useRef<HTMLInputElement>(null);
  const thread = useRef<HTMLDivElement>(null);
  const streamController = useRef<AbortController | null>(null);
  const [streaming, setStreaming] = useState(false);
  const [streamPreview, setStreamPreview] = useState<{ question: string; answer: string; processing: boolean } | null>(null);
  const [conversationPage, setConversationPage] = useState(1);
  const [historyPage, setHistoryPage] = useState(1);
  const { data: status, error: statusError } = useData<{ configured: boolean }>(
    "ai/status",
    session,
  );
  const {
    data: conversations,
    error,
    reload,
  } = useData<Page<{ id: string; createdAt: string }>>(
    "ai/conversations?page=" + conversationPage,
    session,
  );
  const [conversationChoice, setConversationChoice] = useState<string | null>(null),
    [failure, setFailure] = useState(""),
    [busy, setBusy] = useState(false),
    [message, setMessage] = useState("");
  // The server orders conversations by last activity and scopes the list to this account.
  const selected = conversationChoice ?? conversations?.items[0]?.id ?? "";
  const { data: history, error: historyError, reload: refresh } = useData<Page<Chat>>(
    selected
      ? "ai/conversations/" + selected + "/messages?page=" + historyPage
      : null,
    session,
  );
  const newestMessageId = history?.items[0]?.messageId;
  useEffect(() => () => streamController.current?.abort(), []);
  useEffect(() => {
    if ((newestMessageId || streamPreview) && thread.current) {
      thread.current.scrollTop = historyPage === 1 ? thread.current.scrollHeight : 0;
    }
  }, [historyPage, newestMessageId, streamPreview]);

  async function create() {
    try {
      const item = await api<{ id: string }>(
        "ai/conversations",
        session,
        "POST",
      );
      setConversationChoice(item.id);
      setConversationPage(1);
      setHistoryPage(1);
      reload();
    } catch (error) {
      setFailure((error as Error).message);
    }
  }
  async function send(event: FormEvent) {
    event.preventDefault();
    if (!selected || busy) return;
    setBusy(true);
    setFailure("");
    try {
      if (streaming) {
        const controller = new AbortController();
        streamController.current = controller;
        setHistoryPage(1);
        setStreamPreview({ question: message, answer: "", processing: false });
        await streamChat(selected, session, message, controller.signal,
          () => setStreamPreview((preview) => preview && (preview.processing ? preview : { ...preview, processing: true })),
          (part) => setStreamPreview((preview) => preview && { ...preview, answer: preview.answer + part }));
      } else {
        await api("ai/conversations/" + selected + "/messages", session, "POST", { message });
      }
      setMessage("");
      setHistoryPage(1);
      refresh();
    } catch (error) {
      setFailure(streamController.current?.signal.aborted ? "Đã dừng nhận phản hồi." : (error as Error).message);
      refresh();
    } finally {
      streamController.current = null;
      setStreamPreview(null);
      setBusy(false);
    }
  }
  async function action(id: string, name: string) {
    setBusy(true);
    setFailure("");
    try {
      await api("ai/actions/" + id + "/" + name, session, "POST");
      refresh();
    } catch (error) {
      setFailure((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  const samplePrompts = [
    { label: "Số đợt đang mở", question: "Hiện có bao nhiêu đợt lao động đang mở?" },
    {
      label: "Số buổi còn thiếu",
      question: "Tôi còn thiếu bao nhiêu buổi lao động?",
    },
    {
      label: "Đăng ký và điểm danh",
      question: "Quy trình đăng ký và điểm danh lao động như thế nào?",
    },
    { label: "Lịch của tôi", question: "Sắp tới tôi có lịch lao động nào?" },
    { label: "Giấy xác nhận", question: "Khi đủ buổi thì nhận giấy xác nhận thế nào?" },
    { label: "Hỏi được gì?", question: "Bạn có thể giúp tôi những gì?" },
  ];
  const aiUnavailable = Boolean(status && !status.configured);
  async function startWithPrompt(prompt: string) {
    if (aiUnavailable || !status?.configured) return;
    setMessage(prompt);
    if (selected) composerInput.current?.focus();
    else await create();
  }
  return (
    <>
      <PageHeading
        title="Trợ lý AI"
        icon={MessageSquare}
        className="chat-heading"
        description={status && !status.configured ? (
            <>
              Trợ lý AI chưa được cấu hình. Bạn vẫn có thể đăng ký ở trang{" "}
              <Link href="/student/activities" className="underline">Đợt lao động</Link>.
            </>
          ) : "Tra cứu lịch, số buổi và hướng dẫn đăng ký."}
      />
      <Feedback error={error || statusError} loading={!status} />
      <div className="card chat-shell">
        <div className="chat-head">
          <select
            aria-label="Hội thoại"
            value={selected}
            disabled={busy}
            onChange={(e) => {
              setConversationChoice(e.target.value);
              setHistoryPage(1);
              setFailure("");
            }}
          >
            <option value="">Chọn hội thoại</option>
            {conversations?.items.map((x) => (
              <option key={x.id} value={x.id}>
                {time(x.createdAt)}
              </option>
            ))}
          </select>
          <Button variant="outline" disabled={busy || aiUnavailable} onClick={create}>
            <Plus size={15} strokeWidth={2} aria-hidden="true" />
            Hội thoại mới
          </Button>
          <label className="chat-stream-option">
            <input type="checkbox" checked={streaming} disabled={busy}
              onChange={(event) => setStreaming(event.target.checked)} />
            Hiện dần câu trả lời
          </label>
          {conversations && (conversations.hasMore || conversationPage > 1) && (
            <section
              aria-label="Phân trang hội thoại"
              className="chat-inline-page"
            >
              <Pagination
                page={conversationPage}
                hasMore={conversations.hasMore}
                onChange={(page) => {
                  setConversationPage(page);
                  setConversationChoice("");
                  setHistoryPage(1);
                  setFailure("");
                }}
              />
            </section>
          )}
        </div>

        {failure && (
          <div className="chat-alert">
            <p role="alert" className="error">
              {failure}
            </p>
          </div>
        )}

        <div
          className="chat-thread"
          ref={thread}
          role="region"
          aria-label="Tin nhắn hội thoại"
          tabIndex={0}
        >
          {!conversations && !error && !selected ? (
            <p role="status" className="status-line">Đang tải hội thoại đã lưu…</p>
          ) : !selected ? (
            <div className="chat-empty">
              <span className="chat-empty-icon" aria-hidden="true">
                <MessageSquare size={22} strokeWidth={1.75} />
              </span>
              <h2>Bắt đầu trò chuyện với Trợ lý AI</h2>
              <p>
                Mở hội thoại đã lưu ở trên hoặc chọn một gợi ý bên dưới.
              </p>
            </div>
          ) : (
            <>
              <Feedback error={historyError} loading={!history} />
              {history && history.items.length === 0 && !streamPreview && (
                <div className="chat-empty compact">
                  <p>Nhập câu hỏi hoặc chọn một gợi ý bên dưới.</p>
                </div>
              )}
              {history?.items
                .slice()
                .reverse()
                .map((turn) => (
                  <article className="chat-exchange" key={turn.messageId}>
                    <div className="msg-row user">
                      <span className="msg-who">Bạn</span>
                      <p className="message msg-user">{turn.question}</p>
                    </div>
                    <div className="msg-row assistant">
                      <span className="msg-who">
                        <Sparkles
                          size={12}
                          strokeWidth={2}
                          aria-hidden="true"
                        />
                        Trợ lý AI
                      </span>
                      <div className="msg-assistant">
                        <p className="message">
                          {turn.answer ??
                            (turn.errorCode
                              ? "Tin nhắn gặp lỗi. Vui lòng thử lại."
                              : "Phản hồi chưa hoàn tất.")}
                        </p>
                        {turn.cardsJson && (
                          <VerifiedCards json={turn.cardsJson} />
                        )}
                        {turn.citations && turn.citations.length > 0 && (
                          <div className="row" style={{ marginTop: "10px" }}>
                            {turn.citations.map((source) => (
                              <span className="citation" key={source.chunkId}>
                                {source.isDemo ? "Tài liệu mẫu · " : ""}
                                {source.isDemo ? source.title.replace(/ DEMO$/, "") : source.title} · {source.section} · v
                                {source.version}
                              </span>
                            ))}
                          </div>
                        )}
                        {turn.pendingAction && (
                          <div className="card pending-card">
                            <div className="activity-head">
                              <h2>{activityTitle(turn.pendingAction.activity.title)}</h2>
                              <span className="badge status-registered">
                                {labels[turn.pendingAction.state]}
                              </span>
                            </div>
                            <p>
                              {time(turn.pendingAction.activity.startAt)} –{" "}
                              {time(turn.pendingAction.activity.endAt)}
                              <br />
                              {activityLocation(turn.pendingAction.activity.location)} ·{" "}
                              {laborCreditLabel(turn.pendingAction.activity.creditSessions)}
                            </p>
                            <small>
                              Hạn xác nhận:{" "}
                              {time(turn.pendingAction.expiresAt)}
                            </small>
                            {turn.pendingAction.state === "Pending" && (
                              <div
                                className="row"
                                style={{ marginTop: "12px" }}
                              >
                                <Button
                                  className="sm"
                                  disabled={busy}
                                  onClick={() =>
                                    action(turn.pendingAction!.id, "confirm")
                                  }
                                >
                                  Xác nhận đăng ký
                                </Button>
                                <Button
                                  className="sm"
                                  disabled={busy}
                                  variant="outline"
                                  onClick={() =>
                                    action(turn.pendingAction!.id, "decline")
                                  }
                                >
                                  Từ chối
                                </Button>
                              </div>
                            )}
                          </div>
                        )}
                      </div>
                    </div>
                  </article>
                ))}
              {streamPreview && (
                <article className="chat-exchange">
                  <div className="msg-row user">
                    <span className="msg-who">Bạn</span>
                    <p className="message msg-user">{streamPreview.question}</p>
                  </div>
                  <div className="msg-row assistant">
                    <span className="msg-who">Trợ lý AI</span>
                    <div className="msg-assistant">
                      {streamPreview.answer
                        ? <p className="message">{streamPreview.answer}</p>
                        : <p className="message" role="status">
                          {streamPreview.processing ? "Đang xử lý và kiểm tra phản hồi…" : "Đang gửi câu hỏi…"}
                        </p>}
                    </div>
                  </div>
                </article>
              )}
              {history && (history.hasMore || historyPage > 1) && (
                <section
                  aria-label="Phân trang tin nhắn"
                  className="chat-history-page"
                >
                  <small>Lịch sử tin nhắn</small>
                  <Pagination
                    page={historyPage}
                    hasMore={history.hasMore}
                    onChange={setHistoryPage}
                  />
                </section>
              )}
            </>
          )}
        </div>

        <div className="chat-footer">
          <div className="prompt-chips" role="group" aria-label="Câu hỏi gợi ý">
            {samplePrompts.map(({ label, question }) => (
              <button
                key={question}
                type="button"
                className="prompt-chip"
                disabled={busy || aiUnavailable || !status?.configured || (!selected && !conversations && !error)}
                onClick={() => startWithPrompt(question)}
              >
                <Sparkles size={14} strokeWidth={1.75} aria-hidden="true" />
                {label}
              </button>
            ))}
          </div>
          {aiUnavailable && (
            <p className="note-box" role="status" style={{ margin: "10px 0 0", fontSize: "13px" }}>
              Trợ lý AI chưa được cấu hình nên tạm thời không thể gửi câu hỏi. Bạn vẫn có thể tra cứu và đăng ký tại{" "}
              <Link href="/student/activities" className="underline">Đợt lao động</Link>.
            </p>
          )}
          {selected && (
            <form className="chat-composer" onSubmit={send}>
              <input
                ref={composerInput}
                aria-label="Câu hỏi"
                value={message}
                disabled={busy || aiUnavailable || !status?.configured}
                onChange={(e) => setMessage(e.target.value)}
                required
                maxLength={4000}
                placeholder={aiUnavailable
                  ? "Trợ lý AI tạm ngưng do chưa được cấu hình."
                  : "Nhập câu hỏi về đợt lao động, lịch cá nhân hoặc quy trình…"}
              />
              <Button disabled={busy || !status?.configured}>
                <Send size={15} strokeWidth={2} aria-hidden="true" />
                {busy ? "Đang trả lời…" : "Gửi"}
              </Button>
              {streamPreview && (
                <Button type="button" variant="outline" onClick={() => streamController.current?.abort()}>
                  Dừng
                </Button>
              )}
            </form>
          )}
        </div>
      </div>
    </>
  );
}
