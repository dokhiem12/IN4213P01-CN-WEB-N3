# 7. Đợt lao động và giao diện di động

**Trạng thái · Đã triển khai (DEMO).** Quy tắc hiện hành nằm ở [đặc tả nghiệp vụ](../DAC_TA_NGHIEP_VU_MO_RONG.md). Các chỗ ghi “hiện tại”, “đề xuất” bên dưới là bối cảnh lúc lập kế hoạch.

**Mục tiêu.** Cán bộ chuẩn bị nhanh đợt mới. Sinh viên dễ tìm đúng đợt còn nhận đăng ký và hoàn thành thao tác trên điện thoại.

## 7.1. Nhân bản đợt lao động cũ

Admin chọn **Nhân bản** ở danh sách hoặc trang chi tiết của bất kỳ đợt nào, kể cả đợt đã hoàn tất hoặc đã hủy. Hệ thống mở form tạo đợt, cho phép chỉnh sửa và chỉ ghi dữ liệu khi cán bộ bấm **Lưu**.

| Cách xử lý | Dữ liệu |
|---|---|
| Điền sẵn | Tên, mô tả, địa điểm, sức chứa, số buổi, loại công việc, mức độ công việc, hình thức đăng ký, tiêu chí hoàn thành, khoa, lớp và giới tính được tham gia, vị trí GPS và bán kính điểm danh |
| Để trống | Giờ bắt đầu, giờ kết thúc và hạn đăng ký. Cán bộ chọn lịch mới, hạn đăng ký vẫn tùy chọn. |
| Không sao chép | Danh sách đăng ký, điểm danh, kết quả, đánh giá, phân khu, người phụ trách, thời tiết, lý do hủy và quyền ưu tiên của lớp |

Mức độ công việc, giới tính, GPS và bán kính điểm danh đã có trên `main` từ ngày 24/12/2026. Cập nhật nhánh làm việc theo `main` trước khi triển khai.

**Nghiệm thu.** Thoát form không tạo đợt. Khi lưu phải kiểm tra như tạo mới, gồm cả khung giờ hạn chế chiều thứ Bảy. Đợt mới là bản nháp, có 0 đăng ký, độc lập với đợt cũ. Student không thể nhân bản.

## 7.2. Ưu tiên đợt đang mở trên danh sách

Danh sách hiện đã xếp đợt sắp diễn ra trước đợt đã qua. Phần cần bổ sung là đưa các đợt còn nhận đăng ký lên trên đợt đã đầy, hết hạn hoặc đã đóng trong danh sách mặc định của sinh viên. Trong nhóm này, ưu tiên đợt bắt đầu sớm. Vẫn cho phép tra cứu đợt đã kết thúc bằng bộ lọc. Thực hiện sắp xếp trước khi phân trang.

**Nghiệm thu.** Dùng dữ liệu có nhiều trang, gồm đợt còn chỗ, đã đầy, hết hạn, đã đóng và đã hoàn tất. Đợt còn nhận đăng ký xuất hiện trước. Bộ lọc, tìm kiếm và kiểm tra điều kiện đăng ký vẫn hoạt động.

## 7.3. Tối ưu menu trên điện thoại

Thay menu nhiều hàng bằng nút **ba gạch** ở góc trên bên trái. Khi bấm, menu trượt ra từ bên trái và hiện đủ các mục theo từng vai trò, làm nổi bật trang đang xem. Menu đóng lại khi người dùng chọn một mục, bấm ra ngoài, bấm nút đóng hoặc phím Esc. Chuông thông báo luôn hiện ở thanh trên cùng. Giao diện máy tính giữ nguyên.

**Nghiệm thu.** Thử trên màn hình điện thoại với cả hai vai trò. Mọi trang được cấp quyền vẫn truy cập được từ menu ba gạch, gồm mục đăng ký theo lớp của lớp phó. Menu đang mở thì trang phía sau không cuộn, và mở đóng được bằng bàn phím. Sinh viên tìm đợt và bấm đăng ký mà không phải cuộn ngang. Kiểm tra cả khi mở bàn phím và hộp thoại xác nhận.

## 7.4. Làm mới dữ liệu DEMO

Chuẩn bị dữ liệu có thể tạo lại qua seed, với lịch tính theo ngày chạy và giờ Việt Nam. Có đợt đang mở còn chỗ, đợt đầy, đợt đã kết thúc và ít nhất một sinh viên DEMO đủ điều kiện đăng ký đợt còn chỗ. Không sửa lịch sử hoặc ghi đè dữ liệu đang có.

**Nghiệm thu.** Trên môi trường DEMO, chạy seed hai lần không tạo bản ghi trùng. Dùng tài khoản sinh viên thử đăng ký thành công, kiểm tra số chỗ và lịch sử. Sau khi tải lại trang, kết quả vẫn còn.

## Phối hợp triển khai

- Ưu tiên chuẩn bị dữ liệu DEMO ở mục 7.4 để thử sắp xếp danh sách và đăng ký trên điện thoại. Phối hợp với nhóm [tài khoản và truy cập](05-tai-khoan-va-truy-cap.md) để thử đăng nhập, đăng ký và tải lại trang trên cùng mạng.
- Dùng chung [danh mục khoa, lớp của phần 6](06-ho-so-sinh-vien-va-giay-xac-nhan.md) khi nhân bản đợt.
