import type { Metadata } from "next";
import "@fontsource-variable/inter";
import "./globals.css";
import "./login.css";
import "./campus.css";
import "./motion.css";
import { AuthProvider } from "@/features/auth-context";
export const metadata: Metadata = {
  title: "Lao động sinh viên",
  description: "Hệ thống đăng ký và quản lý lao động sinh viên DEMO",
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
