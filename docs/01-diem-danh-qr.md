# 1. Điểm danh bằng mã QR

**Trạng thái · Đề xuất mở rộng.** Hiện cán bộ ghi nhận check-in, check-out và nghiệm thu trên hệ thống. Nhóm đang cân nhắc dùng mã QR để rút ngắn thời gian điểm danh đầu buổi khi có nhiều sinh viên.

> **Kết quả của một lượt quét hợp lệ** là ghi nhận sinh viên đã đến và thời điểm check-in. Cán bộ vẫn nghiệm thu công việc và công nhận kết quả sau khi kết thúc đợt.

## Cách sử dụng tại điểm tập trung

1. **Cán bộ** mở chi tiết đợt đang diễn ra, chọn **Điểm danh bằng QR** và hiển thị mã có thời hạn cho sinh viên tại điểm tập trung.
2. **Sinh viên** đăng nhập bằng tài khoản của mình trên trình duyệt điện thoại, mở đợt đã đăng ký, chọn **Quét mã** và cho phép sử dụng camera.
3. **Hệ thống** kiểm tra đúng đợt, lượt điểm danh còn mở, mã còn hiệu lực và đăng ký của sinh viên còn giá trị. Nếu hợp lệ, hệ thống ghi thời điểm check-in theo giờ máy chủ.
4. **Sinh viên** xem tên đợt và giờ đã ghi nhận. **Cán bộ** kiểm tra danh sách đã đến, đến muộn và chưa điểm danh, sau đó đóng lượt quét.
5. Cán bộ phân khu vực, nghiệm thu, ghi nhận check-out và xét kết quả theo quy trình hiện hành.

## Tình huống cần xử lý

| Tình huống | Cách xử lý đề xuất |
|---|---|
| Quét lại sau khi đã điểm danh | Hiển thị giờ đã ghi nhận, giữ nguyên lượt check-in đầu tiên. |
| Mã đã hết hạn hoặc lượt quét đã đóng | Báo lý do. Đề nghị quét mã hiện tại nếu lượt vẫn mở hoặc liên hệ cán bộ tại điểm tập trung. |
| Quét nhầm đợt, chưa đăng ký hoặc đã hủy | Từ chối ghi nhận. Quét mã không tạo đăng ký mới. |
| Không có camera, hết pin hoặc mất mạng | Cán bộ đối chiếu sinh viên có mặt và dùng chức năng điểm danh trực tiếp. |
| Sinh viên đến muộn | Áp dụng cùng quy tắc với điểm danh trực tiếp. Theo mốc DEMO hiện tại, đến sau giờ bắt đầu quá 15 phút được đánh dấu muộn. |

## Ví dụ DEMO

Đợt bắt đầu lúc 07:00. Sinh viên quét thành công lúc 07:10 và quét lại lúc 07:18. Danh sách vẫn ghi 07:10. Một sinh viên khác quét lần đầu lúc 07:18 được ghi nhận đến muộn. Cả hai chưa được cộng buổi tại bước này.

**Nhóm cần chốt** thời hạn và tần suất đổi mã, cách xử lý ảnh chụp mã gửi cho người vắng mặt, cùng cách cán bộ đối chiếu người có mặt. Mã có thời hạn vẫn có thể bị chia sẻ khi còn hiệu lực.
