> Bản trao đổi cũ, giữ lại để đối chiếu. Cả ba chức năng đã được triển khai; nội dung hiện hành nằm ở các tài liệu [01](01-diem-danh-qr.md), [02](02-dang-ky-theo-gioi-tinh.md) và [03](03-dang-ky-theo-lop.md).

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

---

# 2. Đăng ký theo giới tính

**Trạng thái · Cần chốt phạm vi.** Mục 3.1 của đặc tả hiện hành có nhắc ưu tiên nam khi khiêng bàn ghế. Hệ thống chưa lưu giới tính sinh viên. Việc khuyến khích nữ làm việc nhẹ và giới hạn đợt theo giới tính là các đề xuất đang xem xét.

> **Điểm cần quyết định** là sinh viên ngoài nhóm được nêu có thể đăng ký hay không. Nếu chỉ khuyến khích, nút đăng ký vẫn hoạt động khi sinh viên đủ các điều kiện khác. Nếu giới hạn bắt buộc, hệ thống phải kiểm tra cả khi ghi danh.

## Admin cấu hình khi tạo đợt

1. Chọn **mức độ công việc** gồm chưa phân loại, nhẹ, nặng hoặc hỗn hợp. Giữ riêng loại công việc đang có như vệ sinh khuôn viên hoặc phục vụ sự kiện.
2. Ghi rõ nhiệm vụ, dụng cụ, quãng đường di chuyển và tiêu chí hoàn thành để sinh viên biết mình sẽ làm gì.
3. Chọn **đối tượng tham gia** theo phương án nhóm duyệt. Mặc định mở cho tất cả sinh viên đáp ứng điều kiện của đợt. Mức độ nặng hoặc nhẹ không tự quyết định giới tính được tham gia.

## So sánh các cách hiển thị

| Cấu hình | Sinh viên nhìn thấy và có thể làm gì? |
|---|---|
| Tất cả | Mọi sinh viên xem chi tiết và có thể đăng ký nếu đủ điều kiện. |
| Khuyến khích nam hoặc nữ | Thẻ ghi rõ nhóm khuyến khích và nhiệm vụ thực tế. Sinh viên khác vẫn có thể đăng ký, không bị giảm ưu tiên giữ suất. |
| Chỉ nam hoặc chỉ nữ | Nếu được phê duyệt, sinh viên ngoài nhóm vẫn xem chi tiết. Thẻ dùng nền xám nhẹ, chữ dễ đọc, biểu tượng khóa, lý do và nút đăng ký bị vô hiệu hóa. |

## Ví dụ DEMO tại hội trường A

- **Bố trí bàn ghế** có 12 suất, cần di chuyển bàn ghế từ kho theo nhóm. Nếu chọn “Khuyến khích nam”, sinh viên nữ vẫn có thể đăng ký. Nếu chọn “Chỉ nam”, thẻ của sinh viên nữ hiển thị “Đợt này chỉ nhận sinh viên nam”.
- **Chuẩn bị tài liệu** có 18 suất, cần chia bộ tài liệu và bố trí bảng tên. Nếu chọn “Khuyến khích nữ”, sinh viên nam vẫn có thể tham gia. Nếu dùng giới hạn “Chỉ nữ”, giao diện xử lý tương tự theo chiều ngược lại.

## Điều kiện trước khi áp dụng giới hạn bắt buộc

Nhóm cần xác minh quy định của trường, nguồn dữ liệu giới tính trong hồ sơ và cách xử lý hồ sơ thiếu hoặc sai thông tin. Không tự suy đoán giới tính từ tên. Nếu áp dụng, máy chủ phải kiểm tra thống nhất ở đăng ký cá nhân, danh sách lớp, gán thủ công, đăng ký bổ sung và đăng ký qua AI.

**Khuyến nghị hiện tại** là mô tả rõ yêu cầu thực tế và dùng chế độ khuyến khích. Chưa có quyết định áp dụng giới hạn bắt buộc. Mức công nhận do cán bộ đặt theo đợt và kết quả thực hiện.

