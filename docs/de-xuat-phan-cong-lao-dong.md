# Đề xuất tạo đợt lao động theo mức độ công việc và nhóm sinh viên được khuyến khích tham gia

**Trạng thái** — Bản đề xuất cũ, giữ lại để đối chiếu. Hệ thống đã có mức độ công việc, và dùng điều kiện giới tính theo [tài liệu 02](02-dang-ky-theo-gioi-tinh.md) thay cho cách “khuyến khích” ở đây. Các câu nói hệ thống chưa lưu giới tính không còn đúng. Các tình huống, số liệu và cách phân công dưới đây là DEMO.

## 1. Mục tiêu và phạm vi

Khi chuẩn bị hội trường, cán bộ cần người di chuyển bàn ghế và người sắp xếp tài liệu. Nếu chỉ ghi “Hỗ trợ sự kiện”, sinh viên khó biết mình sẽ làm gì. Cán bộ cũng khó ước lượng từng nhóm đã đủ người chưa.

Đề xuất cho cán bộ mô tả yêu cầu thể lực ngay khi tạo đợt và chọn nhóm muốn khuyến khích tham gia. Trong kịch bản nhóm đang cân nhắc, việc nặng khuyến khích sinh viên nam, việc nhẹ khuyến khích sinh viên nữ. Sinh viên đọc nhiệm vụ cụ thể rồi chọn việc phù hợp với khả năng của mình.

Theo [mục 3.1 của đặc tả hiện hành](../DAC_TA_NGHIEP_VU_MO_RONG.md), quy trình có nhắc đến ưu tiên nam khi khiêng bàn ghế. Hệ thống hiện chưa lưu giới tính của sinh viên. Việc khuyến khích nữ tham gia công việc nhẹ là ý tưởng mới của nhóm, chưa có căn cứ để coi là quy định của trường.

**Quyết định cần nhóm duyệt** — Khuyến nghị chỉ là thông tin hiển thị. Mọi sinh viên đáp ứng các điều kiện đăng ký hiện hành đều có quyền tham gia. Không dành suất, xếp thứ tự hay từ chối hồ sơ theo giới tính. Nam và nữ cùng dùng quyền `Student`. Cán bộ dùng quyền `Admin`.

## 2. Ví dụ xuyên suốt — Chuẩn bị hội trường A (DEMO)

Cán bộ cần 30 người trong cùng buổi sáng, có chỉ tiêu riêng cho từng phần việc. Cán bộ tạo hai đợt cùng thời gian để tận dụng sức chứa, danh sách và cơ chế chống trùng lịch hiện có.

| Thông tin | Đợt 1 | Đợt 2 |
|---|---|---|
| Tên | Bố trí bàn ghế hội trường A | Chuẩn bị tài liệu hội trường A |
| Loại công việc | Phục vụ sự kiện | Phục vụ sự kiện |
| Mức độ | Nặng | Nhẹ |
| Công việc cụ thể | Di chuyển bàn ghế từ kho đến hội trường theo nhóm, kê theo sơ đồ | Chia tài liệu theo bộ, đặt bảng tên và kiểm tra số lượng |
| Nhóm khuyến khích | Nam | Nữ |
| Thời gian | 07:00–10:00 ngày 15/01/2027 | 07:00–10:00 ngày 15/01/2027 |
| Nơi tập trung | Cửa kho hội trường A | Sảnh hội trường A |
| Sức chứa | 12 sinh viên | 18 sinh viên |
| Mức công nhận | 1 buổi | 1 buổi |
| Tiêu chí hoàn thành | Bàn ghế đúng sơ đồ, cán bộ nghiệm thu | Tài liệu và bảng tên đủ theo danh sách, cán bộ nghiệm thu |

Nếu có 11 người đăng ký bố trí bàn ghế và 18 người đăng ký chuẩn bị tài liệu, đợt thứ nhất còn 1 suất và đợt thứ hai đã đầy. Một sinh viên chỉ có thể giữ suất ở một trong hai đợt do trùng lịch. Số suất tính theo công việc, không chia theo giới tính.

