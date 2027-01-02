# 6. Hồ sơ sinh viên và giấy xác nhận

**Trạng thái · Đã triển khai (DEMO).** Quy tắc hiện hành nằm ở [đặc tả nghiệp vụ](../DAC_TA_NGHIEP_VU_MO_RONG.md). Các chỗ ghi “hiện tại”, “đề xuất” bên dưới là bối cảnh lúc lập kế hoạch.

**Mục tiêu.** Cán bộ quản lý khoa, lớp nhất quán, tạo tài khoản theo danh sách và in giấy xác nhận từ dữ liệu đã được công nhận.

## 6.1. Chọn khoa và lớp từ danh mục

Thay ô gõ tự do bằng danh sách có thể tìm kiếm khi tạo hoặc sửa hồ sơ, nhập Excel và thiết lập đối tượng tham gia đợt. Khi cán bộ chọn khoa, hệ thống chỉ hiển thị các lớp thuộc khoa đó. Trước khi chuyển dữ liệu cũ sang danh mục, liệt kê các tên không khớp để cán bộ đối chiếu.

**Nghiệm thu.** Cùng một lớp được nhận diện thống nhất giữa hồ sơ, Excel và đợt lao động. Máy chủ từ chối cặp khoa và lớp không hợp lệ. Hồ sơ cũ vẫn tra cứu được, không tự gộp các lớp chỉ vì tên gần giống nhau.

## 6.2. Nhập danh sách sinh viên từ Excel

Chỉ Admin được dùng chức năng **Sinh viên → Nhập từ Excel**.

1. Tải tệp mẫu `.xlsx` và điền mỗi sinh viên một dòng.
2. Tải lên để kiểm tra và xem trước. Hệ thống chỉ rõ số dòng, trường bị lỗi và nguyên nhân. Bước này chưa ghi dữ liệu.
3. Cán bộ sửa các dòng lỗi trong Excel và tải lại. Chỉ cho xác nhận khi toàn bộ danh sách hợp lệ.
4. Khi xác nhận, máy chủ kiểm tra lại các ràng buộc rồi tạo toàn bộ tài khoản và hồ sơ trong một giao dịch. Nếu có lỗi, hủy toàn bộ lần nhập và giữ nguyên dữ liệu cũ.

| Nhóm dữ liệu | Quy tắc |
|---|---|
| Bắt buộc | Mã sinh viên, họ tên, lớp, khoa |
| Tùy chọn | Ngành học, khóa học, giới tính, email trường, số điện thoại. Email nhập từ Excel chưa được coi là đã xác minh. |
| Tên đăng nhập | Dùng mã sinh viên. Kiểm tra trùng cả mã sinh viên và tên đăng nhập trong tệp và hệ thống. |
| Cần thống nhất | Giới hạn dung lượng, mức đề xuất 500 dòng mỗi tệp, cách cấp mật khẩu ban đầu ngẫu nhiên riêng cho từng người và bàn giao an toàn. |
| Lưu ý kỹ thuật | Máy chủ hiện chỉ nhận tối đa 32 KB mỗi yêu cầu, tệp nhiều dòng dễ vượt mức này. Nới giới hạn riêng cho API nhập tệp, giữ nguyên các API khác. |

**Nghiệm thu.** Nhập tệp 40 sinh viên DEMO hợp lệ, tạo đủ 40 tài khoản đăng nhập được. Nếu có một dòng lỗi hoặc có mã vừa được người khác tạo sau lúc xem trước, không thêm sinh viên nào. Student không thể gọi API nhập tệp.

## 6.3. Hoàn thiện bản xác nhận hoàn thành lao động theo mẫu trường

**Phụ trách — Đăng Khoa.** Điều chỉnh màn hình xem và in giấy hiện có theo mẫu nhóm cung cấp. Giữ quy trình cấp, thu hồi, cấp lại và ghi nhận sinh viên đã nhận giấy theo [mục 7.3 của đặc tả nghiệp vụ](../DAC_TA_NGHIEP_VU_MO_RONG.md).

| Vị trí trên giấy | Nội dung cần thể hiện |
|---|---|
| Đầu trang | Bên trái ghi Phòng Thiết bị và XDCB, Tổ Quản trị và Môi trường. Bên phải là quốc hiệu và tiêu ngữ. |
| Tiêu đề | **BẢN XÁC NHẬN HOÀN THÀNH LAO ĐỘNG**, căn giữa |
| Thông tin sinh viên | Họ tên, lớp, khoa và tổng số sinh viên. Giấy cá nhân ghi 01. Mục “Nam” lấy từ trường giới tính trong hồ sơ. Nếu hồ sơ chưa có giới tính thì để trống, không suy đoán từ họ tên. |
| Kết quả | Dùng số buổi đã công nhận và mốc áp dụng tại thời điểm cấp, kể cả trường hợp được giảm. Không cố định 18 buổi cho mọi sinh viên. |
| Cuối trang | Đồng Tháp, ngày tháng năm cấp giấy, hai vị trí “Đại diện ký tên” và “Người xác nhận”. Để trống chỗ ký, không sao chép chữ ký hoặc con dấu từ ảnh. |

**Nghiệm thu.** Xem trước, in và lưu PDF từ trình duyệt được trên một trang, không cắt mất tên dài hoặc khu vực ký. Giấy có dòng **DEMO – không có giá trị pháp lý**. Dùng dữ liệu giả lập để thử cả sinh viên đủ mức chuẩn và sinh viên được giảm. Giấy đã thu hồi phải thể hiện rõ trạng thái.

## Phối hợp triển khai

- Chốt danh mục khoa, lớp ở mục 6.1 trước khi hoàn thiện kiểm tra Excel và chức năng [nhân bản đợt lao động](07-dot-lao-dong-va-giao-dien-di-dong.md).
- Thống nhất cách xác minh email với nhóm [tài khoản và truy cập](05-tai-khoan-va-truy-cap.md). Giới tính đã có trên `main` từ ngày 24/12/2026, trong khi đặc tả mục 3.1 vẫn ghi hệ thống không lưu giới tính. Cần cập nhật đặc tả cho khớp.
- Khi chạy thử chung, nhập danh sách lớp DEMO và chọn một sinh viên đã đủ buổi để kiểm tra bản in.
