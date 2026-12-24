# 3. Đăng ký lao động theo lớp

**Trạng thái · Đã triển khai, có trên `main` từ ngày 23/12/2026 (PR #6).** Quy tắc hiện hành nằm ở mục 4.2 của [đặc tả nghiệp vụ](../DAC_TA_NGHIEP_VU_MO_RONG.md). Admin vẫn có thể dán danh sách mã sinh viên để gán vào đợt. Ngoài ra, lớp phó tự lập danh sách và gửi đề nghị tạo đợt.

> Lớp phó hỏi ý kiến trước. Khi Admin duyệt đúng lịch và công việc đã thống nhất, sinh viên hợp lệ được ghi danh và nhận thông báo. **Không cần xác nhận lần hai.** Ai không thể tham gia được tự hủy đúng hạn.

## Từ danh sách lớp đến đợt chính thức

1. **Admin cấp quyền lớp phó** trên tài khoản sinh viên hiện có. Lớp phó được chọn **Đăng ký cá nhân** như sinh viên khác hoặc **Đăng ký theo lớp**.
2. **Lớp phó** chọn những bạn đã đồng ý trong lớp mình, có thể chọn chính mình. Nhập ngày, buổi, công việc mong muốn và ghi chú. Lưu nháp hoặc gửi Admin. Gửi yêu cầu chưa giữ suất.
3. **Admin** xem danh sách và chọn một trong ba cách xử lý bên dưới. Mỗi yêu cầu chỉ được tạo một đợt. Ghi lại lịch sử xử lý.

| Quyết định | Kết quả |
|---|---|
| Duyệt và tạo đợt | Admin chốt lịch, địa điểm, công việc, sức chứa và số buổi. Hệ thống kiểm tra lại lớp, mã trùng, trùng lịch, điều kiện và sức chứa. Ghi danh người hợp lệ và báo lý do với từng trường hợp còn lại. |
| Yêu cầu chỉnh sửa | Nếu lịch hoặc công việc thay đổi đáng kể, số chỗ không đủ hoặc danh sách chưa phù hợp với giới hạn giới tính, Admin nêu lý do và trả lại lớp phó để thống nhất lại. Admin có thể sửa điều kiện trước khi ghi danh. Không tự loại thành viên. |
| Từ chối | Admin ghi lý do, lớp phó nhận phản hồi. Không tạo đợt. |

## Hủy đăng ký, trả suất và thông báo

- **Sinh viên** nhận lịch, địa điểm, nhiệm vụ, số buổi và hạn hủy. Thông báo có **Xem chi tiết** và **Hủy đăng ký**. Còn đúng 24 giờ vẫn được tự hủy. Còn 23 giờ 59 phút thì đã quá hạn.
- **Lớp phó** không được hủy hộ hay tự sửa danh sách đã duyệt. Khi thành viên hủy, lớp phó và Admin nhận cập nhật. Lớp phó chỉ xem trạng thái của lớp mình và tổng số người ngoài lớp.
- **Admin** có thể tắt bổ sung hoặc chọn cùng lớp, cùng khoa, toàn trường, hoặc ưu tiên cùng lớp rồi mở toàn trường. Suất dư và suất trả lại dùng chung sức chứa. Chỉ nhận người đủ điều kiện khi đợt còn mở, còn hạn và còn chỗ. Mở toàn trường vẫn giữ điều kiện giới tính của đợt.

## Ví dụ DEMO với đợt 40 suất

| Diễn biến | Trong lớp | Ngoài lớp | Còn chỗ |
|---|---|---|---|
| Ghi danh 35 bạn hợp lệ | 35 | 0 | 5 |
| Ba bạn tự hủy đúng hạn | 32 | 0 | 8 |
| Sáu bạn ngoài lớp đăng ký sau ưu tiên | 32 | 6 | 2 |

**Mốc DEMO để nhóm duyệt** gồm gửi yêu cầu trước 72 giờ, duyệt trước ít nhất 48 giờ và ưu tiên lớp trong 12 giờ đầu. Mốc tự hủy 24 giờ đã có trong đặc tả. Sau hạn tự hủy, người đăng ký bổ sung phải được cảnh báo nếu vẫn còn thời gian đăng ký.
