# 5. Tài khoản và truy cập

**Trạng thái · Đã triển khai (DEMO).** Quy tắc hiện hành nằm ở [đặc tả nghiệp vụ](../DAC_TA_NGHIEP_VU_MO_RONG.md). Các chỗ ghi “hiện tại”, “đề xuất” bên dưới là bối cảnh lúc lập kế hoạch. Riêng mục 5.4 cần cấu hình SMTP mới gửi được thư.

**Mục tiêu.** Sinh viên và cán bộ có thể sử dụng hệ thống ổn định khi cả lớp dùng chung Wi-Fi. Sinh viên quên mật khẩu có thể tự khôi phục qua email trường.

## 5.1. Giữ phiên đăng nhập khi tải lại trang

Phiên đăng nhập hiện được giữ trong bộ nhớ của trang. Khi người dùng nhấn F5 hoặc mở lại đường dẫn trong cùng phiên, hệ thống cần kiểm tra phiên với máy chủ rồi hiển thị đúng trang và đúng vai trò. Trong lúc kiểm tra, giao diện hiển thị trạng thái đang tải để tránh chuyển nhầm về trang đăng nhập.

**Cách lưu phiên đề xuất.** Dùng cookie `HttpOnly`, `Secure`, `SameSite` do máy chủ cấp, để mã JavaScript trên trang không đọc được phiên. Vì trình duyệt tự gửi cookie nên phải có biện pháp chống giả mạo yêu cầu (CSRF). Không lưu token vào localStorage.

**Nghiệm thu.** Thử riêng với Student và Admin. Nhấn F5 tại một trang cần đăng nhập vẫn mở được trang đó nếu phiên còn hiệu lực. Sau khi đăng xuất, hết hạn hoặc bị thu hồi phiên, tải lại trang phải yêu cầu đăng nhập. Không hiển thị dữ liệu của người dùng trước.

## 5.2. Điều chỉnh giới hạn đăng nhập khi dùng chung Wi-Fi

Hiện tại API đăng nhập giới hạn 12 yêu cầu mỗi phút trên một địa chỉ IP. Khi nhiều sinh viên dùng chung mạng, người đăng nhập sau có thể bị chặn dù nhập đúng. Đề xuất theo dõi số lần thử theo tài khoản kết hợp giới hạn theo IP phù hợp với mạng dùng chung. Vẫn kiểm soát các lần đăng nhập sai liên tiếp.

**Nghiệm thu.** Mô phỏng một lớp 40 tài khoản DEMO đăng nhập trong cùng một phút từ một IP. Các tài khoản hợp lệ đăng nhập được. Thử sai liên tục trên một tài khoản phải bị giới hạn mà các tài khoản khác vẫn dùng được.

## 5.3. Tách giới hạn gọi API theo người dùng

Hiện mọi người dùng chung hạn mức 600 yêu cầu mỗi phút. Đề xuất tính hạn mức riêng theo danh tính đã xác thực và theo nhóm API. Yêu cầu chưa đăng nhập được kiểm soát riêng. Giữ các giới hạn chuyên biệt cho đăng nhập, khôi phục mật khẩu, đổi mật khẩu, quét QR điểm danh và trợ lý AI.

**Nghiệm thu.** Khi tài khoản A vượt hạn mức, A nhận phản hồi HTTP `429` cùng hướng dẫn thử lại. Tài khoản B vẫn xem danh sách và đăng ký được nếu đáp ứng điều kiện. Kiểm tra cả trường hợp A và B dùng chung IP.

## 5.4. Khôi phục mật khẩu bằng OTP qua email trường

Sinh viên chọn **Quên mật khẩu**, nhập mã sinh viên, nhận OTP tại email trường đã xác minh, xác thực mã và đặt mật khẩu mới. Khi không truy cập được email, sinh viên có thể gửi yêu cầu để cán bộ xác minh và cấp mã dự phòng. Không cho phép người dùng tự chọn địa chỉ nhận OTP tại màn hình công khai.

Thông số DEMO đề xuất gồm OTP 6 chữ số, hiệu lực 5 phút, chờ 60 giây để gửi lại và tối đa 5 lần nhập sai mỗi mã. Mật khẩu mới dài tối thiểu 6 ký tự, thống nhất với cấp tài khoản và đổi mật khẩu. Email đang ngoài phạm vi trong `AGENTS.md`, nên nhóm cần duyệt và cập nhật tài liệu trước khi làm. Chi tiết nằm trong [đặc tả OTP qua email trường](04-quen-mat-khau-otp-email-truong.md).

**Nghiệm thu.** Kiểm tra nhận thư, mã sai, hết hạn, gửi lại, dùng lại mã và luồng cán bộ hỗ trợ. Sau khi đặt lại thành công, phiên cũ phải mất hiệu lực kể cả khi nhấn F5. Phân biệt kết quả gửi thư thật với thử nghiệm dùng dịch vụ mô phỏng.

## Phối hợp triển khai

- Ưu tiên sửa lỗi tải lại trang ở mục 5.1 để có thể chạy thử đăng nhập và đăng ký với [dữ liệu DEMO của phần 7](07-dot-lao-dong-va-giao-dien-di-dong.md).
- Thống nhất cách xác minh email với nhóm [nhập hồ sơ từ Excel](06-ho-so-sinh-vien-va-giay-xac-nhan.md) trước khi thử gửi OTP. Dùng một lớp DEMO trên cùng mạng để kiểm tra đăng nhập và giới hạn truy cập.