Nếu không cần chỉ tiêu riêng, cán bộ tạo một đợt, chọn mức **Hỗn hợp**, mô tả cả hai phần việc rồi phân khu vực tại điểm tập trung. Trong trường hợp này, đăng ký chỉ bảo đảm một suất trong đợt. Sinh viên chưa được bảo đảm một phần việc cụ thể.

## 3. Cán bộ tạo và quản lý đợt

Tại **Quản trị → Đợt lao động → Tạo đợt**, đặt các thông tin sau ngay dưới trường **Loại công việc**.

| Trường | Cách nhập | Quy tắc đề xuất |
|---|---|---|
| Mức độ công việc | Chọn Không phân loại, Nhẹ, Nặng hoặc Hỗn hợp | Mặc định Không phân loại. Cán bộ chọn theo nhiệm vụ thực tế |
| Yêu cầu công việc | Văn bản tối đa 500 ký tự | Bắt buộc khi đã phân loại. Mô tả thao tác, dụng cụ, quãng đường hoặc thời gian đứng nếu có. Với đợt hỗn hợp cần nêu cả hai nhóm việc |
| Nhóm khuyến khích | Chọn Tất cả, Nam hoặc Nữ | Mặc định Tất cả. Chỉ cho chọn riêng Nam hoặc Nữ khi mức độ là Nặng hoặc Nhẹ. Cán bộ chủ động chọn, hệ thống không tự suy ra từ mức độ |

### Luồng thao tác

1. Cán bộ nhập lịch, địa điểm, sức chứa, số buổi công nhận, cách nhận danh sách và điều kiện khoa, lớp như hiện tại.
2. Cán bộ chọn mức độ, mô tả yêu cầu và chọn nhóm khuyến khích nếu cần. Giao diện giải thích rằng khuyến nghị không giới hạn người đăng ký.
3. Khi đổi sang Hỗn hợp hoặc Không phân loại, giao diện đưa nhóm khuyến khích về Tất cả và thông báo thay đổi. Máy chủ từ chối tổ hợp không hợp lệ nếu nhận qua API.
4. Cán bộ xem trước nội dung sinh viên sẽ thấy, lưu nháp và mở đăng ký theo quy trình hiện có.
5. Danh sách quản trị hiển thị mức độ, số người đã đăng ký và số chỗ còn lại. Cán bộ dùng danh sách từng đợt để chuẩn bị dụng cụ và bố trí khu vực.

**Chỉnh sửa sau công bố.** Cho sửa ba trường mới khi đợt còn được phép sửa và chưa từng có đăng ký. Sau lượt đăng ký đầu tiên, kể cả khi lượt đó đã hủy, khóa cả ba trường. Khi công việc thực tế thay đổi từ nhẹ sang nặng, cán bộ không được âm thầm thay đổi nhiệm vụ đã công bố. Nếu cần thay thế cả đợt, áp dụng quy trình hủy có lý do trước giờ bắt đầu và tạo đợt mới theo mục 3.2 và 4.4.

## 4. Sinh viên tìm và đăng ký

Trong **Đợt lao động**, sinh viên có thể lọc theo mức độ. Mỗi thẻ hiển thị tên công việc, mức độ, thời gian, số chỗ còn lại và số buổi công nhận. Phần chi tiết đặt yêu cầu công việc trước nút đăng ký.

> **Bố trí bàn ghế hội trường A (DEMO)**  
> Công việc nặng · Còn 1/12 suất · Công nhận 1 buổi  
> Di chuyển bàn ghế từ kho đến hội trường theo nhóm, kê theo sơ đồ.  
> Khuyến khích sinh viên nam tham gia. Sinh viên khác vẫn có thể đăng ký nếu thấy công việc phù hợp.

- Sinh viên nữ muốn tham gia bố trí bàn ghế vẫn đăng ký được nếu còn suất và đủ điều kiện. Sinh viên nam muốn chuẩn bị tài liệu cũng được xử lý tương tự.
- Nếu sinh viên đã đăng ký một đợt cùng giờ, hệ thống trả lý do trùng lịch. Nếu đã hết suất, hệ thống báo hết chỗ. Khuyến nghị không thay đổi kết quả kiểm tra.
- Trước khi xác nhận, hiển thị lại nhiệm vụ, thời gian, địa điểm, mức công nhận và cảnh báo hạn tự hủy hiện hành. Không yêu cầu khai giới tính, tình trạng sức khỏe hay lý do chọn việc.
- Sau khi đăng ký, mục **Lao động của tôi** hiển thị lại yêu cầu công việc để sinh viên chuẩn bị.

