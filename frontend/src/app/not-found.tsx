import Link from "next/link";
import { ArrowLeft, Home as HomeIcon, LogIn } from "lucide-react";
import { CampusBrand } from "@/components/campus-brand";

export default function NotFound() {
  return (
    <div
      style={{
        minHeight: "100vh",
        display: "grid",
        placeItems: "center",
        padding: "24px 16px",
        background: "var(--bg)",
      }}
    >
      <main
        className="card"
        style={{
          width: "min(520px, 100%)",
          padding: "32px 28px",
          textAlign: "center",
          display: "grid",
          gap: "14px",
          justifyItems: "center",
        }}
      >
        <CampusBrand />
        <p
          style={{
            margin: "8px 0 0",
            fontSize: "48px",
            lineHeight: 1,
            fontWeight: 760,
            letterSpacing: "-0.04em",
            color: "var(--accent)",
          }}
        >
          404
        </p>
        <h1 style={{ margin: 0, fontSize: "24px" }}>Không tìm thấy trang</h1>
        <p style={{ margin: 0, color: "var(--text-muted)", maxWidth: "40ch" }}>
          Đường dẫn bạn truy cập không tồn tại hoặc đã được thay đổi. Vui lòng kiểm tra lại địa chỉ
          hoặc quay về trang chủ.
        </p>
        <div
          className="row"
          style={{ justifyContent: "center", gap: "10px", marginTop: "8px", flexWrap: "wrap" }}
        >
          <Link className="btn primary" href="/">
            <HomeIcon size={16} aria-hidden="true" /> Về trang chủ
          </Link>
          <Link className="btn" href="/login">
            <LogIn size={16} aria-hidden="true" /> Cổng thông tin
          </Link>
        </div>
        <Link
          href="/#hoi-dap"
          style={{
            marginTop: "6px",
            fontSize: "13px",
            color: "var(--accent)",
            display: "inline-flex",
            alignItems: "center",
            gap: "6px",
          }}
        >
          <ArrowLeft size={14} aria-hidden="true" /> Xem hướng dẫn &amp; hỏi đáp
        </Link>
      </main>
    </div>
  );
}
