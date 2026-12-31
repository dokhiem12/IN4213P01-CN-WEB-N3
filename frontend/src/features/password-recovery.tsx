"use client";

import {
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
  type ClipboardEvent,
  type FormEvent,
  type KeyboardEvent,
} from "react";
import {
  ArrowLeft,
  Check,
  CheckCircle2,
  Eye,
  EyeOff,
  KeyRound,
  Mail,
  Send,
  ShieldCheck,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import {
  apiRequest,
  ApiError,
  completeEmailPasswordReset,
  requestEmailPasswordReset,
  verifyEmailPasswordResetOtp,
} from "@/lib/api";

type Step =
  | "email-request"
  | "email-verify"
  | "email-password"
  | "manual-request"
  | "manual-reset"
  | "done";

const OTP_LENGTH = 6;
const OTP_TTL_SECONDS = 300;
const RESEND_COOLDOWN_SECONDS = 60;
const UNIFORM_EMAIL_NOTICE =
  "Nếu thông tin hợp lệ, mã xác thực sẽ được gửi đến email trường của bạn. Hãy kiểm tra cả thư mục thư rác. Nếu không nhận được mã, bạn có thể gửi lại hoặc nhờ cán bộ hỗ trợ.";

function formatCountdown(totalSeconds: number) {
  const safe = Math.max(0, totalSeconds);
  const mins = Math.floor(safe / 60);
  const secs = safe % 60;
  return `${String(mins).padStart(2, "0")}:${String(secs).padStart(2, "0")}`;
}

export function PasswordRecovery({ onBack }: { onBack: () => void }) {
  const [step, setStep] = useState<Step>("email-request");
  const [studentCode, setStudentCode] = useState("");
  const [otpDigits, setOtpDigits] = useState<string[]>(Array(OTP_LENGTH).fill(""));
  // Keep resetToken strictly in React component state (never in URL or storage).
  const [resetToken, setResetToken] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [showNewPassword, setShowNewPassword] = useState(false);
  const [showConfirmPassword, setShowConfirmPassword] = useState(false);
  const [manualCode, setManualCode] = useState("");
  const [manualRequested, setManualRequested] = useState(false);
  const [otpSecondsLeft, setOtpSecondsLeft] = useState(0);
  const [resendSecondsLeft, setResendSecondsLeft] = useState(0);
  const [tokenExpiredError, setTokenExpiredError] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [statusNotice, setStatusNotice] = useState("");

  const abortRef = useRef<AbortController | null>(null);
  const formRef = useRef<HTMLFormElement>(null);
  const otpInputRefs = useRef<Array<HTMLInputElement | null>>([]);

  useEffect(() => () => abortRef.current?.abort(), []);

  useEffect(() => {
    if (step !== "email-verify") return;
    const timer = window.setInterval(() => {
      setOtpSecondsLeft((prev) => (prev > 0 ? prev - 1 : 0));
      setResendSecondsLeft((prev) => (prev > 0 ? prev - 1 : 0));
    }, 1000);
    return () => window.clearInterval(timer);
  }, [step]);

  useLayoutEffect(() => {
    formRef.current?.closest("dialog")?.scrollTo(0, 0);
    if (step === "email-verify") {
      otpInputRefs.current[0]?.focus({ preventScroll: true });
      return;
    }
    const selector =
      step === "done"
        ? "button"
        : step === "email-password"
          ? "#otp-new-password"
          : step === "manual-reset" && manualRequested
            ? "#reset-code"
            : "#recovery-student";
    formRef.current?.querySelector<HTMLElement>(selector)?.focus({ preventScroll: true });
  }, [step, manualRequested]);

  function startController() {
    abortRef.current?.abort();
    const controller = new AbortController();
    abortRef.current = controller;
    return controller;
  }

  function mapFailure(failure: unknown, context: "email-request" | "email-verify" | "email-complete" | "manual") {
    if (!(failure instanceof ApiError)) {
      return "Không thể kết nối đến máy chủ. Vui lòng thử lại.";
    }
    if (failure.status === 503) {
      return "Tạm thời chưa thể gửi email. Vui lòng thử lại sau hoặc nhờ cán bộ hỗ trợ.";
    }
    if (context === "email-verify" && failure.code === "INVALID_OTP") {
      return "Mã xác thực không đúng hoặc đã hết hạn. Vui lòng kiểm tra mã mới nhất hoặc yêu cầu mã mới.";
    }
    if (context === "email-complete" && failure.code === "INVALID_RESET_TOKEN") {
      setTokenExpiredError(true);
    }
    return Object.values(failure.fieldErrors).flat()[0] ?? failure.message;
  }

  async function handleEmailRequest(isResend = false) {
    if (busy) return;
    const trimmed = studentCode.trim();
    if (!trimmed) {
      setError("Vui lòng nhập mã sinh viên.");
      return;
    }
    const controller = startController();
    setBusy(true);
    setError("");
    try {
      await requestEmailPasswordReset(trimmed, controller.signal);
      if (controller.signal.aborted) return;
      setOtpDigits(Array(OTP_LENGTH).fill(""));
      setResetToken("");
      setTokenExpiredError(false);
      setOtpSecondsLeft(OTP_TTL_SECONDS);
      setResendSecondsLeft(RESEND_COOLDOWN_SECONDS);
      setStatusNotice(UNIFORM_EMAIL_NOTICE);
      if (!isResend) setStep("email-verify");
      else otpInputRefs.current[0]?.focus({ preventScroll: true });
    } catch (failure) {
      if (!controller.signal.aborted) {
        setError(mapFailure(failure, "email-request"));
      }
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  async function handleEmailVerify() {
    if (busy) return;
    const otp = otpDigits.join("");
    if (otp.length !== OTP_LENGTH) {
      setError("Vui lòng nhập đủ 6 chữ số của mã xác thực.");
      return;
    }
    const controller = startController();
    setBusy(true);
    setError("");
    try {
      const verified = await verifyEmailPasswordResetOtp(studentCode.trim(), otp, controller.signal);
      if (controller.signal.aborted) return;
      setResetToken(verified.resetToken);
      setNewPassword("");
      setConfirmPassword("");
      setShowNewPassword(false);
      setShowConfirmPassword(false);
      setTokenExpiredError(false);
      setStatusNotice("");
      setStep("email-password");
    } catch (failure) {
      if (!controller.signal.aborted) {
        setError(mapFailure(failure, "email-verify"));
      }
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  async function handleEmailComplete() {
    if (busy) return;
    if (!newPassword.trim() || newPassword.length < 6 || newPassword.length > 256) {
      setError("Mật khẩu phải có từ 6 đến 256 ký tự và không được toàn khoảng trắng.");
      return;
    }
    if (newPassword !== confirmPassword) {
      setError("Mật khẩu nhập lại chưa khớp.");
      return;
    }
    const controller = startController();
    setBusy(true);
    setError("");
    setTokenExpiredError(false);
    try {
      await completeEmailPasswordReset(resetToken, newPassword, controller.signal);
      if (controller.signal.aborted) return;
      setResetToken("");
      setNewPassword("");
      setConfirmPassword("");
      setOtpDigits(Array(OTP_LENGTH).fill(""));
      setStep("done");
    } catch (failure) {
      if (!controller.signal.aborted) {
        setError(mapFailure(failure, "email-complete"));
      }
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  async function handleManualSubmit() {
    if (busy) return;
    const trimmed = studentCode.trim();
    if (!trimmed) {
      setError("Vui lòng nhập mã sinh viên.");
      return;
    }
    const isReset = step === "manual-reset";
    if (isReset) {
      if (!newPassword.trim() || newPassword.length < 6 || newPassword.length > 256) {
        setError("Mật khẩu phải có từ 6 đến 256 ký tự và không được toàn khoảng trắng.");
        return;
      }
      if (newPassword !== confirmPassword) {
        setError("Mật khẩu nhập lại chưa khớp.");
        return;
      }
    }
    const controller = startController();
    setBusy(true);
    setError("");
    try {
      const data = isReset
        ? { studentCode: trimmed, code: manualCode, newPassword }
        : { studentCode: trimmed };
      await apiRequest(
        isReset ? "auth/reset-password" : "auth/forgot-password",
        null,
        "POST",
        data,
        controller.signal,
      );
      if (controller.signal.aborted) return;
      if (isReset) {
        setManualCode("");
        setNewPassword("");
        setConfirmPassword("");
        setStep("done");
      } else {
        setManualRequested(true);
        setStep("manual-reset");
      }
    } catch (failure) {
      if (!controller.signal.aborted) {
        setError(mapFailure(failure, "manual"));
      }
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (step === "email-request") void handleEmailRequest(false);
    else if (step === "email-verify") void handleEmailVerify();
    else if (step === "email-password") void handleEmailComplete();
    else if (step === "manual-request" || step === "manual-reset") void handleManualSubmit();
  }

  function fillOtpFrom(startIndex: number, raw: string) {
    const digits = raw.replace(/\D/g, "").slice(0, OTP_LENGTH - startIndex);
    if (!digits) return;
    const next = [...otpDigits];
    for (let i = 0; i < digits.length; i++) {
      next[startIndex + i] = digits[i];
    }
    setOtpDigits(next);
    setError("");
    const focusIndex = Math.min(OTP_LENGTH - 1, startIndex + digits.length);
    otpInputRefs.current[focusIndex]?.focus();
  }

  function handleOtpChange(index: number, raw: string) {
    const digits = raw.replace(/\D/g, "");
    if (digits.length > 1) {
      fillOtpFrom(index, digits);
      return;
    }
    const next = [...otpDigits];
    next[index] = digits;
    setOtpDigits(next);
    setError("");
    if (digits && index < OTP_LENGTH - 1) {
      otpInputRefs.current[index + 1]?.focus();
    }
  }

  function handleOtpKeyDown(index: number, event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === "Backspace") {
      if (otpDigits[index]) {
        const next = [...otpDigits];
        next[index] = "";
        setOtpDigits(next);
        event.preventDefault();
      } else if (index > 0) {
        const next = [...otpDigits];
        next[index - 1] = "";
        setOtpDigits(next);
        otpInputRefs.current[index - 1]?.focus();
        event.preventDefault();
      }
    } else if (event.key === "ArrowLeft" && index > 0) {
      otpInputRefs.current[index - 1]?.focus();
      event.preventDefault();
    } else if (event.key === "ArrowRight" && index < OTP_LENGTH - 1) {
      otpInputRefs.current[index + 1]?.focus();
      event.preventDefault();
    }
  }

  function handleOtpPaste(index: number, event: ClipboardEvent<HTMLInputElement>) {
    const text = event.clipboardData.getData("text");
    const digits = text.replace(/\D/g, "");
    if (!digits) return;
    event.preventDefault();
    fillOtpFrom(digits.length >= OTP_LENGTH ? 0 : index, digits);
  }

  function goToStep(next: Step) {
    abortRef.current?.abort();
    setBusy(false);
    setError("");
    setTokenExpiredError(false);
    if (next === "email-request" || next === "manual-request") {
      setResetToken("");
      setManualRequested(false);
    }
    if (next === "manual-reset") {
      setNewPassword("");
      setConfirmPassword("");
      setShowNewPassword(false);
      setShowConfirmPassword(false);
    }
    setStep(next);
  }

  const passwordLengthOk = newPassword.trim().length > 0 && newPassword.length >= 6 && newPassword.length <= 256;
  const passwordMatchOk = newPassword.length > 0 && newPassword === confirmPassword;

  return (
    <form className="recovery-form" ref={formRef} onSubmit={handleSubmit} aria-busy={busy} noValidate>
      {step === "done" && (
        <>
          <div className="login-head">
            <CheckCircle2 size={36} aria-hidden="true" />
            <h2 id="login-title" role="status">
              Đặt lại mật khẩu thành công
            </h2>
            <p>
              Đặt lại mật khẩu thành công. Các phiên đăng nhập trước đó đã kết thúc. Hãy đăng nhập bằng tên tài khoản
              được cấp và mật khẩu mới.
            </p>
          </div>
          <Button type="button" onClick={onBack}>
            Đăng nhập ngay
          </Button>
        </>
      )}

      {step === "email-request" && (
        <>
          <div className="login-head">
            <h2 id="login-title">Quên mật khẩu</h2>
            <p>Nhập mã sinh viên để nhận mã xác thực 6 chữ số qua email trường đã xác minh.</p>
          </div>
          <div className="field">
            <label htmlFor="recovery-student">Mã sinh viên</label>
            <input
              id="recovery-student"
              autoComplete="off"
              required
              maxLength={40}
              disabled={busy}
              placeholder="vd. DEMO001"
              value={studentCode}
              onChange={(event) => {
                setStudentCode(event.target.value);
                setError("");
              }}
            />
          </div>
          {error && (
            <p className="error" role="alert">
              {error}
            </p>
          )}
          <Button type="submit" disabled={busy}>
            <Mail size={17} aria-hidden="true" />
            {busy ? "Đang gửi mã…" : "Gửi mã xác thực"}
          </Button>
          <div className="auth-switch recovery-links">
            <button type="button" disabled={busy} onClick={() => goToStep("manual-request")}>
              Tôi không truy cập được email trường
            </button>
            <button type="button" disabled={busy} onClick={onBack}>
              <ArrowLeft size={15} aria-hidden="true" /> Quay lại đăng nhập
            </button>
          </div>
        </>
      )}

      {step === "email-verify" && (
        <>
          <div className="login-head">
            <h2 id="login-title">Xác thực tài khoản</h2>
            <p role="status">{statusNotice || UNIFORM_EMAIL_NOTICE}</p>
          </div>
          <div className="field">
            <label htmlFor="otp-digit-0">Nhập mã gồm 6 chữ số</label>
            <div className="otp-grid" role="group" aria-label="Mã xác thực gồm 6 chữ số">
              {otpDigits.map((digit, index) => (
                <input
                  key={index}
                  id={`otp-digit-${index}`}
                  ref={(node) => {
                    otpInputRefs.current[index] = node;
                  }}
                  type="text"
                  inputMode="numeric"
                  pattern="[0-9]*"
                  autoComplete={index === 0 ? "one-time-code" : "off"}
                  aria-label={`Chữ số thứ ${index + 1}`}
                  maxLength={6}
                  disabled={busy}
                  value={digit}
                  onChange={(event) => handleOtpChange(index, event.target.value)}
                  onKeyDown={(event) => handleOtpKeyDown(index, event)}
                  onPaste={(event) => handleOtpPaste(index, event)}
                  className="otp-box"
                />
              ))}
            </div>
            <small className="otp-countdown" aria-live="polite">
              {otpSecondsLeft > 0
                ? `Mã hết hạn sau ${formatCountdown(otpSecondsLeft)}`
                : "Mã có thể đã hết hạn. Hãy bấm gửi lại mã mới."}
            </small>
          </div>
          {error && (
            <p className="error" role="alert">
              {error}
            </p>
          )}
          <Button type="submit" disabled={busy}>
            <ShieldCheck size={17} aria-hidden="true" />
            {busy ? "Đang xác thực…" : "Xác nhận"}
          </Button>
          <div className="auth-switch recovery-links">
            <button
              type="button"
              disabled={busy || resendSecondsLeft > 0}
              onClick={() => void handleEmailRequest(true)}
            >
              {resendSecondsLeft > 0 ? `Gửi lại mã sau ${resendSecondsLeft} giây` : "Gửi lại mã"}
            </button>
            <div className="row between" style={{ width: "100%" }}>
              <button type="button" disabled={busy} onClick={() => goToStep("manual-request")}>
                Nhờ cán bộ hỗ trợ
              </button>
              <button type="button" disabled={busy} onClick={() => goToStep("email-request")}>
                Sửa mã sinh viên
              </button>
            </div>
          </div>
        </>
      )}

      {step === "email-password" && (
        <>
          <div className="login-head">
            <h2 id="login-title">Tạo mật khẩu mới</h2>
            <p>Nhập mật khẩu mới cho tài khoản sinh viên của bạn.</p>
          </div>
          <div className="field">
            <label htmlFor="otp-new-password">Mật khẩu mới</label>
            <div className="input-icon has-action">
              <input
                id="otp-new-password"
                name="newPassword"
                type={showNewPassword ? "text" : "password"}
                autoComplete="new-password"
                required
                minLength={6}
                maxLength={256}
                placeholder="Từ 6 đến 256 ký tự"
                disabled={busy}
                value={newPassword}
                onChange={(event) => {
                  setNewPassword(event.target.value);
                  setError("");
                }}
              />
              <button
                type="button"
                className="pwd-toggle"
                aria-label={showNewPassword ? "Ẩn mật khẩu mới" : "Hiện mật khẩu mới"}
                onClick={() => setShowNewPassword((v) => !v)}
                disabled={busy}
              >
                {showNewPassword ? <EyeOff size={18} aria-hidden="true" /> : <Eye size={18} aria-hidden="true" />}
              </button>
            </div>
          </div>
          <div className="field">
            <label htmlFor="otp-confirm-password">Nhập lại mật khẩu mới</label>
            <div className="input-icon has-action">
              <input
                id="otp-confirm-password"
                name="confirmPassword"
                type={showConfirmPassword ? "text" : "password"}
                autoComplete="new-password"
                required
                minLength={6}
                maxLength={256}
                placeholder="Nhập lại mật khẩu mới"
                disabled={busy}
                value={confirmPassword}
                onChange={(event) => {
                  setConfirmPassword(event.target.value);
                  setError("");
                }}
              />
              <button
                type="button"
                className="pwd-toggle"
                aria-label={showConfirmPassword ? "Ẩn nhập lại mật khẩu mới" : "Hiện nhập lại mật khẩu mới"}
                onClick={() => setShowConfirmPassword((v) => !v)}
                disabled={busy}
              >
                {showConfirmPassword ? <EyeOff size={18} aria-hidden="true" /> : <Eye size={18} aria-hidden="true" />}
              </button>
            </div>
          </div>
          <ul className="password-checklist" aria-label="Điều kiện mật khẩu">
            <li className={passwordLengthOk ? "ok" : undefined}>
              <Check size={14} aria-hidden="true" /> Từ 6 đến 256 ký tự
            </li>
            <li className={passwordMatchOk ? "ok" : undefined}>
              <Check size={14} aria-hidden="true" /> Mật khẩu nhập lại trùng khớp
            </li>
          </ul>
          {error && (
            <p className="error" role="alert">
              {error}
            </p>
          )}
          {tokenExpiredError ? (
            <Button type="button" onClick={() => goToStep("email-request")}>
              Xác thực lại bằng OTP mới
            </Button>
          ) : (
            <Button type="submit" disabled={busy}>
              <KeyRound size={17} aria-hidden="true" />
              {busy ? "Đang lưu mật khẩu…" : "Đặt lại mật khẩu"}
            </Button>
          )}
          <div className="auth-switch">
            <button type="button" disabled={busy} onClick={() => goToStep("email-request")}>
              <ArrowLeft size={15} aria-hidden="true" /> Yêu cầu mã xác thực mới
            </button>
          </div>
        </>
      )}

      {step === "manual-request" && (
        <>
          <div className="login-head">
            <h2 id="login-title">Hỗ trợ khôi phục mật khẩu</h2>
            <p>
              Nhập mã sinh viên để gửi yêu cầu đến cán bộ phụ trách. Cán bộ sẽ xác minh danh tính trước khi cấp mã dự
              phòng.
            </p>
          </div>
          <div className="field">
            <label htmlFor="recovery-student">Mã sinh viên</label>
            <input
              id="recovery-student"
              autoComplete="off"
              required
              maxLength={40}
              disabled={busy}
              placeholder="Nhập mã sinh viên"
              value={studentCode}
              onChange={(event) => {
                setStudentCode(event.target.value);
                setError("");
              }}
            />
          </div>
          {error && (
            <p className="error" role="alert">
              {error}
            </p>
          )}
          <Button type="submit" disabled={busy}>
            <Send size={17} aria-hidden="true" />
            {busy ? "Đang gửi yêu cầu…" : "Gửi yêu cầu hỗ trợ"}
          </Button>
          <div className="auth-switch recovery-links">
            <button
              type="button"
              disabled={busy}
              onClick={() => {
                setManualRequested(false);
                goToStep("manual-reset");
              }}
            >
              Tôi đã có mã của cán bộ
            </button>
            <button type="button" disabled={busy} onClick={() => goToStep("email-request")}>
              <ArrowLeft size={15} aria-hidden="true" /> Quay lại xác thực email
            </button>
          </div>
        </>
      )}

      {step === "manual-reset" && (
        <>
          <div className="login-head">
            <h2 id="login-title">Đặt lại mật khẩu</h2>
            {manualRequested ? (
              <p role="status">
                Đã nhận yêu cầu. Nếu mã sinh viên hợp lệ, hãy liên hệ cán bộ phụ trách để xác minh và nhận mã khôi phục.
              </p>
            ) : (
              <p>Nhập mã khôi phục do cán bộ cấp và chọn mật khẩu mới.</p>
            )}
          </div>
          <div className="field">
            <label htmlFor="recovery-student">Mã sinh viên</label>
            <input
              id="recovery-student"
              autoComplete="off"
              required
              maxLength={40}
              disabled={busy}
              placeholder="Nhập mã sinh viên"
              value={studentCode}
              onChange={(event) => {
                setStudentCode(event.target.value);
                setError("");
              }}
            />
          </div>
          <div className="field">
            <label htmlFor="reset-code">Mã khôi phục</label>
            <input
              id="reset-code"
              name="code"
              autoComplete="one-time-code"
              required
              maxLength={32}
              spellCheck={false}
              placeholder="Dán mã dùng một lần (32 ký tự)"
              disabled={busy}
              value={manualCode}
              onChange={(event) => {
                setManualCode(event.target.value);
                setError("");
              }}
            />
            <small>Mã có hiệu lực 15 phút kể từ lúc cán bộ cấp.</small>
          </div>
          <div className="field">
            <label htmlFor="new-password">Mật khẩu mới</label>
            <div className="input-icon has-action">
              <input
                id="new-password"
                name="newPassword"
                autoComplete="new-password"
                type={showNewPassword ? "text" : "password"}
                required
                minLength={6}
                maxLength={256}
                placeholder="Từ 6 đến 256 ký tự"
                disabled={busy}
                value={newPassword}
                onChange={(event) => {
                  setNewPassword(event.target.value);
                  setError("");
                }}
              />
              <button
                type="button"
                className="pwd-toggle"
                aria-label={showNewPassword ? "Ẩn mật khẩu mới" : "Hiện mật khẩu mới"}
                onClick={() => setShowNewPassword((v) => !v)}
                disabled={busy}
              >
                {showNewPassword ? <EyeOff size={18} aria-hidden="true" /> : <Eye size={18} aria-hidden="true" />}
              </button>
            </div>
          </div>
          <div className="field">
            <label htmlFor="confirm-password">Nhập lại mật khẩu mới</label>
            <div className="input-icon has-action">
              <input
                id="confirm-password"
                name="confirmPassword"
                autoComplete="new-password"
                type={showConfirmPassword ? "text" : "password"}
                required
                minLength={6}
                maxLength={256}
                disabled={busy}
                value={confirmPassword}
                onChange={(event) => {
                  setConfirmPassword(event.target.value);
                  setError("");
                }}
              />
              <button
                type="button"
                className="pwd-toggle"
                aria-label={showConfirmPassword ? "Ẩn nhập lại mật khẩu mới" : "Hiện nhập lại mật khẩu mới"}
                onClick={() => setShowConfirmPassword((v) => !v)}
                disabled={busy}
              >
                {showConfirmPassword ? <EyeOff size={18} aria-hidden="true" /> : <Eye size={18} aria-hidden="true" />}
              </button>
            </div>
          </div>
          {error && (
            <p className="error" role="alert">
              {error}
            </p>
          )}
          <Button type="submit" disabled={busy}>
            <KeyRound size={17} aria-hidden="true" />
            {busy ? "Đang xử lý…" : "Đặt lại mật khẩu"}
          </Button>
          <div className="auth-switch row between">
            <button type="button" disabled={busy} onClick={onBack}>
              <ArrowLeft size={15} aria-hidden="true" /> Về đăng nhập
            </button>
            <button type="button" disabled={busy} onClick={() => goToStep("manual-request")}>
              Gửi yêu cầu hỗ trợ
            </button>
          </div>
        </>
      )}
    </form>
  );
}
