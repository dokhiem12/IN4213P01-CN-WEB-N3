# 1. Điểm danh bằng mã QR

**Trạng thái · Đã triển khai (DEMO).** Quy tắc hiện hành nằm ở mục 5.4 của [đặc tả nghiệp vụ](../DAC_TA_NGHIEP_VU_MO_RONG.md). Mã QR rút ngắn thời gian điểm danh khi có nhiều sinh viên; cán bộ vẫn điểm danh trực tiếp được như trước.

> **Kết quả của một lượt quét hợp lệ** là ghi nhận thời điểm sinh viên vào hoặc ra. Cán bộ vẫn nghiệm thu công việc và công nhận kết quả sau khi kết thúc đợt.

## Cách sử dụng tại điểm tập trung

1. **Cán bộ** mở **Điểm danh & kết quả** của đợt đã bắt đầu, bấm **Mở QR điểm danh**, chọn lượt vào hoặc lượt ra và chiếu mã cho sinh viên. Mã tự đổi mỗi 30 giây.
2. **Sinh viên** đăng nhập bằng tài khoản của mình trên trình duyệt điện thoại, bấm **Quét QR điểm danh** ở **Tổng quan** hoặc **Lao động của tôi** và cho phép sử dụng camera. Không có camera thì nhập mã thủ công.
3. **Hệ thống** kiểm tra mã còn hiệu lực, đợt chưa hoàn tất hoặc bị hủy và đăng ký của sinh viên còn giá trị. Nếu hợp lệ, hệ thống ghi thời điểm vào hoặc ra theo giờ máy chủ.
4. **Sinh viên** xem tên đợt và giờ đã ghi nhận. **Cán bộ** kiểm tra danh sách đã đến, đến muộn và chưa điểm danh, sau đó đóng cửa sổ mã QR. Mã cuối cùng hết hạn sau tối đa một phút.
5. Cán bộ phân khu vực, nghiệm thu và xét kết quả theo quy trình hiện hành. Check-out có thể ghi khi nghiệm thu hoặc bằng mã QR lượt ra.

**Vị trí GPS.** Nếu đợt có tọa độ, hệ thống so vị trí điện thoại với bán kính cho phép (mặc định 200 m) và báo đúng vị trí, ngoài phạm vi hoặc không lấy được vị trí. Kết quả chỉ để cảnh báo, không chặn lượt quét.

## Tình huống cần xử lý

| Tình huống | Cách xử lý |
|---|---|
| Quét lại sau khi đã điểm danh | Hiển thị giờ đã ghi nhận, giữ nguyên lượt đầu tiên. |
| Mã đã hết hạn hoặc bị sửa | Báo lý do và đề nghị quét mã mới trên màn hình cán bộ. |
| Quét lượt ra khi chưa có lượt vào | Từ chối và nhắc điểm danh vào trước. |
| Quét nhầm đợt, chưa đăng ký hoặc đã hủy | Từ chối ghi nhận. Quét mã không tạo đăng ký mới. |
| Không có camera, hết pin hoặc mất mạng | Cán bộ đối chiếu sinh viên có mặt và dùng chức năng điểm danh trực tiếp. |
| Sinh viên đến muộn | Áp dụng cùng quy tắc với điểm danh trực tiếp. Theo mốc DEMO hiện tại, đến sau giờ bắt đầu quá 15 phút được đánh dấu muộn. |

## Ví dụ DEMO

Đợt bắt đầu lúc 07:00. Sinh viên quét thành công lúc 07:10 và quét lại lúc 07:18. Danh sách vẫn ghi 07:10. Một sinh viên khác quét lần đầu lúc 07:18 được ghi nhận đến muộn. Cả hai chưa được cộng buổi tại bước này.

**Giới hạn.** Mã vừa đổi còn được nhận thêm một chu kỳ 30 giây, nên ảnh chụp vẫn có thể dùng được trong tối đa một phút. Cán bộ cần đối chiếu người có mặt tại chỗ. Các mốc 30 giây và 200 m là DEMO, chờ nhóm duyệt.