## 5. Gán danh sách, phân công và công nhận

| Tình huống | Cách xử lý |
|---|---|
| Cán bộ gán danh sách lớp | Hiển thị yêu cầu công việc trước khi gán. Kiểm tra từng mã theo mục 4.2. Không yêu cầu dữ liệu giới tính trong danh sách |
| Sinh viên đến điểm tập trung | Cán bộ điểm danh, trao đổi về khả năng thực hiện và giao khu vực qua chức năng hiện có |
| Sinh viên muốn đổi phần việc trong đợt hỗn hợp | Cán bộ có thể đổi khu vực trong cùng đợt theo mục 5.2. Giữ nguyên đăng ký và số suất |
| Sinh viên muốn chuyển sang đợt khác | Áp dụng quy tắc hủy và đăng ký hiện hành. Không tự chuyển suất hoặc bỏ qua hạn tự hủy 24 giờ. Nếu không còn được tự hủy, sinh viên liên hệ cán bộ để xem xét công việc phù hợp trong phạm vi đợt |
| Hoàn thành, hoàn thành một phần hoặc vắng | Cán bộ xử lý theo mục 6. Mức độ và nhóm khuyến khích không tự nhân số buổi, không thay thế điểm danh hoặc nghiệm thu |

## 6. Trợ lý AI

- Khi sinh viên hỏi “Có việc nhẹ sáng thứ Sáu không?”, trợ lý tra lịch, mức độ và điều kiện đăng ký thực tế. Đợt chưa phân loại không được mô tả là việc nhẹ.
- Khi sinh viên hỏi “Mình là nữ, có thể đăng ký bố trí bàn ghế không?”, trợ lý giải thích ý nghĩa khuyến nghị, nêu nhiệm vụ và tra điều kiện của đợt. Không suy đoán sức khỏe từ giới tính.
- Gợi ý dựa trên mức độ sinh viên muốn chọn và thời gian rảnh. Không suy đoán giới tính từ tên, hồ sơ hoặc lịch sử trò chuyện.
- Thẻ xác nhận đăng ký có mức độ và yêu cầu công việc. Nếu thông tin này thay đổi sau khi tạo thẻ, yêu cầu thẻ mới. Giữ hạn 5 phút, xác nhận bằng nút và kiểm tra lại điều kiện qua cùng nghiệp vụ đăng ký với giao diện web.

## 7. Phạm vi kỹ thuật dự kiến nếu được duyệt

### Dữ liệu và API

Đề xuất thêm ba thuộc tính vào `LaborActivity` và bảng `labor_activities`. Giữ nguyên `WorkCategory` để phân biệt tính chất công việc với mức độ thể lực.

| Thuộc tính API | Kiểu và giá trị | Giá trị cho đợt cũ |
|---|---|---|
| `physicalDemand` | `Unspecified`, `Light`, `Heavy`, `Mixed` | `Unspecified` |
| `taskRequirements` | Chuỗi tùy chọn, tối đa 500 ký tự sau khi bỏ khoảng trắng hai đầu | `null` |
| `encouragedGroup` | `All`, `Male`, `Female` | `All` |

Không thêm trường giới tính vào hồ sơ sinh viên. Không tự phân loại lại dữ liệu cũ. Khi client cũ cập nhật mà bỏ qua trường mới, máy chủ giữ giá trị đã lưu. Khi tạo mới mà thiếu trường, áp dụng mặc định như đợt cũ.

| API hiện có | Điều chỉnh dự kiến |
|---|---|
| `POST /api/admin/activities`, `PUT /api/admin/activities/{id}` | Nhận ba trường mới, kiểm tra tổ hợp, độ dài, quyền và thời điểm được phép sửa |
| `GET /api/admin/activities`, `GET /api/activities` | Trả thông tin mới, hỗ trợ lọc `physicalDemand` trước khi phân trang. Bộ lọc Nhẹ chỉ lấy đợt đã xác định là Nhẹ |
| `GET /api/admin/activities/{id}`, `GET /api/activities/{id}` | Trả đầy đủ yêu cầu để xem trước, xem chi tiết và xác nhận |
| `POST /api/activities/{id}/registrations`, `POST /api/admin/activities/{id}/registrations/assign` | Giữ nguyên điều kiện, cách kiểm tra suất, khóa và giao dịch hiện hành. Không nhận giới tính từ client |

