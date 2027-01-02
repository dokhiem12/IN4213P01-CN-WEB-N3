"use client";

import { useEffect, useRef, useState, type MouseEvent } from "react";
import { CampusScene } from "@/components/campus-scene";
import { AccessLink } from "@/components/access-link";
import { ArrowRight, ArrowUpRight, BookOpen, ChevronDown, CircleHelp, Leaf, Play, X } from "lucide-react";
import { CampusFooter } from "@/components/campus-footer";
import { CampusBrand } from "@/components/campus-brand";
import { ServiceArt } from "@/components/service-art";
import { Login } from "@/features/login";
import { PublicNotices } from "@/features/notices";
import { useSession } from "@/features/auth-context";
import "@/app/home.css";

const services = [
  ["activities", "Đăng ký lao động", "Tìm đợt còn chỗ theo lịch học của bạn."],
  ["registrations", "Lịch tham gia", "Xem lịch đã đăng ký và nơi tập trung."],
  ["profile", "Kết quả lao động", "Tra cứu số buổi đã được công nhận."],
] as const;

const adminServices = [
  ["activities", "Đợt lao động", "Quản lý lịch và danh sách đăng ký.", "/admin/activities"],
  ["registrations", "Sinh viên", "Tra cứu hồ sơ và số buổi tích lũy.", "/admin/students"],
  ["profile", "Giấy xác nhận", "Xem danh sách chờ cấp và nhận giấy.", "/admin/certificates"],
] as const;

const steps = [
  ["Chọn đợt phù hợp", "Đăng nhập bằng tài khoản sinh viên. Mở Đợt lao động để xem thời gian, địa điểm và số buổi của từng đợt."],
  ["Xác nhận đăng ký", "Đọc tiêu chí hoàn thành rồi chọn Đăng ký. Kiểm tra lịch trong mục Lao động của tôi trước khi đến điểm tập trung."],
  ["Tham gia và xem kết quả", "Gặp cán bộ để điểm danh, nhận việc và nghiệm thu trước khi ra về. Số buổi được cập nhật khi cán bộ xác nhận kết quả."],
];

const questions = [
  ["Tôi chưa có tài khoản thì làm thế nào?", "Nhà trường cấp tài khoản cho sinh viên. Nếu chưa nhận được tài khoản, hãy liên hệ cán bộ phụ trách để kiểm tra hồ sơ."],
  ["Tôi quên mật khẩu thì làm thế nào?", "Chọn Đăng nhập → Quên mật khẩu? và nhập mã sinh viên. Nhập mã OTP 6 chữ số gửi đến email trường đã xác minh trong vòng 5 phút để đặt mật khẩu mới. Nếu không truy cập được email, chọn Nhờ cán bộ hỗ trợ. Khi đã nhận mã dự phòng, chọn Tôi đã có mã của cán bộ."],
  ["Tôi có thể đăng ký hai đợt cùng giờ không?", "Bạn có thể chọn một trong hai đợt. Hệ thống kiểm tra lịch riêng của bạn và cho phép hai đợt liền nhau nếu giờ kết thúc đợt trước trùng giờ bắt đầu đợt sau."],
  ["Tôi có thể hủy đăng ký khi nào?", "Vào mục Lao động của tôi và chọn Tự hủy ít nhất 24 giờ trước khi đợt bắt đầu. Suất trống sẽ được trả lại ngay."],
  ["Tôi xem tiến độ và giấy xác nhận ở đâu?", "Mở Tổng quan sau khi đăng nhập. Mục Tiến độ lao động hiển thị số buổi đã được công nhận và tình trạng giấy xác nhận. Khi nhận giấy, bạn nộp lại cho khoa."],
];

const anchors = [
  ["trang-chu", "Trang chủ"], ["tien-ich", "Tiện ích"], ["thong-bao", "Thông báo"], ["huong-dan", "Hướng dẫn"], ["hoi-dap", "Hỏi đáp"],
] as const;

function prefersReducedMotion() {
  return typeof window !== "undefined" && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
}

function scrollToHomeSection(id: string) {
  const behavior: ScrollBehavior = prefersReducedMotion() ? "auto" : "smooth";
  if (id === "trang-chu") {
    window.scrollTo({ top: 0, behavior });
    return true;
  }
  const target = document.getElementById(id);
  if (!target) return false;
  target.scrollIntoView({ behavior, block: "start" });
  return true;
}

