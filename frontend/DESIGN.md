# Lao động sinh viên

Trang chủ công khai giới thiệu tiện ích, hướng dẫn và hỏi đáp. Dữ liệu lao động cá nhân và tác vụ quản trị chỉ hiển thị sau đăng nhập. Sinh viên có thanh điều hướng sáng với mục đang chọn màu xanh đậm. Quản trị viên có thanh điều hướng xanh đậm với mục đang chọn màu xanh nhạt.

## Màu sắc và chữ

| Vai trò | Giá trị |
|---|---|
| Nền | `#f5f8f7` |
| Mặt thẻ | `#ffffff` |
| Chữ chính | `#142e2a` |
| Nút chính và liên kết | `#077659` |
| Điều hướng và mảng xanh đậm | `#0c342f` |
| Nền mục đang chọn | `#c8f5b7` |

Tiêu đề, nội dung và số liệu dùng Inter Variable. Màu xanh, vàng và đỏ đi kèm nhãn văn bản để diễn đạt trạng thái.

## Bố cục và thành phần

- Khung đăng nhập nằm giữa trang chủ. Có thể đóng bằng nút ×, phím Esc hoặc bấm ra ngoài khung. Nút **Đăng ký ngay** chuyển sang biểu mẫu trong cùng hộp thoại. Sau khi gửi, sinh viên thấy trạng thái chờ duyệt. Form dùng nhãn cố định, nút hiện mật khẩu và thông báo lỗi ngay cạnh thao tác.
- Điều hướng đặt bên trái trên máy tính và hiện tất cả mục ở đầu trang trên điện thoại. Mục được chọn có `aria-current`.
- Vòng tiến độ sinh viên thể hiện số buổi đã tích lũy so với mức cần đạt. Vòng tổng quan Admin thể hiện tỷ lệ lượt hoàn thành trong tổng lượt đăng ký. Dashboard dùng chung thẻ số liệu và bố cục hai cột khi đủ chỗ. Màn hình hẹp dùng hai thẻ số liệu mỗi hàng và xếp các khối nội dung theo chiều dọc.
- Các trang nghiệp vụ dùng chung tiêu đề, nút, bộ lọc, kiểu báo lỗi và trạng thái rỗng. Chi tiết đợt đặt lịch và địa điểm cạnh số buổi, số chỗ và thao tác.
- Danh sách sinh viên, lịch sử và điểm danh dùng bảng trên desktop và trình bày từng dòng thành thẻ trên điện thoại. Bảng thống kê token cuộn ngang trong vùng riêng.
- Trợ lý AI dùng chiều rộng vùng nội dung và đặt các nút gợi ý ngay trên ô nhập. Hội thoại dài cuộn trong vùng tin nhắn. Cửa sổ rất thấp dùng thanh cuộn của trang.

Nguồn thiết kế tham khảo là project **Prototype quản lý lao động** trong OpenDesign. Project **Lao động sinh viên - Thiết kế frontend** chứa ảnh chụp lần thiết kế trước. Logo và minh họa tiện ích là SVG tại `src/components/campus-brand.tsx` và `src/components/service-art.tsx`. Ảnh trang chủ dùng `public/campus-volunteers.webp`, tạo bằng ImageGen từ mô tả sinh viên Việt Nam cùng trồng cây trong khuôn viên.
