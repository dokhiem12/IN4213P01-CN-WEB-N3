"use client";

import { useCallback, useEffect, useId, useRef, useState, type FormEvent } from "react";
import { QRCodeSVG } from "qrcode.react";
import {
  AlertTriangle,
  Camera,
  Check,
  CheckCircle2,
  Copy,
  MapPin,
  QrCode,
  RefreshCw,
  ScanLine,
  X,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import {
  ApiError,
  issueQrToken,
  redeemQrCheckIn,
  time,
  type AttendanceVisitKind,
  type QrCheckInResponse,
  type QrTokenResponse,
  type Session,
} from "@/lib/api";
import { activityTitle } from "@/lib/display-labels";

const MODE_LABELS: Record<AttendanceVisitKind, string> = {
  CheckIn: "Điểm danh vào (Check-in)",
  CheckOut: "Điểm danh ra (Check-out)",
};

type CachedGeoFix = {
  latitude: number;
  longitude: number;
  accuracyMeters: number | null;
  capturedAt: number;
};

const GEO_MAX_AGE_MS = 30_000;
const GEO_WAIT_MS = 1_800;

export function AdminQrModal({
  session,
  activityId,
  title,
  onClose,
  onRefresh,
}: {
  session: Session;
  activityId: string;
  title: string;
  onClose: () => void;
  onRefresh?: () => void;
}) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [mode, setMode] = useState<AttendanceVisitKind>("CheckIn");
  const [tokenData, setTokenData] = useState<QrTokenResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [copied, setCopied] = useState(false);
  const [remainingMs, setRemainingMs] = useState(0);
  const expiresAtLocalRef = useRef<number>(0);
  const onRefreshRef = useRef(onRefresh);

  useEffect(() => {
    onRefreshRef.current = onRefresh;
  }, [onRefresh]);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;
    if (!dialog.open) dialog.showModal();
    return () => {
      if (dialog.open) dialog.close();
    };
  }, []);

  const fetchToken = useCallback(
    async (targetMode: AttendanceVisitKind) => {
      setLoading(true);
      setError("");
      try {
        const res = await issueQrToken(activityId, targetMode, session);
        const rotateMs = Math.max(5_000, res.rotateSeconds * 1000);
        const serverRemaining = Date.parse(res.expiresAt) - Date.now();
        const clampedRemaining =
          Number.isFinite(serverRemaining) && serverRemaining > 1_000 && serverRemaining <= rotateMs + 2_000
            ? serverRemaining
            : rotateMs;
        expiresAtLocalRef.current = Date.now() + clampedRemaining;
        setTokenData(res);
        setRemainingMs(clampedRemaining);
        setCopied(false);
        return clampedRemaining;
      } catch (failure) {
        setError(
          failure instanceof ApiError
            ? failure.message
            : "Không tạo được mã QR điểm danh. Vui lòng thử lại.",
        );
        return null;
      } finally {
        setLoading(false);
      }
    },
    [activityId, session],
  );

  useEffect(() => {
    let active = true;
    let rotateTimer: number | undefined;

    async function cycle() {
      const remaining = await fetchToken(mode);
      if (!active) return;
      onRefreshRef.current?.();
      const delay = remaining !== null ? Math.max(2_000, remaining - 1_200) : 10_000;
      rotateTimer = window.setTimeout(() => {
        if (active) void cycle();
      }, delay);
    }

    void cycle();

    const tick = window.setInterval(() => {
      if (!expiresAtLocalRef.current) return;
      setRemainingMs(Math.max(0, expiresAtLocalRef.current - Date.now()));
    }, 250);

    return () => {
      active = false;
      if (rotateTimer !== undefined) window.clearTimeout(rotateTimer);
      window.clearInterval(tick);
    };
  }, [fetchToken, mode]);

  async function copyToken() {
    if (!tokenData?.token) return;
    try {
      await navigator.clipboard.writeText(tokenData.token);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 2_000);
    } catch {
      setError("Trình duyệt không cho phép sao chép tự động. Hãy chọn và sao chép thủ công.");
    }
  }

  function handleClose() {
    onRefreshRef.current?.();
    onClose();
  }

  const rotateMs = Math.max(5_000, (tokenData?.rotateSeconds ?? 30) * 1000);
  const percent = Math.max(0, Math.min(100, (remainingMs / rotateMs) * 100));
  const secondsLeft = Math.ceil(remainingMs / 1000);

  return (
    <dialog
      ref={dialogRef}
      className="qr-dialog"
      aria-labelledby="admin-qr-title"
      onCancel={(event) => {
        event.preventDefault();
        handleClose();
      }}
    >
      <div className="qr-dialog-head">
        <div>
          <h2 id="admin-qr-title">
            <QrCode size={20} aria-hidden="true" />
            QR điểm danh xoay vòng
          </h2>
          <p className="qr-dialog-sub">{activityTitle(title)}</p>
        </div>
        <Button type="button" variant="outline" className="sm" onClick={handleClose} aria-label="Đóng">
          <X size={16} aria-hidden="true" />
        </Button>
      </div>

      <div className="qr-mode-toggle" role="group" aria-label="Chế độ điểm danh">
        {(["CheckIn", "CheckOut"] as const).map((item) => (
          <Button
            key={item}
            type="button"
            variant={mode === item ? "default" : "outline"}
            className="qr-mode-btn sm"
            onClick={() => setMode(item)}
          >
            {MODE_LABELS[item]}
          </Button>
        ))}
      </div>

      {error && (
        <p className="error" role="alert" style={{ marginTop: "12px" }}>
          {error}
        </p>
      )}

      <div className="qr-stage">
        {tokenData ? (
          <>
            <div className="qr-canvas-frame">
              <QRCodeSVG value={tokenData.token} size={248} level="M" includeMargin />
            </div>
            <div className="qr-countdown">
              <div className="qr-countdown-meta">
                <span>
                  Chế độ: <strong>{MODE_LABELS[tokenData.mode]}</strong>
                </span>
                <span>{`Tự đổi mã sau ${secondsLeft}s`}</span>
              </div>
              <div className="qr-countdown-bar" aria-hidden="true">
                <span style={{ width: `${percent}%` }} />
              </div>
            </div>
          </>
        ) : (
          <p role="status">{loading ? "Đang tạo mã QR điểm danh…" : "Chưa có mã QR."}</p>
        )}
      </div>

      <div className="qr-dialog-actions">
        <Button
          type="button"
          variant="outline"
          className="sm"
          disabled={!tokenData?.token}
          onClick={() => void copyToken()}
        >
          {copied ? <Check size={15} aria-hidden="true" /> : <Copy size={15} aria-hidden="true" />}
          {copied ? "Đã sao chép mã" : "Sao chép mã (kiểm thử)"}
        </Button>
        <Button
          type="button"
          variant="outline"
          className="sm"
          disabled={loading}
          onClick={() => void fetchToken(mode)}
        >
          <RefreshCw size={15} aria-hidden="true" />
          Làm mới ngay
        </Button>
        <Button type="button" className="sm" onClick={handleClose}>
          Đóng
        </Button>
      </div>
    </dialog>
  );
}

