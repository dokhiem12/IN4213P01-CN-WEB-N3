# 8. Nhắc lịch, nhật ký thao tác và phiếu điều chỉnh

**Mục tiêu.** Sinh viên ít quên buổi lao động. Cán bộ tra lại được ai đã làm gì và sửa được sai sót sau khi đợt đã hoàn tất.

**Trạng thái · Đã triển khai bản DEMO, các thông số chờ nhóm duyệt.** Mọi ví dụ và thông số dưới đây là DEMO. Phiếu điều chỉnh đang nằm trong mục 10 (hướng mở rộng) của [đặc tả nghiệp vụ](../DAC_TA_NGHIEP_VU_MO_RONG.md), cần cả nhóm duyệt trước khi làm.

## 8.1. Nhắc trước giờ lao động

Hiện hệ thống có chuông thông báo nhưng chưa tự nhắc khi gần tới buổi lao động, nên sinh viên có thể quên và bị ghi vắng.

1. Máy chủ tự kiểm tra định kỳ các đợt sắp diễn ra.
2. Trước giờ bắt đầu **48 giờ** (2 ngày, DEMO), gửi thông báo trên chuông cho từng sinh viên đang có đăng ký còn hiệu lực.
3. Thông báo ghi tên đợt, ngày giờ, địa điểm và nút **Xem chi tiết**.

| Tình huống | Cách xử lý |
|---|---|
| Sinh viên đã hủy hoặc bị loại, đợt đã hủy | Không nhắc |
| Đăng ký khi còn dưới 48 giờ | Không gửi thêm lời nhắc, vì sinh viên vừa xem lịch lúc đăng ký |
| Máy chủ khởi động lại hoặc chạy kiểm tra nhiều lần | Mỗi đăng ký chỉ được nhắc một lần |
| Máy chủ tắt đúng lúc cần nhắc | Nhắc ngay khi chạy lại nếu đợt chưa bắt đầu |

Hạn tự hủy là 24 giờ trước giờ bắt đầu. Nhắc trước 48 giờ để sinh viên còn một ngày trả suất nếu không đi được. Chỉ nhắc trên web. Email và SMS nằm ngoài phần này.

**Nghiệm thu.** Dùng đồng hồ kiểm thử, đưa thời gian qua mốc nhắc thì đúng những người còn đăng ký nhận một thông báo. Chạy kiểm tra hai lần không tạo thông báo trùng. Người đã hủy không nhận được.

## 8.2. Nhật ký thao tác quản trị

Trang **Nhật ký** chỉ dành cho Admin, cho biết ai đã làm gì, lúc nào và với đối tượng nào.

| Nhóm thao tác | Ví dụ cần ghi |
|---|---|
| Đợt lao động | Tạo, sửa, mở, đóng, hoàn tất, hủy |
| Đăng ký | Gán danh sách, loại, khôi phục, duyệt hoặc từ chối yêu cầu theo lớp |
| Khu vực | Chia khu vực, chọn hoặc bỏ trưởng khu vực (ghi trong nhóm Đăng ký) |
| Kết quả | Điểm danh, công nhận buổi, ghi nhận và hoàn tác mưa, phiếu điều chỉnh |
| Sinh viên | Tạo, sửa hồ sơ, nhập Excel, cấp quyền lớp phó, giảm lao động, cấp mã khôi phục |
| Giấy xác nhận | Cấp, thu hồi, ghi nhận đã nhận |

Mỗi dòng gồm thời điểm, người thực hiện, thao tác, đối tượng và lý do nếu có. Trang có bộ lọc theo người, loại thao tác, khoảng ngày và có phân trang.

- Ghi nhật ký **trong cùng giao dịch** với thao tác. Thao tác thất bại thì không có dòng nhật ký.
- Yêu cầu không làm thay đổi gì (duyệt lại phiếu đã duyệt, công nhận lại buổi đã công nhận, gán danh sách mà không ai được gán, lưu lại đúng khu vực cũ) không tạo dòng mới.
- Không ai sửa hoặc xóa được nhật ký trên giao diện, kể cả Admin.
- Không ghi mật khẩu, mã khôi phục, token hoặc nội dung trò chuyện với trợ lý AI.
- Mỗi cán bộ cần dùng **tài khoản riêng**. Dùng chung một tài khoản thì nhật ký không cho biết ai đã làm.
- Nhật ký bắt đầu từ lúc triển khai, không tự tạo lại dữ liệu cho các thao tác cũ.

