import type { Metadata } from "next";
import "@fontsource-variable/inter";
import "./globals.css";
import "./login.css";
import "./campus.css";
import "./schedule.css";
import "./activity-week.css";
import "./feedback.css";
import "./garden.css";
import "./qr-attendance.css";
import "./motion.css";
import { AuthProvider } from "@/features/auth-context";
export const metadata: Metadata = {
  title: "Lao động sinh viên",
  description: "Đăng ký đợt lao động, xem lịch và theo dõi số buổi đã hoàn thành.",
};
export default function RootLayout({
  children,
}: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="vi" data-scroll-behavior="smooth">
      <body><AuthProvider>{children}</AuthProvider></body>
    </html>
  );
}