function HomeNav() {
  const [current, setCurrent] = useState<string>("trang-chu");
  const preferredRef = useRef<string | null>(null);

  useEffect(() => {
    const sections = anchors
      .map(([id]) => document.getElementById(id))
      .filter((el): el is HTMLElement => el !== null);

    function update() {
      if (window.scrollY < 40) {
        if (!window.location.hash || window.location.hash === "#trang-chu") {
          preferredRef.current = null;
          setCurrent("trang-chu");
          return;
        }
      }
      const headerHeight = document.querySelector(".welcome-head")?.getBoundingClientRect().height ?? 80;
      const threshold = headerHeight + 48;
      const visible = sections.filter(section => section.getBoundingClientRect().top <= threshold);
      const nearBottom = window.innerHeight + window.scrollY >= document.documentElement.scrollHeight - 24;
      const hashId = window.location.hash.replace(/^#/, "");
      const last = nearBottom ? sections.at(-1) : visible.at(-1);
      if (!last) {
        setCurrent("trang-chu");
        return;
      }
      // The guide and FAQ share a row on desktop; prefer the explicitly chosen/hashed sibling when on that row.
      const preferredId = preferredRef.current ?? (hashId || null);
      const preferred = preferredId ? sections.find(section => section.id === preferredId) : null;
      if (preferred && Math.abs(preferred.offsetTop - last.offsetTop) <= 8) {
        setCurrent(preferred.id);
      } else {
        setCurrent(last.id);
      }
    }

    function onHashChange() {
      const hashId = window.location.hash.replace(/^#/, "");
      preferredRef.current = hashId || null;
      update();
    }

    update();
    window.addEventListener("hashchange", onHashChange);
    window.addEventListener("scroll", update, { passive: true });
    window.addEventListener("resize", update);
    return () => {
      window.removeEventListener("hashchange", onHashChange);
      window.removeEventListener("scroll", update);
      window.removeEventListener("resize", update);
    };
  }, []);

  function handleNavClick(event: MouseEvent<HTMLAnchorElement>, id: string) {
    event.preventDefault();
    preferredRef.current = id === "trang-chu" ? null : id;
    setCurrent(id);
    const nextUrl = id === "trang-chu" ? "/" : "/#" + id;
    if (window.location.pathname + window.location.hash !== nextUrl) {
      window.history.replaceState(null, "", nextUrl);
    }
    scrollToHomeSection(id);
  }

  return (
    <nav aria-label="Điều hướng trang chủ">
      {anchors.map(([id, title]) => (
        <a
          key={id}
          href={id === "trang-chu" ? "/" : "#" + id}
          aria-current={current === id ? "location" : undefined}
          onClick={(event) => handleNavClick(event, id)}
        >
          {title}
        </a>
      ))}
    </nav>
  );
}

function QuickGuide({ destination }: { destination: string }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [index, setIndex] = useState(0);
  const heading = useRef<HTMLHeadingElement>(null);
  function moveTo(step: number) {
    setIndex(step);
    heading.current?.focus();
  }
  const [title, text] = steps[index];
  return (
    <>
      <button className="guide-trigger" type="button" onClick={() => {
        setIndex(0);
        dialog.current?.showModal();
      }}>
        <span><Play size={15} fill="currentColor" /></span> Hướng dẫn nhanh
      </button>
      <dialog ref={dialog} aria-label="Hướng dẫn tham gia" className="quick-guide">
        <button className="guide-close" type="button" aria-label="Đóng hướng dẫn" onClick={() => dialog.current?.close()}>
          <X size={20}/>
        </button>
        <div className={"guide-art service-" + services[index][0]}>
          <ServiceArt key={title} kind={services[index][0]} />
        </div>
        <div className="guide-body">
          <div aria-live="polite" aria-atomic="true">
            <small>Bước {index + 1} / {steps.length}</small>
            <h2 ref={heading} tabIndex={-1}>{title}</h2>
            <p>{text}</p>
          </div>
          <div className="guide-controls">
            <button className="btn" type="button" disabled={!index} onClick={() => moveTo(index - 1)}>Quay lại</button>
            {index < steps.length - 1
              ? <button className="btn primary" type="button" onClick={() => moveTo(index + 1)}>Tiếp theo <ArrowRight size={16}/></button>
              : <AccessLink className="btn primary" href={destination} onOpen={() => dialog.current?.close()}>Xem các đợt <ArrowRight size={16}/></AccessLink>}
          </div>
        </div>
      </dialog>
    </>
  );
}

export function Home({ loginOpen = false }: { loginOpen?: boolean }) {
  const { session } = useSession();
  const admin = session?.account.role === "Admin";
  const activities = admin ? "/admin/activities" : session ? "/student/activities" : "/login?next=activities";
  const dashboard = session ? "/" + session.account.role.toLowerCase() + "/dashboard" : "/login";

  useEffect(() => {
    if (loginOpen) return;
    let rafId = 0;
    let followUpTimer = 0;

    function scrollToCurrentHash() {
      const hashId = window.location.hash.replace(/^#/, "");
      if (!hashId) return;
      if (!anchors.some(([id]) => id === hashId)) return;
      cancelAnimationFrame(rafId);
      window.clearTimeout(followUpTimer);
      rafId = requestAnimationFrame(() => {
        scrollToHomeSection(hashId);
        // Re-align once after async public notices settle so the target stays cleanly below the sticky header.
        followUpTimer = window.setTimeout(() => {
          if (window.location.hash.replace(/^#/, "") === hashId) {
            const el = document.getElementById(hashId);
            const headerHeight = document.querySelector(".welcome-head")?.getBoundingClientRect().height ?? 80;
            if (el) {
              const rect = el.getBoundingClientRect();
              if (rect.top < headerHeight || rect.top > window.innerHeight * 0.75) {
                scrollToHomeSection(hashId);
              }
            }
          }
        }, 350);
      });
    }

    scrollToCurrentHash();
    window.addEventListener("hashchange", scrollToCurrentHash);
    return () => {
      cancelAnimationFrame(rafId);
      window.clearTimeout(followUpTimer);
      window.removeEventListener("hashchange", scrollToCurrentHash);
    };
  }, [loginOpen]);

  return (
    <>
    <div className="welcome" id="trang-chu" aria-hidden={loginOpen || undefined}>
      <header className="welcome-head">
        <div className="welcome-wrap">
          <CampusBrand />
          <HomeNav />
          <AccessLink href={dashboard} className="btn primary">{session ? "Tổng quan" : "Đăng nhập"} <ArrowRight size={17}/></AccessLink>
        </div>
      </header>
      <main className="welcome-main">
        <section className="campus-hero">
          <div className="welcome-wrap hero-inner">
            <div className="hero-copy">
              <div className="hero-label"><Leaf size={17}/> Cổng đăng ký lao động</div>
              <h1>Chung tay vì một<br/><em>khuôn viên xanh
                <svg aria-hidden="true" viewBox="0 0 224 23" fill="currentColor">
                  <path d="M3 16Q91 -6 221 9Q105 6 4 22Z"/>
                  <path d="M61 21Q109 11 194 14Q107 15 61 23Z"/>
                </svg>
              </em></h1>
              <p>Chọn đợt lao động phù hợp với lịch học, theo dõi lịch tham gia và xem số buổi bạn đã tích lũy.</p>
              <div className="hero-actions">
                <AccessLink className="btn primary" href={activities}>{admin ? "Quản lý đợt" : "Tìm đợt lao động"} <ArrowRight size={19}/></AccessLink>
                <QuickGuide destination={activities} />
              </div>
            </div>
            <CampusScene />
          </div>
        </section>
        <section id="tien-ich" className="welcome-wrap">
          <h2>{admin ? "Tiện ích quản trị" : "Tiện ích sinh viên"}</h2>
          <div className="service-grid">
            {(admin ? adminServices : services).map(([kind, title, text, adminPath]) => (
              <AccessLink key={kind} className={"service-tile service-" + kind}
                href={adminPath ?? (session ? "/student/" + kind : "/login?next=" + kind)}>
                <h3>{title}</h3>
                <p>{text}</p>
                <span><ArrowUpRight size={19}/></span>
                <ServiceArt kind={kind} />
              </AccessLink>
            ))}
          </div>
        </section>
        <PublicNotices />
        <section className="welcome-wrap guest-info">
          <div id="huong-dan">
            <h2><BookOpen size={24}/>Hướng dẫn tham gia</h2>
            <ol>{steps.map(([title, text], i) => (
              <li key={title}><span>0{i+1}</span><div><h3>{title}</h3><p>{text}</p></div></li>
            ))}</ol>
          </div>
          <div id="hoi-dap">
            <h2><CircleHelp size={25}/>Câu hỏi thường gặp</h2>
            {questions.map(([title, text]) => (
              <details key={title}>
                <summary>{title}<ChevronDown size={18}/></summary>
                <p>{text}</p>
              </details>
            ))}
          </div>
        </section>
      </main>
      <CampusFooter dashboard={dashboard} />
    </div>
    {loginOpen && <Login />}
    </>
  );
}
