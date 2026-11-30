# Lao động sinh viên

Giao diện cổng trường với điều hướng xanh đậm, vùng nội dung sáng và ảnh hoạt động sinh viên ở trang đăng nhập và tổng quan Sinh viên. Không gian Sinh viên ưu tiên lịch, giờ công nhận và tìm đợt lao động. Không gian Quản trị viên ưu tiên số liệu, đợt gần đây và thao tác quản lý.

## Màu sắc và chữ

| Vai trò | Giá trị |
|---|---|
| Nền | `#f3f6f3` |
| Mặt thẻ | `#ffffff` |
| Chữ chính | `#172e26` |
| Nút chính và liên kết | `#186548` |
| Điều hướng và mảng xanh đậm | `#102d26` |
| Nền mục đang chọn | `#bceac6` |

Tiêu đề, nội dung và số liệu dùng Inter Variable. Màu xanh, vàng và đỏ đi kèm nhãn văn bản để diễn đạt trạng thái.

## Bố cục và thành phần

- Đăng nhập có hai cột trên máy tính và một cột trên điện thoại. Form dùng nhãn cố định, nút hiện mật khẩu và thông báo lỗi ngay cạnh thao tác.
- Điều hướng đặt bên trái trên máy tính và hiện tất cả mục ở đầu trang trên điện thoại. Mục được chọn có `aria-current`.
- Dashboard dùng chung thẻ số liệu và bố cục hai cột khi đủ chỗ. Màn hình hẹp dùng hai thẻ số liệu mỗi hàng và xếp các khối nội dung theo chiều dọc.
- Các trang nghiệp vụ dùng chung tiêu đề, nút, bộ lọc, kiểu báo lỗi và trạng thái rỗng. Chi tiết đợt đặt lịch và địa điểm cạnh số giờ, số chỗ và thao tác.
- Danh sách sinh viên, lịch sử và điểm danh dùng bảng trên desktop và trình bày từng dòng thành thẻ trên điện thoại. Bảng thống kê token cuộn ngang trong vùng riêng.
- Trợ lý AI dùng chiều rộng vùng nội dung và đặt các nút gợi ý ngay trên ô nhập. Hội thoại dài cuộn trong vùng tin nhắn. Cửa sổ rất thấp dùng thanh cuộn của trang.

Nguồn thiết kế tham khảo là project **Prototype quản lý lao động** trong OpenDesign. Project **Lao động sinh viên - Thiết kế frontend** chứa ảnh chụp lần thiết kế trước. Ảnh trang đăng nhập và tổng quan Sinh viên dùng `public/campus-volunteers.webp`, tạo bằng ImageGen từ mô tả sinh viên Việt Nam cùng trồng cây trong khuôn viên.
