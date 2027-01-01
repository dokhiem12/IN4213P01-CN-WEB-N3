"use client";

import { useEffect, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { Bell, CheckCheck } from "lucide-react";
import {
  api,
  time,
  type NotificationItem,
  type NotificationPage,
  type Session,
  type UnreadCount,
} from "@/lib/api";
import { Button } from "@/components/ui/button";

function relativeTime(iso: string): string {
  const diffMs = Date.now() - Date.parse(iso);
  if (!Number.isFinite(diffMs)) return time(iso);
  const mins = Math.floor(diffMs / 60_000);
  if (mins < 1) return "Vừa xong";
  if (mins < 60) return `${mins} phút trước`;
  const hours = Math.floor(mins / 60);
  if (hours < 24) return `${hours} giờ trước`;
  const days = Math.floor(hours / 24);
  if (days < 7) return `${days} ngày trước`;
  return time(iso);
}

function resolveNotificationHref(item: NotificationItem, role: "Admin" | "Student"): string {
  const isAdmin = role === "Admin";
  switch (item.type) {
    case "AssignedToActivity":
    case "ActivityCancelled":
    case "ActivityReminder":
    case "ActivityAnnouncement":
      return item.referenceId
        ? `${isAdmin ? "/admin" : "/student"}/activities/${item.referenceId}`
        : isAdmin ? "/admin/activities" : "/student/activities";
    case "ResultConfirmed":
      return isAdmin
        ? (item.referenceId ? `/admin/activities/${item.referenceId}/registrations` : "/admin/activities")
        : "/student/registrations";
    case "FeedbackOrReviewReceived":
      return item.referenceType === "registration"
        ? "/student/registrations"
        : "/student/feedback";
    case "CertificateEligible":
      return "/student/dashboard";
    case "CorrectionSubmitted":
      return "/admin/corrections";
    case "ResultCorrected":
      return "/student/registrations";
    case "PasswordResetRequested":
      return "/admin/students/password-resets";
    case "NewFeedbackReceived":
      return "/admin/feedback";
    case "ActivityAwaitingResults":
      return item.referenceId
        ? `/admin/activities/${item.referenceId}/registrations`
        : "/admin/activities";
    case "StudentCertificateEligible":
      return item.referenceId
        ? `/admin/students/${item.referenceId}/edit`
        : "/admin/certificates";
    case "ClassRequestSubmitted":
    case "ClassRequestRevisionRequested":
    case "ClassRequestRejected":
    case "ClassRequestApproved":
      return item.referenceId
        ? `${isAdmin ? "/admin" : "/student"}/class-requests/${item.referenceId}`
        : `${isAdmin ? "/admin" : "/student"}/class-requests`;
    case "ClassMemberCancelled":
      if (isAdmin)
        return item.referenceId ? `/admin/activities/${item.referenceId}/registrations` : "/admin/activities";
      return item.referenceId ? `/student/class-requests/${item.referenceId}` : "/student/class-requests";
    case "ClassRepresentativeChanged":
      return "/student/class-requests";
    default:
      return isAdmin ? "/admin/dashboard" : "/student/dashboard";
  }
}

export function NotificationBell({ session }: { session: Session }) {
  const router = useRouter();
  const containerRef = useRef<HTMLDivElement>(null);
  const [open, setOpen] = useState(false);
  const [unreadCount, setUnreadCount] = useState(0);
  const [items, setItems] = useState<NotificationItem[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let active = true;
    const fetchUnread = () => {
      api<UnreadCount>("notifications/unread-count", session)
        .then((data) => {
          if (active) setUnreadCount(data.unreadCount);
        })
        .catch(() => {
          // Keep polling silent in the background; errors surface when opening the panel.
        });
    };
    fetchUnread();
    const timer = window.setInterval(fetchUnread, 30_000);
    return () => {
      active = false;
      window.clearInterval(timer);
    };
  }, [session]);

  async function toggleOpen() {
    const nextOpen = !open;
    setOpen(nextOpen);
    if (!nextOpen) return;
    setLoading(true);
    setError("");
    try {
      const data = await api<NotificationPage>("notifications?page=1", session);
      setItems(data.items);
      setUnreadCount(data.unreadCount);
    } catch (err) {
      setError((err as Error).message || "Không thể tải thông báo.");
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    if (!open) return;
    function onPointerDown(event: MouseEvent) {
      if (containerRef.current && !containerRef.current.contains(event.target as Node)) {
        setOpen(false);
      }
    }
    function onKeyDown(event: KeyboardEvent) {
      if (event.key === "Escape") setOpen(false);
    }
    document.addEventListener("mousedown", onPointerDown);
    document.addEventListener("keydown", onKeyDown);
    return () => {
      document.removeEventListener("mousedown", onPointerDown);
      document.removeEventListener("keydown", onKeyDown);
    };
  }, [open]);

  async function markAllRead() {
    if (busy || unreadCount === 0) return;
    setBusy(true);
    setError("");
    try {
      await api("notifications/read-all", session, "POST");
      setItems((prev) => prev.map((x) => ({ ...x, isRead: true })));
      setUnreadCount(0);
    } catch (err) {
      setError((err as Error).message || "Không thể đánh dấu đã đọc.");
    } finally {
      setBusy(false);
    }
  }

  async function handleSelect(item: NotificationItem) {
    if (!item.isRead) {
      try {
        await api(`notifications/${item.id}/read`, session, "POST");
        setItems((prev) =>
          prev.map((x) => (x.id === item.id ? { ...x, isRead: true } : x)),
        );
        setUnreadCount((c) => Math.max(0, c - 1));
      } catch {
        // Still navigate even if mark-read fails transiently.
      }
    }
    setOpen(false);
    router.push(resolveNotificationHref(item, session.account.role));
  }

  return (
    <div ref={containerRef} className="notification-center">
      <button
        type="button"
        className="notification-trigger"
        aria-label={
          unreadCount > 0
            ? `Thông báo (${unreadCount} chưa đọc)`
            : "Thông báo"
        }
        aria-expanded={open}
        aria-haspopup="dialog"
        onClick={() => void toggleOpen()}
      >
        <Bell size={18} strokeWidth={1.85} aria-hidden="true" />
        {unreadCount > 0 && (
          <span className="notification-badge" aria-hidden="true">
            {unreadCount > 99 ? "99+" : unreadCount}
          </span>
        )}
      </button>

      {open && (
        <div
          className="notification-popover card"
          role="dialog"
          aria-label="Trung tâm thông báo"
        >
          <div className="notification-head">
            <h2>Thông báo</h2>
            {unreadCount > 0 && (
              <Button
                type="button"
                variant="outline"
                className="sm"
                disabled={busy}
                onClick={() => void markAllRead()}
              >
                <CheckCheck size={14} strokeWidth={1.8} aria-hidden="true" />
                Đánh dấu tất cả đã đọc
              </Button>
            )}
          </div>

          {error && (
            <p className="error notification-state" role="alert">
              {error}
            </p>
          )}
          {loading && !error && (
            <p className="notification-state" role="status">
              Đang tải thông báo…
            </p>
          )}
          {!loading && !error && items.length === 0 && (
            <p className="notification-state">Chưa có thông báo nào.</p>
          )}
          {!loading && !error && items.length > 0 && (
            <ul className="notification-list">
              {items.map((item) => (
                <li key={item.id}>
                  <button
                    type="button"
                    className={
                      "notification-item" + (item.isRead ? " is-read" : " is-unread")
                    }
                    onClick={() => void handleSelect(item)}
                  >
                    <div className="notification-item-head">
                      <strong>{item.title}</strong>
                      {!item.isRead && (
                        <span className="notification-unread-tag">Chưa đọc</span>
                      )}
                    </div>
                    <p>{item.message}</p>
                    <time dateTime={item.createdAt}>
                      {relativeTime(item.createdAt)}
                    </time>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </div>
  );
}
