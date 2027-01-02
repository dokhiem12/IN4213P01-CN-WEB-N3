import Link from "next/link";
import { ArrowRight, ArrowUp, BookOpen, CircleHelp } from "lucide-react";
import { AccessLink } from "./access-link";
import { CampusBrand } from "./campus-brand";
import { CampusSkyline } from "./campus-skyline";

function BackToTop() {
  return (
    <a className="back-to-top" href="#trang-chu">
      Về đầu trang <span><ArrowUp size={17} /></span>
    </a>
  );
}

export function CampusFooter({ dashboard }: { dashboard?: string }) {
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
              <a href="#tien-ich">Các tiện ích</a>
              <a href="#huong-dan"><BookOpen size={16}/> Hướng dẫn đăng ký</a>
              <a href="#hoi-dap"><CircleHelp size={16}/> Câu hỏi thường gặp</a>
            </div>
            <div className="footer-group">
              <h3>Đơn vị phụ trách</h3>
              <p>Phòng Thiết bị và Xây dựng cơ bản</p>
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
