"use client";

import { activityTitle, activityLocation } from "@/lib/display-labels";
import Link from "next/link";
import { formatSessions, laborCreditLabel, labels, time } from "@/lib/api";

export function VerifiedCards({ json }: { json: string }) {
  let cards: { kind: string; data: Record<string, unknown> }[];
  try {
    cards = JSON.parse(json);
  } catch {
    return <p>Không đọc được thẻ dữ liệu.</p>;
  }
  return (
    <>
      {cards.filter((card) => card.kind !== "hours").map((card, index) =>
        card.kind === "laborTotals" ? (
          <p key={index}>
            <strong>{laborCreditLabel(Number(card.data.totalRecognizedSessions))}</strong>
            {` · ${String(card.data.completedCount)} đợt hoàn thành`}
            {typeof card.data.requiredSessions === "number" && typeof card.data.remainingSessions === "number" && (
              <>
                <br />
                {`Mốc tham khảo ${card.data.requiredSessions} buổi · ${
                  card.data.remainingSessions === 0
                    ? "Đã đủ buổi"
                    : `Còn thiếu ${formatSessions(card.data.remainingSessions)} buổi`
                }`}
              </>
            )}
            {card.data.requiredSessions === null && " · Chưa cấu hình mốc cần đạt"}
          </p>
        ) : (
          <div key={index}>
            {(
              (card.data.items as Record<string, unknown>[] | undefined) ?? [
                card.data,
              ]
            ).map((item, i) => (
              <p key={i}>
                <Link
                  href={
                    "/student/activities/" + String(item.id ?? item.activityId)
                  }
                >
                  {activityTitle(String(item.title ?? "Đợt lao động"))}
                </Link>
                {item.startAt ? (
                  <>
                    <br />
                    <small>{time(String(item.startAt))}</small>
                  </>
                ) : null}
                {item.remainingSlots !== undefined && (
                  <>
                    <br />
                    {`${String(item.remainingSlots)} chỗ còn lại`}
                  </>
                )}
                {typeof item.location === "string" && (
                  <>
                    <br />
                    {activityLocation(item.location)}
                  </>
                )}
                {typeof item.creditSessions === "number" && (
                  <>
                    <br />
                    {laborCreditLabel(item.creditSessions)}
                  </>
                )}
                {item.status ? (
                  <>
                    <br />
                    {labels[String(item.status)] ?? String(item.status)}
                  </>
                ) : null}
              </p>
            ))}
          </div>
        ),
      )}
    </>
  );
}