### Tổ chức triển khai

- **Domain** định nghĩa mức độ, nhóm khuyến khích và tổ hợp hợp lệ.
- **Application** mở rộng `ActivityInput`, `ActivityDto`, `ActivityFilter` và `ActivityService`. Kiểm tra quyền sửa theo lịch sử đăng ký trong giao dịch. Đồng bộ thông tin hiển thị ở lịch sử và thẻ AI.
- **Infrastructure** bổ sung migration tương thích dữ liệu cũ, giới hạn giá trị hợp lệ và lọc truy vấn trước phân trang.
- **WebAPI** giữ nguyên quyền Admin và Student, cập nhật OpenAPI và phản hồi validation theo quy ước hiện có.
- **Frontend** cập nhật kiểu dữ liệu, form tạo và sửa, bộ lọc, thẻ chi tiết, lịch sử và nội dung xác nhận. Hiển thị nhãn bằng chữ để người dùng không phải dựa vào màu sắc.

## 8. Tiêu chí nghiệm thu đề xuất

Các tình huống dưới đây dùng để kiểm thử khi triển khai. Chưa có kết quả kiểm thử chức năng.

| Mã | Tình huống | Kết quả mong đợi |
|---|---|---|
| PC01 | Tạo đợt Nặng, khuyến khích Nam, có mô tả hợp lệ | Lưu được và hiển thị đúng trên giao diện sinh viên |
| PC02 | Tạo đợt Nhẹ, khuyến khích Nữ, bỏ trống yêu cầu hoặc nhập quá 500 ký tự | Báo lỗi tại trường yêu cầu công việc |
| PC03 | Gửi trực tiếp tổ hợp Hỗn hợp và chỉ khuyến khích Nam | API từ chối và giải thích cần chọn Tất cả |
| PC04 | Sinh viên chọn công việc khác với khuyến nghị hoặc không có dữ liệu giới tính | Đăng ký thành công khi đáp ứng các điều kiện mục 4.1 |
| PC05 | Đăng ký hai đợt hội trường cùng giờ | Lượt thứ hai bị từ chối do trùng lịch |
| PC06 | Hai sinh viên cạnh tranh suất cuối qua web và AI | Chỉ một lượt thành công. Xác minh bằng PostgreSQL thật |
| PC07 | Cán bộ gán danh sách có người trùng lịch | Ghi người hợp lệ, trả đúng lý do cho người trùng lịch |
| PC08 | Đã từng có đăng ký, cán bộ cố đổi việc nhẹ sang nặng qua API | Máy chủ từ chối, giữ nội dung gốc |
| PC09 | Xem đợt cũ chưa phân loại hoặc lọc việc nhẹ | Đợt cũ xem được và không xuất hiện trong bộ lọc Nhẹ |
| PC10 | Thẻ AI được tạo trước khi yêu cầu công việc thay đổi | Không ghi đăng ký bằng thẻ cũ, yêu cầu xác nhận lại |
| PC11 | Hai đợt khác mức độ cùng được cấu hình 1 buổi | Hoàn thành đầy đủ mỗi đợt chỉ được ghi đúng 1 buổi theo kết quả của đợt đó |
| PC12 | Sinh viên gọi API tạo hoặc sửa đợt | Máy chủ từ chối theo quyền hiện hành |

## 9. Nội dung nhóm cần chốt

Nhóm cần duyệt cách diễn đạt khuyến nghị nam, nữ trước khi đưa vào đặc tả chính thức, đặc biệt là phần khuyến khích nữ làm việc nhẹ. Đề xuất giữ mặc định **Tất cả**, chỉ dùng khuyến nghị khi cán bộ chủ động chọn và luôn công khai yêu cầu công việc. Việc giới hạn cứng theo giới tính, dành riêng suất hoặc bổ sung dữ liệu giới tính vào hồ sơ nằm ngoài phạm vi đề xuất này.
