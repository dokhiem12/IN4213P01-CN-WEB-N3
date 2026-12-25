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

- Khung đăng nhập nằm giữa trang chủ. Có thể đóng bằng nút ×, phím Esc hoặc bấm ra ngoài khung. Nút **Quên mật khẩu?** cho sinh viên gửi yêu cầu hoặc dùng mã do cán bộ cấp để đặt mật khẩu mới. Tài khoản do trường cấp.
- Điều hướng đặt bên trái trên máy tính và hiện tất cả mục ở đầu trang trên điện thoại. Mục được chọn có `aria-current`.
- Vòng tiến độ sinh viên thể hiện số buổi đã tích lũy so với mức cần đạt. Vòng tổng quan Admin thể hiện tỷ lệ lượt hoàn thành trong tổng lượt đăng ký. Dashboard dùng chung thẻ số liệu và bố cục hai cột khi đủ chỗ. Màn hình hẹp dùng hai thẻ số liệu mỗi hàng và xếp các khối nội dung theo chiều dọc.
- Các trang nghiệp vụ dùng chung tiêu đề, nút, bộ lọc, kiểu báo lỗi và trạng thái rỗng. Chi tiết đợt đặt lịch và địa điểm cạnh số buổi, số chỗ và thao tác.
- Trang **Đợt lao động** của sinh viên mặc định mở danh sách. Chế độ **Lịch tuần** dùng chung bộ lọc và hiển thị 7 ngày kể từ hôm nay theo giờ Việt Nam. Đợt bắt đầu trước 12 giờ nằm ở hàng Sáng, các đợt còn lại nằm ở hàng Chiều. Đây là cách nhóm thẻ để hiển thị. Máy chủ xét trùng lịch theo giờ bắt đầu và kết thúc thực tế.
- Mỗi ô hiện tối đa hai thẻ theo giờ bắt đầu. Nút **+N đợt khác** mở bảng bên phải liệt kê tất cả đợt trong buổi. Trên màn hình hẹp, chọn ngày để xem hai buổi. Chọn thẻ để xem thông tin, mở chi tiết hoặc xác nhận đăng ký. Thanh tiến độ tách buổi đã công nhận khỏi buổi dự kiến trong 7 ngày đang xem.
- Danh sách sinh viên, lịch sử và điểm danh dùng bảng trên desktop và trình bày từng dòng thành thẻ trên điện thoại. Bảng thống kê token cuộn ngang trong vùng riêng.
- Trợ lý AI dùng chiều rộng vùng nội dung và đặt các nút gợi ý ngay trên ô nhập. Hội thoại dài cuộn trong vùng tin nhắn. Cửa sổ rất thấp dùng thanh cuộn của trang.

Nguồn thiết kế tham khảo là project **Prototype quản lý lao động** trong OpenDesign. Project **Lao động sinh viên - Thiết kế frontend** chứa ảnh chụp lần thiết kế trước. Logo và minh họa tiện ích là SVG tại `src/components/campus-brand.tsx` và `src/components/service-art.tsx`. Ảnh trang chủ dùng `public/campus-volunteers.webp`, tạo bằng ImageGen từ mô tả sinh viên Việt Nam cùng trồng cây trong khuôn viên.

## Nhật ký lao động trên trang Tổng quan sinh viên

Tranh khuôn viên ở đầu trang chỉ dùng để trang trí. Nhật ký hiển thị tối đa sáu đợt có buổi được công nhận gần nhất trên trang lịch sử đầu tiên. Mỗi đợt nằm trên một dòng với ảnh nhỏ bên trái, tên và ngày ở giữa, số buổi bên phải. Bấm vào dòng để xem chi tiết. Tổng số buổi lấy từ API tổng quan. Các dòng tổng hợp không gắn với một đợt cụ thể vẫn dùng SVG trong `src/components/garden.tsx`. Trên màn hình hẹp, tiến độ và lịch sắp tới hiện trước nhật ký.

`src/components/activity-cover.tsx` dò từ khóa trong tên đợt, sau đó trong địa điểm nếu tên chưa có từ khóa phù hợp. Hệ thống bỏ dấu tiếng Việt, chuẩn hóa dấu câu và ưu tiên quy tắc khớp đầu tiên. Có thể thêm từ khóa vào `topics` để dùng lại tranh hiện có. Nếu không khớp, nhật ký dùng tranh khuôn viên. Việc chọn tranh diễn ra tại trình duyệt.

`public/activity-journal.webp` chứa chín tranh do ImageGen tích hợp tạo. `src/app/garden.css` chọn ô tương ứng theo `data-topic`. Prompt gốc tạo bộ tranh được ghi dưới đây.

> Create a wide 2.5:1 aspect ratio contact sheet of EXACTLY NINE separate illustrated panoramic banners, precisely tiled in a 3 column by 3 row grid with nine EQUAL rectangular cells. Straight cuts at 1/3 and 2/3 width and height. No gutters or margins, no borders, no corner rounding, no writing, no letters, no people. Each panel is an edge-to-edge, self-contained scene for a Vietnamese campus volunteer activity card. High quality whimsical editorial landscape art, clean shapely layered gouache forms, subtle grain, soft warm sunlight and shadows, jade teal and mint greens with orange terracotta and golden accents. Rich differences in composition and color between cells. Each cell must be clear at thumbnail size, very readable iconic objects occupying its center, no objects crossing the seams. Top row left to right: (1) general cleaning, a large turquoise mop bucket filled with fluffy white suds, yellow rubber gloves and an orange spray bottle on a sunny tiled floor, soft mint background. (2) outdoor campus courtyard swept leaves in autumn, straw broom leaning against a big shady tree and a school building in distance, clear blue sky. (3) gardening with a big golden watering can, lush green flowering plants, trowel and terracotta pots in a sunny garden. Middle row left to right: (4) unmistakable warm cozy library with tall wooden bookshelves, large open book on desk and green reading lamp. (5) sunny communal student lounge with turquoise sofa, orange cushions, low table and green houseplants. (6) airy university lecture classroom, several rows of wooden desks and chairs facing blank green chalkboard, sunlight through windows. Bottom row left to right: (7) university event auditorium, bright stage spotlights, red theatre curtains, lectern with microphone, festive bunting. (8) moving supplies, stacked cardboard boxes and stacks of paper files on a blue hand trolley in a corridor. (9) waste collection, three colorful recycling bins and a black garbage bag on a leafy outdoor campus path. Ensure a crisp, strictly aligned 3-by-3 rectangular grid.

Tranh `public/garden-campus.webp` được tạo bằng ImageGen tích hợp và lưu ở định dạng WebP. Prompt gốc dùng để tạo tranh như sau.

> Wide 3:1 panorama, edge-to-edge hand-painted editorial illustration for a Vietnamese university volunteer garden dashboard. A sunny, lush campus with a warm ivory university building with terracotta tiled roofs, clock tower, teal windows and arcades on the right, a winding warm footpath through lawns, a few large leafy shade trees, tiny golden flowers and tropical foliage framing the lower right edge. Distant layered hills and soft creamy clouds, a few tiny swallows. Fresh mint sky, jade, forest green and sunlit lime, warm light, subtle gouache grain, confident elegant shapes, sophisticated travel poster art. Place building centered at 70% width, with ample margin above the tower. Keep left third very light, quiet pale mint sky and misty meadow fading into the scene, for a text overlay added later. No people, lettering, signage, UI, border or watermark.