export function StudentQrScannerModal({
  session,
  onClose,
  onSuccess,
}: {
  session: Session;
  onClose: () => void;
  onSuccess?: (result: QrCheckInResponse) => void;
}) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const readerId = `qr-reader-${useId().replace(/:/g, "")}`;
  const scannerRef = useRef<{ stop: () => Promise<void>; clear: () => void } | null>(null);
  const submittingRef = useRef(false);
  const lastSubmittedRef = useRef<{ token: string; at: number } | null>(null);
  const geoFixRef = useRef<CachedGeoFix | null>(null);
  const geoInitialPromiseRef = useRef<Promise<CachedGeoFix | null> | null>(null);
  const onSuccessRef = useRef(onSuccess);

  const [cameraAttempt, setCameraAttempt] = useState(0);
  const [cameraState, setCameraState] = useState<"starting" | "ready" | "unavailable">("starting");
  const [cameraMessage, setCameraMessage] = useState("Đang khởi động camera sau…");
  const [geoState, setGeoState] = useState<"locating" | "ready" | "unavailable">("locating");
  const [geoMessage, setGeoMessage] = useState("Đang lấy vị trí GPS (không chặn điểm danh)…");
  const [submitting, setSubmitting] = useState(false);
  const [result, setResult] = useState<QrCheckInResponse | null>(null);
  const [error, setError] = useState("");
  const [manualToken, setManualToken] = useState("");

  useEffect(() => {
    onSuccessRef.current = onSuccess;
  }, [onSuccess]);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;
    if (!dialog.open) dialog.showModal();
    return () => {
      if (dialog.open) dialog.close();
    };
  }, []);

  // Pre-fetch GPS in background while modal is open so scanning never blocks or lags.
  useEffect(() => {
    if (result) return;
    let cancelled = false;
    let watchId: number | null = null;
    let resolveInitial: ((fix: CachedGeoFix | null) => void) | null = null;
    let settled = false;

    const finishInitial = (fix: CachedGeoFix | null) => {
      if (settled) return;
      settled = true;
      resolveInitial?.(fix);
    };

    geoInitialPromiseRef.current = new Promise<CachedGeoFix | null>((resolve) => {
      resolveInitial = resolve;
    });

    const initialTimer = window.setTimeout(() => {
      finishInitial(geoFixRef.current);
    }, 4_000);

    const handlePosition = (position: GeolocationPosition) => {
      const fix: CachedGeoFix = {
        latitude: position.coords.latitude,
        longitude: position.coords.longitude,
        accuracyMeters: Number.isFinite(position.coords.accuracy) ? position.coords.accuracy : null,
        capturedAt: Date.now(),
      };
      geoFixRef.current = fix;
      finishInitial(fix);
      if (cancelled) return;
      setGeoState("ready");
      setGeoMessage(
        fix.accuracyMeters != null
          ? `Đã xác định GPS (sai số ±${Math.round(fix.accuracyMeters)}m)`
          : "Đã xác định vị trí GPS",
      );
    };

    const handleError = (geoError: GeolocationPositionError) => {
      finishInitial(geoFixRef.current);
      if (cancelled || geoFixRef.current) return;
      setGeoState("unavailable");
      if (geoError.code === geoError.PERMISSION_DENIED) {
        setGeoMessage("Không có quyền GPS — bạn vẫn có thể quét QR điểm danh bình thường.");
      } else {
        setGeoMessage("Chưa lấy được tín hiệu GPS — bạn vẫn có thể điểm danh bình thường.");
      }
    };

    const options: PositionOptions = {
      enableHighAccuracy: true,
      maximumAge: 15_000,
      timeout: 6_000,
    };

    if (typeof window === "undefined" || !navigator.geolocation) {
      finishInitial(null);
      void Promise.resolve().then(() => {
        if (cancelled) return;
        setGeoState("unavailable");
        setGeoMessage("Trình duyệt không hỗ trợ GPS — bạn vẫn có thể điểm danh bình thường.");
      });
    } else if (typeof navigator.geolocation.watchPosition === "function") {
      watchId = navigator.geolocation.watchPosition(handlePosition, handleError, options);
    } else {
      navigator.geolocation.getCurrentPosition(handlePosition, handleError, options);
    }

    return () => {
      cancelled = true;
      window.clearTimeout(initialTimer);
      finishInitial(null);
      if (watchId !== null && typeof navigator !== "undefined" && navigator.geolocation) {
        navigator.geolocation.clearWatch(watchId);
      }
    };
  }, [result]);

  const stopCamera = useCallback(async () => {
    const instance = scannerRef.current;
    scannerRef.current = null;
    if (!instance) return;
    try {
      await instance.stop();
    } catch {
      // Ignore stop error if scanner was already stopped.
    }
    try {
      instance.clear();
    } catch {
      // Ignore cleanup error on unmount.
    }
  }, []);

  const resolveFreshGeoFix = useCallback(async (): Promise<CachedGeoFix | null> => {
    const current = geoFixRef.current;
    if (current && Date.now() - current.capturedAt < GEO_MAX_AGE_MS) {
      return current;
    }
    const pending = geoInitialPromiseRef.current;
    if (!pending) return null;

    const candidate = await Promise.race([
      pending,
      new Promise<null>((resolve) => window.setTimeout(() => resolve(null), GEO_WAIT_MS)),
    ]);
    if (candidate && Date.now() - candidate.capturedAt < GEO_MAX_AGE_MS) {
      return candidate;
    }
    return null;
  }, []);

  const submitToken = useCallback(
    async (rawToken: string, fromCamera: boolean) => {
      const cleaned = rawToken.trim();
      if (!cleaned || submittingRef.current) return;

      const now = Date.now();
      if (
        fromCamera &&
        lastSubmittedRef.current &&
        lastSubmittedRef.current.token === cleaned &&
        now - lastSubmittedRef.current.at < 4_000
      ) {
        return;
      }

      submittingRef.current = true;
      lastSubmittedRef.current = { token: cleaned, at: now };
      setSubmitting(true);
      setError("");

      try {
        const fix = await resolveFreshGeoFix();
        const response = await redeemQrCheckIn(
          cleaned,
          session,
          fix
            ? {
                latitude: fix.latitude,
                longitude: fix.longitude,
                accuracyMeters: fix.accuracyMeters,
              }
            : undefined,
        );
        setResult(response);
        setManualToken("");
        onSuccessRef.current?.(response);
        await stopCamera();
      } catch (failure) {
        setError(
          failure instanceof ApiError
            ? failure.message
            : "Không gửi được yêu cầu điểm danh. Vui lòng kiểm tra kết nối và thử lại.",
        );
      } finally {
        submittingRef.current = false;
        setSubmitting(false);
      }
    },
    [resolveFreshGeoFix, session, stopCamera],
  );

  useEffect(() => {
    if (result) return;
    let cancelled = false;

    async function initCamera() {
      await stopCamera();
      if (cancelled || typeof window === "undefined") return;

      const isLocalhost =
        window.location.hostname === "localhost" || window.location.hostname === "127.0.0.1";
      if (!window.isSecureContext && !isLocalhost) {
        setCameraState("unavailable");
        setCameraMessage(
          "Trình duyệt yêu cầu kết nối HTTPS để mở camera trên thiết bị di động. Bạn vẫn có thể dùng mục \"Nhập mã thủ công\" bên dưới.",
        );
        return;
      }

      if (!navigator.mediaDevices?.getUserMedia) {
        setCameraState("unavailable");
        setCameraMessage(
          "Trình duyệt hiện tại không hỗ trợ truy cập camera. Hãy dùng mục \"Nhập mã thủ công\" bên dưới.",
        );
        return;
      }

      try {
        const { Html5Qrcode } = await import("html5-qrcode");
        if (cancelled) return;
        const element = document.getElementById(readerId);
        if (!element) return;

        const scanner = new Html5Qrcode(readerId);
        scannerRef.current = scanner;
        await scanner.start(
          { facingMode: "environment" },
          { fps: 10, qrbox: { width: 220, height: 220 } },
          (decodedText) => {
            void submitToken(decodedText, true);
          },
          () => {
            // Ignore per-frame decode misses.
          },
        );

        if (cancelled || scannerRef.current !== scanner) {
          await scanner.stop().catch(() => undefined);
          scanner.clear();
          return;
        }

        setCameraState("ready");
        setCameraMessage("");
      } catch (failure) {
        scannerRef.current = null;
        if (cancelled) return;
        const errName = failure instanceof Error ? failure.name : "";
        const errText = failure instanceof Error ? failure.message : String(failure);
        setCameraState("unavailable");
        if (
          errName === "NotAllowedError" ||
          errName === "PermissionDeniedError" ||
          /permission|denied/i.test(errText)
        ) {
          setCameraMessage(
            "Bạn đã từ chối quyền camera. Hãy cho phép camera trong cài đặt trình duyệt rồi bấm \"Mở lại camera\", hoặc nhập mã thủ công bên dưới.",
          );
        } else if (errName === "NotFoundError" || /not found|no camera/i.test(errText)) {
          setCameraMessage(
            "Không tìm thấy camera trên thiết bị này. Bạn có thể dùng mục \"Nhập mã thủ công\" bên dưới để kiểm thử.",
          );
        } else {
          setCameraMessage(
            "Không thể mở camera trên trình duyệt này. Hãy kiểm tra quyền camera, kết nối HTTPS, hoặc nhập mã thủ công bên dưới.",
          );
        }
      }
    }

    void initCamera();

    return () => {
      cancelled = true;
      void stopCamera();
    };
  }, [cameraAttempt, readerId, result, stopCamera, submitToken]);

  function retryCamera() {
    setCameraState("starting");
    setCameraMessage("Đang khởi động camera sau…");
    setCameraAttempt((count) => count + 1);
  }

  function handleClose() {
    void stopCamera();
    onClose();
  }

  function handleManualSubmit(event: FormEvent) {
    event.preventDefault();
    void submitToken(manualToken, false);
  }

  const hasSoftWarning =
    (result?.isLate && result.mode === "CheckIn") ||
    result?.locationStatus === "OutOfRange" ||
    result?.locationStatus === "Unavailable";

  return (
    <dialog
      ref={dialogRef}
      className="qr-dialog"
      aria-labelledby="student-qr-title"
      onCancel={(event) => {
        event.preventDefault();
        handleClose();
      }}
    >
      <div className="qr-dialog-head">
        <div>
          <h2 id="student-qr-title">
            <ScanLine size={20} aria-hidden="true" />
            Quét QR điểm danh
          </h2>
          <p className="qr-dialog-sub">
            Hướng camera vào mã QR trên màn hình cán bộ phụ trách để điểm danh vào hoặc ra.
          </p>
        </div>
        <Button type="button" variant="outline" className="sm" onClick={handleClose} aria-label="Đóng">
          <X size={16} aria-hidden="true" />
        </Button>
      </div>

      {!result && (
        <>
          <div className={`qr-geo-status qr-geo-status--${geoState}`} role="status">
            <MapPin size={15} aria-hidden="true" />
            <span>{geoMessage}</span>
          </div>
          <div className="qr-scanner-stage">
            <div id={readerId} className="qr-scanner-reader" />
            {cameraState !== "ready" && (
              <div className="qr-scanner-placeholder">
                <Camera size={24} aria-hidden="true" style={{ margin: "0 auto 8px" }} />
                <p>{cameraMessage}</p>
                {cameraState === "unavailable" && (
                  <Button
                    type="button"
                    variant="outline"
                    className="sm"
                    style={{ marginTop: "10px" }}
                    onClick={retryCamera}
                  >
                    Mở lại camera
                  </Button>
                )}
              </div>
            )}
          </div>
        </>
      )}

      {submitting && (
        <p role="status" style={{ marginTop: "12px" }}>
          Đang xác thực mã QR và ghi nhận điểm danh…
        </p>
      )}

      {error && (
        <p className="error" role="alert" style={{ marginTop: "12px" }}>
          {error}
        </p>
      )}

      {result && (
        <div
          className={
            "qr-result-box " +
            (hasSoftWarning ? "qr-result-box--late" : "qr-result-box--success")
          }
          role="status"
        >
          <div className="qr-result-title">
            {hasSoftWarning ? (
              <AlertTriangle size={18} aria-hidden="true" />
            ) : (
              <CheckCircle2 size={18} aria-hidden="true" />
            )}
            <span>
              {result.alreadyRecorded
                ? `Bạn đã ${result.mode === "CheckIn" ? "điểm danh vào" : "điểm danh ra"} trước đó`
                : `${result.mode === "CheckIn" ? "Điểm danh vào" : "Điểm danh ra"} thành công`}
            </span>
          </div>
          <div>
            <strong>{activityTitle(result.activityTitle)}</strong>
          </div>
          <div>Thời điểm ghi nhận: {time(result.recordedAt)}</div>
          {result.isLate && (
            <div>
              <span className="badge status-closed">Đến muộn (sau 15 phút tính từ giờ bắt đầu)</span>
            </div>
          )}
          {result.locationStatus === "Verified" && (
            <div>
              <span className="badge status-registered">
                Đúng vị trí
                {result.distanceMeters != null ? ` (cách ${Math.round(result.distanceMeters)}m)` : ""}
              </span>
            </div>
          )}
          {result.locationStatus === "OutOfRange" && (
            <>
              <div>
                <span className="badge status-closed">
                  Ngoài vùng cho phép
                  {result.distanceMeters != null ? ` (cách ${Math.round(result.distanceMeters)}m)` : ""}
                </span>
              </div>
              <div className="qr-geo-note">
                Điểm danh vẫn được ghi nhận và gắn cảnh báo vị trí để cán bộ kiểm tra.
              </div>
            </>
          )}
          {result.locationStatus === "Unavailable" && (
            <>
              <div>
                <span className="badge status-draft">Không có GPS</span>
              </div>
              <div className="qr-geo-note">
                Không xác định được vị trí thiết bị; điểm danh vẫn được ghi nhận để cán bộ đối chiếu.
              </div>
            </>
          )}
        </div>
      )}

      {!result && (
        <details className="qr-manual-fallback">
          <summary>Nhập mã thủ công (dự phòng khi không có camera)</summary>
          <form className="qr-manual-form" onSubmit={handleManualSubmit}>
            <input
              type="text"
              aria-label="Mã QR điểm danh"
              placeholder="Dán mã QR dạng v1...."
              value={manualToken}
              disabled={submitting}
              onChange={(event) => setManualToken(event.target.value)}
              required
            />
            <Button type="submit" className="sm" disabled={submitting || !manualToken.trim()}>
              {submitting ? "Đang xác nhận…" : "Xác nhận điểm danh"}
            </Button>
          </form>
        </details>
      )}

      <div className="qr-dialog-actions">
        {result && (
          <Button
            type="button"
            variant="outline"
            className="sm"
            onClick={() => {
              setResult(null);
              setError("");
              setCameraState("starting");
              setCameraMessage("Đang khởi động camera sau…");
              setGeoState("locating");
              setGeoMessage("Đang lấy vị trí GPS (không chặn điểm danh)…");
              lastSubmittedRef.current = null;
            }}
          >
            Quét mã khác
          </Button>
        )}
        <Button type="button" className="sm" onClick={handleClose}>
          Đóng
        </Button>
      </div>
    </dialog>
  );
}
