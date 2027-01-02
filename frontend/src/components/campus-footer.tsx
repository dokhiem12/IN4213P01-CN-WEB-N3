"use client";

import Link from "next/link";
import type { MouseEvent } from "react";
import { ArrowRight, ArrowUp, BookOpen, CircleHelp, Mail, Phone } from "lucide-react";
import { AccessLink } from "./access-link";
import { CampusBrand } from "./campus-brand";
import { CampusSkyline } from "./campus-skyline";

const configuredEmail = process.env.NEXT_PUBLIC_CONTACT_EMAIL?.trim() || "";
const configuredPhone = process.env.NEXT_PUBLIC_CONTACT_PHONE?.trim() || "";
const contactEmail = configuredEmail || "phong-tbxdcb@demo.invalid";
const isDemoEmail = !configuredEmail;
const contactPhone = configuredPhone || "0277 000 0000";
const isDemoPhone = !configuredPhone;
const contactPhoneHref = "tel:" + contactPhone.replace(/[^\d+]/g, "");

function scrollSmooth(targetId?: string) {
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const behavior: ScrollBehavior = reduceMotion ? "auto" : "smooth";
  if (!targetId || targetId === "trang-chu") {
    window.scrollTo({ top: 0, behavior });
    return;
  }
  document.getElementById(targetId)?.scrollIntoView({ behavior, block: "start" });
}

function BackToTop() {
  function handleClick(event: MouseEvent<HTMLAnchorElement>) {
    if (typeof window === "undefined") return;
    event.preventDefault();
    if (window.location.pathname === "/" && window.location.hash) {
      window.history.replaceState(null, "", "/");
      window.dispatchEvent(new HashChangeEvent("hashchange"));
    }
    scrollSmooth("trang-chu");
  }

  return (
    <a className="back-to-top" href="#trang-chu" onClick={handleClick}>
      Về đầu trang <span><ArrowUp size={17} /></span>
    </a>
  );
}

export function CampusFooter({ dashboard }: { dashboard?: string }) {
  function handleSectionLink(event: MouseEvent<HTMLAnchorElement>, id: string) {
    if (typeof window === "undefined" || window.location.pathname !== "/") return;
    event.preventDefault();
    const nextUrl = "/#" + id;
    if (window.location.pathname + window.location.hash !== nextUrl) {
      window.history.replaceState(null, "", nextUrl);
      window.dispatchEvent(new HashChangeEvent("hashchange"));
    }
    scrollSmooth(id);
  }

  if (!dashboard) {
    return (
      <footer className="workspace-footer">
        <small>{`© ${new Date().getFullYear()} Lao động sinh viên`}</small>
        <Link href="/#hoi-dap"><CircleHelp size={16}/> Hỗ trợ</Link>
        <BackToTop />
      </footer>
    );
  }

  return (
    <footer className="public-footer">
      <div className="skyline-band"><CampusSkyline /></div>
      <div className="footer-body">
        <div className="welcome-wrap">
          <div className="footer-content">
            <div className="footer-about">
              <CampusBrand />
              <p>Cổng đăng ký và theo dõi hoạt động lao động dành cho sinh viên.</p>
            </div>
            <div className="footer-group">
              <h3>Liên kết nhanh</h3>
              <a href="#tien-ich" onClick={(e) => handleSectionLink(e, "tien-ich")}>Các tiện ích</a>
              <a href="#huong-dan" onClick={(e) => handleSectionLink(e, "huong-dan")}>
                <BookOpen size={16} aria-hidden="true" /> Hướng dẫn đăng ký
              </a>
              <a href="#hoi-dap" onClick={(e) => handleSectionLink(e, "hoi-dap")}>
                <CircleHelp size={16} aria-hidden="true" /> Câu hỏi thường gặp
              </a>
            </div>
            <div className="footer-group">
              <h3>Đơn vị phụ trách</h3>
              <p>Phòng Thiết bị và Xây dựng cơ bản</p>
              <a href={`mailto:${contactEmail}`}>
                <Mail size={16} aria-hidden="true" />
                <span>{isDemoEmail ? `${contactEmail} (DEMO)` : contactEmail}</span>
              </a>
              <a href={contactPhoneHref}>
                <Phone size={16} aria-hidden="true" />
                <span>{isDemoPhone ? `${contactPhone} (DEMO)` : contactPhone}</span>
              </a>
              <AccessLink href={dashboard} className="footer-account">
                {dashboard === "/login" ? "Đăng nhập hệ thống" : "Mở trang tổng quan"} <ArrowRight size={17}/>
              </AccessLink>
            </div>
          </div>
          <div className="footer-bottom">
            <small>{`© ${new Date().getFullYear()} Lao động sinh viên`}</small>
            <BackToTop />
          </div>
        </div>
      </div>
    </footer>
  );
}