---

# 3. Đăng ký lao động theo lớp

**Trạng thái · Đã thống nhất phương án trong trao đổi, chưa triển khai.** Hiện Admin có thể dán danh sách mã sinh viên để gán vào đợt. Phần mới cho phép lớp phó tự lập danh sách và gửi đề nghị tạo đợt.

> Lớp phó hỏi ý kiến trước. Khi Admin duyệt đúng lịch và công việc đã thống nhất, sinh viên hợp lệ được ghi danh và nhận thông báo. **Không cần xác nhận lần hai.** Ai không thể tham gia được tự hủy đúng hạn.

## Từ danh sách lớp đến đợt chính thức

1. **Admin cấp quyền lớp phó** trên tài khoản sinh viên hiện có. Lớp phó được chọn **Đăng ký cá nhân** như sinh viên khác hoặc **Đăng ký theo lớp**.
2. **Lớp phó** chọn những bạn đã đồng ý trong lớp mình, có thể chọn chính mình. Nhập ngày, buổi, công việc mong muốn và ghi chú. Lưu nháp hoặc gửi Admin. Gửi yêu cầu chưa giữ suất.
3. **Admin** xem danh sách và chọn một trong ba cách xử lý bên dưới. Mỗi yêu cầu chỉ được tạo một đợt. Ghi lại lịch sử xử lý.

| Quyết định | Kết quả |
|---|---|
| Duyệt và tạo đợt | Admin chốt lịch, địa điểm, công việc, sức chứa và số buổi. Hệ thống kiểm tra lại lớp, mã trùng, trùng lịch, điều kiện và sức chứa. Ghi danh người hợp lệ, báo lý do cho các trường hợp còn lại. |
| Yêu cầu chỉnh sửa | Khi lịch vượt khoảng lớp đã đồng ý, nhiệm vụ thay đổi đáng kể hoặc số chỗ không đủ, Admin nêu lý do để lớp phó hỏi lại, sửa và gửi lại. |
| Từ chối | Admin ghi lý do, lớp phó nhận phản hồi. Không tạo đợt. |

## Hủy đăng ký, trả suất và thông báo

- **Sinh viên** nhận lịch, địa điểm, nhiệm vụ, số buổi và hạn hủy. Thông báo có **Xem chi tiết** và **Hủy đăng ký**. Còn đúng 24 giờ vẫn được tự hủy. Còn 23 giờ 59 phút thì đã quá hạn.
- **Lớp phó** không được hủy hộ hay tự sửa danh sách đã duyệt. Khi thành viên hủy, lớp phó và Admin nhận cập nhật. Lớp phó chỉ xem trạng thái của lớp mình và tổng số người ngoài lớp.
- **Admin** có thể tắt bổ sung hoặc chọn cùng lớp, cùng khoa, toàn trường, hoặc ưu tiên cùng lớp rồi mở toàn trường. Suất dư và suất trả lại dùng chung sức chứa. Chỉ nhận người đủ điều kiện khi đợt còn mở, còn hạn và còn chỗ.

## Ví dụ DEMO với đợt 40 suất

| Diễn biến | Trong lớp | Ngoài lớp | Còn chỗ |
|---|---|---|---|
| Ghi danh 35 bạn hợp lệ | 35 | 0 | 5 |
| Ba bạn tự hủy đúng hạn | 32 | 0 | 8 |
| Sáu bạn ngoài lớp đăng ký sau ưu tiên | 32 | 6 | 2 |

**Mốc DEMO để nhóm duyệt** gồm gửi yêu cầu trước 72 giờ, duyệt trước ít nhất 48 giờ và ưu tiên lớp trong 12 giờ đầu. Mốc tự hủy 24 giờ đã có trong đặc tả. Sau hạn tự hủy, người đăng ký bổ sung phải được cảnh báo nếu vẫn còn thời gian đăng ký.
