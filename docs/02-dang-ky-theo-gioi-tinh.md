# 2. Đăng ký theo giới tính

**Trạng thái · Đã triển khai (DEMO).** Quy tắc hiện hành nằm ở mục 3.1 và 4.1 của [đặc tả nghiệp vụ](../DAC_TA_NGHIEP_VU_MO_RONG.md). Admin chọn đối tượng được đăng ký cho từng đợt. Mức độ công việc và đối tượng tham gia là hai thông tin độc lập.

> **Ba lựa chọn trên form tạo đợt** gồm Tất cả sinh viên, Chỉ nam và Chỉ nữ. Với người không đủ điều kiện, thẻ dùng nền xám nhẹ, giữ chữ dễ đọc, hiển thị ổ khóa và giải thích lý do. Sinh viên vẫn xem được chi tiết nhưng nút Đăng ký bị khóa.

## Nhóm A · Quản lý hồ sơ sinh viên

| Điều kiện | Cách xử lý |
|---|---|
| 01 · Nhập hồ sơ | Admin nhập giới tính khi tạo tài khoản sinh viên. Hệ thống không suy đoán từ họ tên. |
| 02 · Sửa thông tin | Sinh viên liên hệ Admin khi dữ liệu sai. Sinh viên không tự thay đổi trường này. |
| 03 · Thiếu dữ liệu | Sinh viên chỉ có thể đăng ký đợt chọn Tất cả nếu đáp ứng các điều kiện khác. Với đợt giới hạn, hiển thị hướng dẫn liên hệ Admin để cập nhật hồ sơ. |

## Nhóm B · Cấu hình đợt lao động

| Điều kiện | Cách xử lý |
|---|---|
| 04 · Chọn đối tượng | Admin mô tả nhiệm vụ, chọn mức độ nhẹ, nặng hoặc hỗn hợp và chọn riêng đối tượng tham gia. Chọn việc nặng không tự đặt điều kiện Chỉ nam. |
| 05 · Khóa thay đổi | Khi đợt đã có người đăng ký, Admin không được thay đổi điều kiện giới tính. Máy chủ kiểm tra cả khi có yêu cầu sửa gửi trực tiếp qua API. |

## Nhóm C · Áp dụng khi ghi danh

| Điều kiện | Cách xử lý |
|---|---|
| 06 · Đăng ký theo lớp | Kiểm tra từng thành viên trước khi duyệt. Nếu có người không phù hợp, hệ thống không cho duyệt và báo số người. Admin điều chỉnh đối tượng tham gia hoặc trả lại lớp phó. Không âm thầm loại thành viên. |
| 07 · Suất bổ sung | Người đăng ký vào suất còn trống hoặc vừa được trả vẫn phải đáp ứng điều kiện của đợt, kể cả sau khi mở rộng toàn trường. |
| 08 · Trợ lý AI | Chỉ gợi ý đợt phù hợp. Khi xác nhận đăng ký, máy chủ kiểm tra lại cùng điều kiện như đăng ký cá nhân trên web. |
| 09 · Gán thủ công | Admin phải tuân thủ điều kiện của đợt khi gán mã sinh viên. Hiển thị lý do với từng trường hợp bị chặn. |

**Ví dụ DEMO.** Lớp phó gửi 40 người gồm 25 nam và 15 nữ. Nếu Admin dự kiến chọn Chỉ nam, hệ thống báo 15 người không đáp ứng điều kiện. Admin cần giải quyết chênh lệch trước khi duyệt.

**Phạm vi áp dụng.** Quy trình nhóm thu thập chỉ nhắc đến ưu tiên nam khi khiêng bàn ghế. Chín điều kiện trên là thiết kế DEMO của nhóm. Cần đối chiếu quy định của trường trước khi dùng thật.