**Nghiệm thu.** Hai tài khoản Admin thực hiện hai thao tác khác nhau, nhật ký ghi đúng từng người. Thao tác bị từ chối không xuất hiện. Student không mở được trang và không gọi được API.

## 8.3. Phiếu điều chỉnh sau khi chốt đợt

Khi cán bộ bấm **Hoàn tất đợt**, điểm danh và số buổi bị khóa. Nếu phát hiện ghi nhầm sau đó, hệ thống hiện không có cách sửa.

> **Ví dụ DEMO.** An có đi lao động nhưng bị ghi nhầm là Vắng. Hôm sau An báo lại, cán bộ biết sai nhưng đợt đã khóa nên An mất 1 buổi.

### Quy trình

1. **Cán bộ A** mở đợt đã hoàn tất, chọn sinh viên và bấm **Lập phiếu điều chỉnh**.
2. Nhập kết quả đúng, số buổi đúng và lý do bắt buộc. Ví dụ: Vắng thành Có mặt, từ 0 thành 1 buổi, lý do ghi nhầm.
Số buổi được phép lẻ, tối đa hai chữ số thập phân (ví dụ 0,5). Khi có phiếu mới, các Admin còn lại nhận thông báo trên chuông.
3. **Cán bộ B** xem phiếu rồi **Duyệt** hoặc **Từ chối** kèm lý do.
4. Khi duyệt, hệ thống cập nhật tổng buổi và gửi thông báo cho sinh viên.

| Trạng thái phiếu | Ý nghĩa |
|---|---|
| **Chờ duyệt** | Số buổi chưa thay đổi. Người lập có thể hủy phiếu |
| **Đã duyệt** | Số buổi đã cập nhật, phiếu không sửa được nữa |
| **Từ chối** | Số buổi giữ nguyên, có lý do |
| **Đã hủy** | Người lập rút phiếu trước khi được duyệt |

### Quy tắc

- A và B là **hai tài khoản Admin khác nhau**. Không cần thêm vai trò mới, nhưng máy chủ phải chặn người lập tự duyệt phiếu của mình. Dữ liệu DEMO hiện chỉ có một tài khoản Admin nên cần seed thêm tài khoản thứ hai.
- **Không sửa đè kết quả cũ.** Khi duyệt, thêm một khoản cộng hoặc trừ vào sổ ghi nhận buổi, gắn với phiếu. Kết quả ban đầu vẫn xem lại được.
- Chỉ áp dụng cho đợt đã hoàn tất. Đợt chưa hoàn tất thì sửa theo cách thông thường.
- Số buổi sau điều chỉnh từ 0 đến mức công nhận của đợt.
- Mỗi kết quả chỉ có một phiếu chờ duyệt tại một thời điểm. Hai người bấm duyệt cùng lúc chỉ được ghi nhận một lần.
- Nếu trừ buổi làm sinh viên không còn đủ mốc trong khi giấy xác nhận còn hiệu lực, cán bộ phải thu hồi giấy trước khi duyệt. Giấy sinh viên **đã nhận** hiện không thu hồi được trên hệ thống, nhóm cần quyết định cách xử lý trường hợp này.

**Nghiệm thu.** Lập phiếu thì tổng buổi chưa đổi, duyệt xong mới đổi đúng một lần. Người lập không tự duyệt được, kể cả khi gọi thẳng API. Từ chối thì số buổi giữ nguyên. Sinh viên thấy số buổi mới và lý do điều chỉnh. Kiểm thử duyệt đồng thời bằng PostgreSQL thật.

## Nhóm cần thống nhất

1. Mốc nhắc 48 giờ (đang dùng) có phù hợp không.
2. Phiếu điều chỉnh cần người thứ hai duyệt như trên, hay một cán bộ tự sửa kèm lý do. Đề xuất chọn cách có người duyệt.
3. Thời hạn được lập phiếu sau khi đợt hoàn tất, ví dụ 30 ngày.
4. Cách xử lý khi phải trừ buổi mà sinh viên đã nhận giấy xác nhận.

## Phối hợp triển khai

- Làm **8.2 trước 8.3**, vì phiếu điều chỉnh cần nhật ký ghi lại người lập và người duyệt.
- Mục 8.1 độc lập, có thể làm song song.
- Mục 8.2 cần ghi cả thao tác [nhập Excel, cấp giấy](06-ho-so-sinh-vien-va-giay-xac-nhan.md) và [nhân bản đợt](07-dot-lao-dong-va-giao-dien-di-dong.md), nên thống nhất cách ghi trước khi các nhóm đó hoàn thiện.
