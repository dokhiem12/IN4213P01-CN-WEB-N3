import { time, type Activity } from "@/lib/api";

// The backend enforces the 24-hour rule; this text only warns the student before they commit.
export function registrationPrompt(activity: Activity | null | undefined) {
  const deadline = activity?.selfCancellationDeadline;
  if (deadline && activity?.observedAt && new Date(deadline) <= new Date(activity.observedAt))
    return "Đợt bắt đầu trong vòng 24 giờ nên sau khi đăng ký bạn sẽ không thể tự hủy. Vẫn đăng ký?";
  return deadline
    ? `Xác nhận đăng ký đợt lao động này? Bạn có thể tự hủy đến ${time(deadline)}.`
    : "Xác nhận đăng ký đợt lao động này?";
}
