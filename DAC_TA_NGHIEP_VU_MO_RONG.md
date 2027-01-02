# Đặc tả nghiệp vụ Hệ thống Quản lý và Đăng ký Lao động Sinh viên Số

Tài liệu này mô tả nghiệp vụ hiện tại của hệ thống, dựa trên tài liệu **Đặc tả quy trình đăng ký và thực hiện lao động sinh viên** mà nhóm thu thập. Mục 1–9 là những gì hệ thống đang làm. Mục 10 là các đề xuất chưa triển khai. Mục 11 là các tình huống dùng để nghiệm thu.

Hệ thống là bài tập môn Công nghệ Web. Các con số lấy làm mẫu được ghi là **DEMO** và liệt kê ở mục 1.4; chúng không thay thế quy định chính thức của trường.

## 1. Tổng quan

### 1.1. Mục tiêu

Hệ thống đưa đăng ký, điểm danh, thống kê số buổi và cấp giấy xác nhận vào cùng một trang web. Sinh viên tự tìm đợt, đăng ký và theo dõi số buổi. Cán bộ tạo đợt, điểm danh, công nhận buổi và cấp giấy xác nhận hoàn thành.

Một sinh viên đi qua các bước sau:

1. Nhận tài khoản do nhà trường cấp.
2. Đăng ký một đợt lao động, hoặc được cán bộ gán theo danh sách lớp.
3. Đến nơi tập trung, điểm danh, nhận khu vực làm việc, làm việc và được nghiệm thu trước khi ra về.
4. Được cán bộ công nhận số buổi sau khi đợt kết thúc.
5. Khi đủ số buổi phải đạt, được cấp giấy xác nhận, nhận giấy từ ngày hôm sau và tự nộp về khoa.

### 1.2. Thuật ngữ

| Thuật ngữ | Ý nghĩa |
|---|---|
| **Đợt lao động** | Một lần tổ chức lao động có thời gian, địa điểm, sức chứa và mức công nhận riêng. |
| **Buổi** | Đơn vị công nhận kết quả. Mỗi đợt có mức riêng, ví dụ 1, 2 hoặc 3 buổi, do người tạo đợt nhập theo tính chất công việc. |
| **Số buổi phải đạt** | Tổng số buổi cần có để được cấp giấy xác nhận. Có mốc chuẩn chung và mốc đã giảm cho từng sinh viên. |
| **Suất** | Một chỗ trong sức chứa của đợt. Đăng ký còn hiệu lực giữ một suất; đăng ký bị hủy trả lại suất. |
| **Khu vực làm việc** | Phần việc được giao cho một nhóm sinh viên trong đợt, ví dụ "Sân trước nhà ăn". |
| **Giấy xác nhận** | Giấy do bộ phận phụ trách cấp khi sinh viên đủ số buổi, dùng để nộp về khoa. |

Giờ bắt đầu và giờ kết thúc chỉ dùng để xếp lịch, kiểm tra trùng lịch và điểm danh. Hệ thống không quy đổi số giờ làm thành số buổi.

### 1.3. Nguyên tắc chung

- **Đăng ký và điểm danh chưa tạo ra buổi.** Buổi chỉ được cộng khi cán bộ công nhận kết quả, và mỗi kết quả chỉ được cộng một lần.
- **Một nguồn số liệu.** Trang tổng quan, hồ sơ, lịch sử, danh sách cấp giấy và trợ lý AI đều đọc từ cùng sổ ghi nhận buổi (mục 7.1).
- **Máy chủ quyết định.** Quyền, thời hạn, sức chứa và trùng lịch được kiểm tra ở máy chủ theo giờ Việt Nam. Giao diện chỉ hiển thị kết quả kiểm tra đó.
- **Giữ lịch sử.** Đăng ký bị hủy, giấy bị thu hồi và quyết định giảm lao động được giữ lại để đối chiếu.

### 1.4. Các mốc DEMO cần đối chiếu

Quy định về số buổi và chính sách miễn, giảm được công khai trên trang web của trường. Trước khi dùng thật, cần đối chiếu các mốc sau với văn bản đó.

| Mốc | Giá trị đang dùng | Nguồn |
|---|---|---|
| Số buổi phải đạt | 18 buổi | Ví dụ trong mô tả quy trình; cấu hình được |
| Khung giờ không tổ chức lao động | Thứ Bảy, 13:00–17:00 | Quy trình nêu "chiều thứ Bảy"; nhóm chọn giờ cụ thể; cấu hình được |
| Đến muộn | Check-in sau giờ bắt đầu quá 15 phút | Suy ra từ việc tập trung 7:00 và ghi danh sách lúc 7:15 |
| Hạn sinh viên tự hủy | Ít nhất 24 giờ trước giờ bắt đầu | Nhóm tự đặt |
| Mức công nhận khi trời mưa | Đủ mức buổi của đợt, cả mưa nhỏ lẫn mưa lớn | Quy trình nêu được ghi nhận buổi; nhóm áp dụng đủ mức |
| Hạn lớp phó gửi yêu cầu theo lớp | Ít nhất 72 giờ trước giờ bắt đầu của buổi mong muốn | Nhóm tự đặt; cấu hình được (`ClassRequests:SubmitLeadHours`) |
| Hạn cán bộ duyệt yêu cầu theo lớp | Đợt được tạo phải bắt đầu sau thời điểm duyệt ít nhất 48 giờ | Nhóm tự đặt; cấu hình được (`ClassRequests:ApproveLeadHours`) |
| Ưu tiên lớp khi mở suất trống | 12 giờ kể từ lúc cán bộ duyệt, sau đó mở toàn trường | Nhóm tự đặt; cấu hình được (`ClassRequests:PriorityHours`) |
| Số lớp phó lao động mỗi lớp | Một người | Nhóm tự đặt |
| Mã QR điểm danh | Đổi mã mỗi 30 giây; mã vừa đổi còn được nhận thêm một chu kỳ | Nhóm tự đặt |
| Bán kính vị trí khi quét QR | 200 m nếu cán bộ không nhập; nhập được từ 20 đến 5.000 m | Nhóm tự đặt |
| Nhắc trước buổi lao động | 48 giờ trước giờ bắt đầu | Nhóm tự đặt; cấu hình được (`Reminders:LeadHours`) |
| Thông báo do cán bộ gửi | Tối đa 3 lần mỗi đợt, cách nhau ít nhất 6 giờ | Nhóm tự đặt; cấu hình được (`Announcements:MaxPerActivity`, `Announcements:MinHoursBetween`) |
| Thông báo chung | Ngày hết hạn không quá 365 ngày; hiện đến hết ngày đó theo giờ Việt Nam | Nhóm tự đặt |
| Hạn lập phiếu điều chỉnh | 30 ngày kể từ lúc hoàn tất đợt | Nhóm tự đặt; cấu hình được (`Corrections:DeadlineDays`) |
| Phiên đăng nhập | 30 phút không thao tác thì hết hạn; tối đa 8 giờ mỗi lần đăng nhập | Nhóm tự đặt; cấu hình được (`Jwt:Minutes`, `Jwt:MaxSessionHours`) |

## 2. Vai trò và tài khoản

### 2.1. Vai trò

Công tác lao động sinh viên do **Phòng Thiết bị và Xây dựng cơ bản** quản lý trên hệ thống riêng, không thuộc hệ thống của khoa.

| Vai trò | Việc trong quy trình | Trên hệ thống |
|---|---|---|
| **Khách** | Tìm hiểu cách tham gia | Xem trang chủ, hướng dẫn, hỏi đáp, đăng nhập và khôi phục mật khẩu |
| **Sinh viên** | Đăng ký, tham gia lao động, nhận giấy và nộp về khoa | Tài khoản `Student`; chỉ xem và thao tác trên dữ liệu của mình |
| **Cán bộ phụ trách** | Tổ chức đợt, điểm danh, công nhận, xét giảm, cấp giấy | Tài khoản `Admin`; mọi cán bộ có quyền như nhau |
| **Lớp phó hoạt động** | Gom danh sách các bạn đi chung, kiểm tra đủ các nhóm khi lớp đi chung; ở lại làm tiếp nếu khu vực còn bẩn | Vẫn là tài khoản `Student`. Cán bộ cấp thêm **quyền lớp phó** để lập yêu cầu theo lớp (mục 4.2); mỗi lớp một người (DEMO). Đổi lớp hoặc bị thu hồi thì mất quyền. Cán bộ cũng có thể đánh dấu là người phụ trách khu vực (mục 5.2) |
| **Khoa** | Nhận giấy xác nhận do sinh viên nộp | Ngoài hệ thống |

### 2.2. Tài khoản do trường cấp và hồ sơ sinh viên

- Cán bộ tạo tài khoản sinh viên kèm hồ sơ, tên đăng nhập và mật khẩu ban đầu từ 6 đến 256 ký tự (áp dụng chung cho cấp tài khoản, đổi mật khẩu và đặt lại mật khẩu; không chấp nhận chuỗi toàn khoảng trắng, mật khẩu quá phổ biến hoặc trùng mã sinh viên/tên đăng nhập). Sinh viên chưa có tài khoản liên hệ cán bộ phụ trách. Cổng không nhận đăng ký tài khoản công khai.
- Khoa và lớp được chọn từ **danh mục** do cán bộ quản lý. Hệ thống từ chối cặp khoa, lớp không có trong danh mục. Hồ sơ cũ có tên không khớp vẫn tra cứu được và được liệt kê để cán bộ đối chiếu; hệ thống không tự gộp các tên gần giống nhau.
- Mã sinh viên cố định sau khi tạo. Cán bộ có thể sửa họ tên, lớp, khoa và các trường tùy chọn gồm ngành học, khóa học, email trường (`SchoolEmail`), số điện thoại. Cán bộ đối chiếu và xác minh email trường (`SchoolEmailVerifiedAt`, `SchoolEmailVerifiedBy`) trước khi bật khôi phục mật khẩu qua OTP email; sửa hoặc xóa email trường sẽ tự bỏ trạng thái xác minh và thu hồi OTP/phiên đặt lại cũ. Thông tin liên hệ chỉ hiển thị trong hồ sơ của chính sinh viên và trang chi tiết dành cho cán bộ.
- Khi xem hồ sơ, cán bộ thấy tên đăng nhập, ngày cấp tài khoản, lần cập nhật hồ sơ gần nhất, số đợt đã hoàn thành và số buổi đã công nhận.

**Nhập danh sách từ Excel**

1. Cán bộ tải tệp mẫu `.xlsx`, điền mỗi sinh viên một dòng. Tệp tối đa 500 dòng và 5 MB. Mã sinh viên, họ tên, khoa và lớp là bắt buộc; ngành học, khóa học, giới tính, email trường và số điện thoại là tùy chọn.
2. Hệ thống kiểm tra và cho xem trước, chỉ rõ dòng, trường bị lỗi và nguyên nhân. Bước này chưa ghi dữ liệu.
3. Chỉ xác nhận được khi mọi dòng hợp lệ. Khi xác nhận, hệ thống kiểm tra lại rồi tạo toàn bộ tài khoản trong một lần; có một lỗi thì không tạo tài khoản nào.
4. Tên đăng nhập là mã sinh viên viết thường. Mỗi người có một mật khẩu ngẫu nhiên riêng, chỉ trả về một lần ngay sau khi nhập để cán bộ bàn giao. Email nhập từ Excel chưa được coi là đã xác minh.

**Khóa tài khoản sinh viên đã nghỉ học**

- Cán bộ khóa tài khoản ở trang chi tiết sinh viên và bắt buộc ghi lý do, tối đa 300 ký tự. Sinh viên bị đăng xuất ngay, không đăng nhập, khôi phục mật khẩu hay đăng ký được nữa.
- Người đang là lớp phó bị thu quyền lớp phó. Mã OTP và yêu cầu khôi phục mật khẩu đang mở bị hủy.
- Không gán được người bị khóa vào đợt, không chọn được họ vào yêu cầu theo lớp và không cấp được quyền lớp phó.
- Hồ sơ, lịch sử, số buổi và giấy xác nhận được giữ nguyên. **Đăng ký của đợt sắp tới không tự hủy**; cán bộ loại sinh viên khỏi đợt nếu cần trả suất.
- Cán bộ mở khóa được bất cứ lúc nào. Quyền lớp phó không tự trở lại. Khóa và mở khóa đều ghi vào nhật ký (mục 9.3).

### 2.3. Quên mật khẩu sinh viên (DEMO)

1. **Kênh chính — OTP qua email trường đã xác minh**: Sinh viên chọn **Quên mật khẩu?**, nhập mã sinh viên để nhận mã OTP 6 chữ số (dùng một lần, hiệu lực 5 phút, tối đa 5 lần nhập sai, chờ 60 giây giữa hai lần gửi, tối đa 5 lần gửi/giờ) gửi tới `SchoolEmail` đã được cán bộ xác minh và thuộc tên miền trường cấu hình. Hệ thống trả cùng thông báo công khai cho mọi mã đúng định dạng và không tạo thông báo cho cán bộ. Xác thực OTP thành công cấp quyền đặt lại mật khẩu dùng một lần trong 5 phút để tạo mật khẩu mới (6–256 ký tự).
2. **Kênh dự phòng — Hỗ trợ qua cán bộ (N02)**: Khi sinh viên chưa có email trường, email chưa xác minh, mất quyền truy cập hộp thư hoặc dịch vụ thư gián đoạn, sinh viên chọn **Tôi không truy cập được email trường** / **Nhờ cán bộ hỗ trợ** để gửi yêu cầu. Mỗi sinh viên chỉ có một yêu cầu đang mở và gửi lặp không tạo thêm thông báo trùng cho cán bộ.
3. Cán bộ vào **Sinh viên → Khôi phục mật khẩu**, đối chiếu hồ sơ và xác minh danh tính qua kênh chính thức của trường để cấp mã dự phòng 32 ký tự (hiệu lực 15 phút, dùng một lần; tự thu hồi OTP email đang hoạt động nếu có) hoặc hủy yêu cầu.
4. Sinh viên nhập mã sinh viên, mã khôi phục và mật khẩu mới từ 6 đến 256 ký tự tại **Tôi đã có mã của cán bộ**. Đặt lại thành công qua bất kỳ kênh nào cũng tăng `SessionVersion` để kết thúc các phiên đăng nhập trước đó và thu hồi toàn bộ yêu cầu/mã còn tồn tại. Sinh viên đăng nhập lại bằng tên tài khoản đã được cấp và mật khẩu mới. Hệ thống không gửi SMS tự động.

### 2.4. Phiên đăng nhập

- Phiên nằm trong cookie mà mã JavaScript trên trang không đọc được, nên tải lại trang vẫn giữ đăng nhập. Mọi thao tác ghi dữ liệu kèm mã chống giả mạo yêu cầu (CSRF).
- Phiên được gia hạn khi người dùng còn thao tác và không vượt quá thời lượng tối đa ở mục 1.4. Việc trang tự kiểm tra thông báo không được tính là thao tác.
- Đổi mật khẩu, đặt lại mật khẩu và khóa tài khoản kết thúc các phiên đang mở trước đó.
- Nhập sai mật khẩu 5 lần trong một phút thì riêng tài khoản đó bị tạm chặn một phút. Người khác dùng chung mạng vẫn đăng nhập được.

## 3. Đợt lao động

### 3.1. Thông tin của đợt

| Thông tin | Quy tắc |
|---|---|
| Tên, mô tả công việc, địa điểm | Bắt buộc |
| Loại công việc | **Vệ sinh khuôn viên, phòng ban** (quét sân, nhổ cỏ, dọn phòng học, hỗ trợ khoa chuyển địa điểm) hoặc **Phục vụ sự kiện** (hỗ trợ sự kiện, khiêng bàn ghế) |
| Giờ bắt đầu, giờ kết thúc | Bắt đầu ở tương lai; kết thúc sau bắt đầu; không chồng lên khung giờ ở mục 3.3 |
| Số buổi công nhận | Số nguyên dương; là mức tối đa một sinh viên nhận được từ đợt |
| Sức chứa | Số nguyên dương |
| Cách nhận danh sách | **Sinh viên tự đăng ký**, **Cán bộ gán danh sách**, hoặc cả hai |
| Hạn đăng ký | Tùy chọn, chậm nhất là giờ bắt đầu; để trống thì nhận đăng ký đến giờ bắt đầu |
| Khoa, lớp được tham gia | Tùy chọn; để trống thì mọi sinh viên đều tham gia được |
| Tiêu chí hoàn thành | Tùy chọn |
| Mức độ công việc | **Nhẹ**, **Nặng** hoặc **Hỗn hợp**; chỉ để sinh viên biết trước, không tự đặt điều kiện giới tính |
| Giới tính được tham gia | **Tất cả**, **Chỉ nam** hoặc **Chỉ nữ**; không đổi được khi đợt đã từng có đăng ký |
| Vị trí điểm danh | Tùy chọn: tọa độ và bán kính, dùng để đối chiếu khi quét QR (mục 5.4) |

Hồ sơ sinh viên hỗ trợ trường **Giới tính** tùy chọn (`Nam` / `Nữ`, không bắt buộc) phục vụ lọc đối tượng cho các công việc có yêu cầu theo giới tính (ví dụ việc nặng ưu tiên sinh viên nam) và hiển thị mục tương ứng trên bản xác nhận hoàn thành lao động. Nếu hồ sơ chưa cập nhật giới tính thì để trống, hệ thống không tự suy đoán từ họ tên. Người chưa có giới tính trong hồ sơ chỉ tham gia được đợt chọn **Tất cả**; với đợt giới hạn, hệ thống hướng dẫn liên hệ cán bộ. Chỉ cán bộ sửa được trường này.

**Nhân bản đợt.** Cán bộ nhân bản được bất kỳ đợt nào. Form tạo đợt được điền sẵn nội dung cũ nhưng để trống giờ và hạn đăng ký. Đợt mới chỉ được tạo khi bấm Lưu, là bản nháp và không mang theo danh sách, điểm danh hay kết quả.

### 3.2. Vòng đời và quyền chỉnh sửa

```mermaid
stateDiagram-v2
    state "Nháp" as Draft
    state "Đang mở" as Open
    state "Đã đóng" as Closed
    state "Hoàn thành" as Completed
    state "Đã hủy" as Cancelled
    [*] --> Draft
    Draft --> Open: Mở đăng ký
    Open --> Closed: Đóng đăng ký
    Closed --> Open: Mở lại
    Open --> Completed: Hoàn tất đợt
    Closed --> Completed: Hoàn tất đợt
    Open --> Cancelled: Hủy đợt
    Closed --> Cancelled: Hủy đợt
```

| Thao tác | Điều kiện |
|---|---|
| **Xóa đợt nháp** | Chỉ cán bộ, đợt còn ở trạng thái Nháp và chưa có dữ liệu liên quan. Phải xác nhận trước khi xóa; không khôi phục được. Nhật ký giữ tên đợt đã xóa. |
| **Mở hoặc mở lại đăng ký** | Chưa đến giờ bắt đầu. Đợt chỉ nhận tự đăng ký thì còn phải trong hạn đăng ký |
| **Đóng đăng ký** | Đợt đang mở |
| **Hoàn tất đợt** | Đợt đã kết thúc và mọi đăng ký đã có kết quả cuối cùng: được công nhận, vắng hoặc đã hủy |
| **Hủy đợt** | Đợt đã mở hoặc đã đóng, chưa đến giờ bắt đầu; bắt buộc ghi lý do |

Sinh viên chỉ nhìn thấy đợt đã qua bước Nháp. Hệ thống hiển thị **giai đoạn** của đợt theo trạng thái đã lưu và giờ hiện tại, cán bộ không phải chuyển tay:

| Giai đoạn hiển thị | Khi nào |
|---|---|
| **Nháp** | Chưa công bố |
| **Mở đăng ký** | Đang mở và chưa đến giờ bắt đầu |
| **Chốt danh sách** | Đã đóng và chưa đến giờ bắt đầu |
| **Đang diễn ra** | Từ giờ bắt đầu đến giờ kết thúc |
| **Chờ xử lý kết quả** | Đã kết thúc, đúng giờ hoặc sớm do mưa, và chưa hoàn tất |
| **Hoàn thành**, **Đã hủy** | Trạng thái cuối, không đổi được nữa |

Thông tin được phép sửa giảm dần theo tiến trình của đợt:

| Thời điểm | Phần bị khóa |
|---|---|
| Chưa từng có đăng ký | Không khóa phần nào |
| Đã từng có đăng ký, kể cả đăng ký đã hủy | Lịch, số buổi công nhận, tiêu chí hoàn thành và giới tính được tham gia. Sức chứa không được thấp hơn số suất đang giữ |
| Từ giờ bắt đầu (đợt đã công bố) | Mọi thông tin trừ tên, mô tả và địa điểm |
| Đã hoàn tất hoặc đã hủy | Toàn bộ |

Thay đổi khoa, lớp được tham gia chỉ áp dụng cho lượt đăng ký mới.

### 3.3. Khung giờ dành cho đăng ký và thống kê

Chiều thứ Bảy, bộ phận phụ trách không tổ chức lao động để xử lý đăng ký, thống kê số buổi và lập giấy xác nhận. Hệ thống từ chối đợt có lịch chồng lên khung 13:00–17:00 thứ Bảy. Đợt buổi sáng kết thúc đúng 13:00 vẫn hợp lệ.

Quy tắc được kiểm tra khi tạo đợt hoặc đổi lịch. Khung giờ đổi được hoặc tắt được bằng cấu hình (xem README).

## 4. Đăng ký tham gia

### 4.1. Sinh viên tự đăng ký (đi lẻ)

Đăng ký được nhận khi thỏa **tất cả** điều kiện:

- Đợt đang mở, chưa đến giờ bắt đầu, còn trong hạn đăng ký và cho phép tự đăng ký.
- Sinh viên thuộc khoa, lớp được tham gia.
- Giới tính trong hồ sơ phù hợp với điều kiện của đợt.
- Đợt còn suất.
- Sinh viên chưa có đăng ký còn hiệu lực trong đợt này.
- Lịch của sinh viên không trùng với đợt khác đã đăng ký.
- Sinh viên không bị cán bộ loại khỏi đợt này.

Khi không đăng ký được, hệ thống báo đúng lý do. Hai sinh viên cùng đăng ký suất cuối thì chỉ một người được nhận. Đăng ký trên web và đăng ký qua trợ lý AI dùng chung các điều kiện này.

### 4.2. Đi theo lớp

Lớp có hai cách gửi danh sách cho cán bộ: lớp phó lập **yêu cầu theo lớp** trên hệ thống, hoặc gửi ngoài hệ thống để cán bộ tự gán. Cả hai cách đều ghi danh qua cùng một bước gán danh sách.

**Cán bộ gán danh sách**

1. Trước giờ bắt đầu, khi đợt đang mở và cho phép gán, cán bộ nhập tối đa 200 mã sinh viên mỗi lần.
2. Hệ thống kiểm tra từng người về khoa, lớp, giới tính, đăng ký trùng, tài khoản bị khóa, trùng lịch và số suất còn lại.
3. Người hợp lệ được ghi nhận ngay. Người không hợp lệ được liệt kê kèm lý do.

Suất gán và suất tự đăng ký tính chung vào sức chứa. Hạn đăng ký chỉ áp dụng cho sinh viên tự đăng ký; cán bộ vẫn gán được đến giờ bắt đầu.

**Yêu cầu theo lớp**

1. Lớp phó chọn những bạn cùng lớp đã đồng ý (có thể chọn chính mình), đề xuất ngày, buổi sáng (từ 7:00) hoặc chiều (từ 13:00), công việc đã trao đổi hoặc để linh hoạt, khoảng thời gian lớp có thể tham gia và ghi chú. Lớp phó chỉ thấy mã, họ tên và lớp của bạn cùng lớp.
2. Yêu cầu được lưu nháp và sửa tùy ý. Bản nháp không hiện với cán bộ.
3. Lớp phó gửi yêu cầu khi còn ít nhất 72 giờ trước buổi mong muốn (DEMO, mục 1.4). **Gửi yêu cầu chưa giữ suất** và chưa tạo đăng ký nào. Cán bộ và lớp phó nhận thông báo.
4. Cán bộ xét yêu cầu đang chờ duyệt và chọn một trong ba cách:
   - **Duyệt và tạo đợt**: cán bộ chốt địa điểm, giờ, công việc, sức chứa và mức công nhận. Đợt phải bắt đầu sau thời điểm duyệt ít nhất 48 giờ (DEMO) và sức chứa không nhỏ hơn số thành viên. Cán bộ chọn cách bổ sung suất trống (xem bên dưới). Hệ thống tạo đợt, mở đợt rồi gán danh sách theo đúng các bước ở trên; người không hợp lệ được ghi kèm lý do và những người còn lại vẫn được ghi nhận. Nếu đợt giới hạn giới tính mà danh sách có người không phù hợp, hệ thống chưa cho duyệt và báo số người. Mỗi yêu cầu tạo đúng một đợt, kể cả khi hai cán bộ duyệt cùng lúc.
   - **Yêu cầu chỉnh sửa** kèm lý do, khi lịch vượt khoảng lớp đồng ý, công việc thay đổi đáng kể hoặc sức chứa thấp hơn danh sách. Lớp phó sửa rồi gửi lại.
   - **Từ chối** kèm lý do. Yêu cầu đã từ chối không sửa được; lớp phó có thể dùng lại danh sách cho yêu cầu mới.
5. Sau khi được ghi danh, từng sinh viên tự hủy theo quy tắc ở mục 4.4. Lớp phó không hủy hộ người khác; khi một thành viên tự hủy, lớp phó và cán bộ được thông báo.

| Trạng thái yêu cầu | Ý nghĩa |
|---|---|
| **Bản nháp** | Lớp phó đang soạn; chỉ lớp phó thấy |
| **Chờ duyệt** | Đã gửi, chờ cán bộ xét; lớp phó không sửa được |
| **Cần chỉnh sửa** | Cán bộ trả lại kèm lý do; lớp phó sửa và gửi lại |
| **Từ chối** | Kết thúc, có lý do |
| **Đã tạo đợt** | Kết thúc; yêu cầu gắn với đợt đã tạo và kết quả ghi danh từng người |

Mọi lần lập, sửa, gửi, trả lại, từ chối và duyệt đều được lưu vào lịch sử của yêu cầu kèm người thực hiện, thời điểm, số thành viên và lý do. Lớp phó bị thu hồi quyền vẫn xem được các yêu cầu cũ nhưng không lập hay gửi yêu cầu mới.

**Bổ sung suất trống**

Khi duyệt, cán bộ chọn ai được tự đăng ký vào suất lớp không dùng và suất được trả lại khi thành viên tự hủy. Các suất này tính chung vào sức chứa của đợt.

| Lựa chọn | Ai được tự đăng ký thêm |
|---|---|
| **Tắt bổ sung** | Không ai; đợt chỉ nhận theo danh sách do cán bộ gán |
| **Cùng lớp** | Sinh viên thuộc lớp gửi yêu cầu |
| **Cùng khoa** | Sinh viên thuộc khoa của lớp gửi yêu cầu |
| **Toàn trường** | Mọi sinh viên |
| **Ưu tiên cùng lớp rồi mở toàn trường** | Trong 12 giờ đầu kể từ lúc duyệt (DEMO) chỉ sinh viên cùng lớp; sau đó mọi sinh viên |

- Người đăng ký bổ sung vẫn qua đủ điều kiện ở mục 4.1: đợt đang mở, còn hạn đăng ký, còn chỗ, không đăng ký trùng và không trùng lịch. Đăng ký trên web và qua trợ lý AI dùng chung các điều kiện này.
- Trong thời gian ưu tiên, sinh viên lớp khác không thấy đợt trong danh sách có thể đăng ký và bị từ chối nếu đăng ký trực tiếp; trang chi tiết đợt hiện lớp được ưu tiên và thời điểm hết ưu tiên. Hạn tự đăng ký và giờ bắt đầu phải sau khi hết ưu tiên. Cán bộ vẫn gán danh sách bình thường.
- Lớp phó thấy trạng thái của từng bạn trong lớp và chỉ thấy tổng số người ngoài lớp, không thấy họ là ai.
- Đăng ký khi đợt đã qua hạn tự hủy vẫn có cảnh báo trước như mục 4.4.

### 4.3. Trùng lịch

Trùng lịch được xét riêng cho từng sinh viên. Nhiều đợt có thể diễn ra cùng giờ; hệ thống chỉ từ chối khi cùng một sinh viên có hai lịch chồng nhau. Đợt 7:00–9:00 và đợt 9:00–11:00 là liền nhau, không trùng.

### 4.4. Hủy đăng ký, loại khỏi đợt và hủy đợt

| Trường hợp | Ai thực hiện | Điều kiện | Hệ quả |
|---|---|---|---|
| **Tự hủy** | Sinh viên | Còn ít nhất 24 giờ trước giờ bắt đầu | Trả suất; sinh viên đăng ký lại được nếu còn đủ điều kiện |
| **Loại khỏi đợt** | Cán bộ | Trước giờ bắt đầu, có lý do | Trả suất; sinh viên thấy lý do và không tự đăng ký lại đợt đó được |
| **Khôi phục** người bị loại | Cán bộ | Trước giờ bắt đầu; kiểm tra lại suất, khoa, lớp và lịch | Tạo đăng ký mới; lượt bị loại vẫn còn trong lịch sử |
| **Hủy cả đợt** | Cán bộ | Trước giờ bắt đầu, có lý do | Mọi đăng ký bị hủy; sinh viên thấy thông báo và lý do |

Sinh viên đăng ký một đợt bắt đầu trong vòng 24 giờ được cảnh báo trước là sẽ không tự hủy được.

### 4.5. Trạng thái đăng ký

| Trạng thái | Ý nghĩa |
|---|---|
| **Đã đăng ký** | Đang giữ suất, chưa có kết quả |
| **Hoàn thành** | Cán bộ đã ghi kết quả. Nếu kết quả là 0 buổi thì hiển thị "Đã xét kết quả" |
| **Vắng** | Không tham gia, 0 buổi |
| **Đã hủy** | Tự hủy, bị loại hoặc cả đợt bị hủy |

## 5. Thực hiện buổi lao động

### 5.1. Trình tự tại nơi tập trung

Ví dụ với đợt bắt đầu lúc 7:00:

| Bước | Quy trình | Trên hệ thống |
|---|---|---|
| **1. Tập trung** | Sinh viên có mặt lúc 7:00, ghi danh sách lúc 7:15 | Cán bộ **check-in** từng người, hoặc sinh viên **quét mã QR** (mục 5.4) |
| **2. Phân công** | Nhận khu vực và dụng cụ | Cán bộ chọn sinh viên và gán **khu vực làm việc** |
| **3. Làm việc** | Lớp phó hoạt động theo dõi các nhóm của lớp | Diễn ra ngoài hệ thống |
| **4. Nghiệm thu** | Khu vực sạch và được kiểm tra thì mới ra về | Cán bộ bấm **Nghiệm thu** khu vực; sinh viên của khu vực được **check-out** |

### 5.2. Khu vực làm việc và người phụ trách

- Cán bộ gán khu vực cho các đăng ký chưa có kết quả, từ khi đợt được công bố đến trước khi hoàn tất. Để trống tên khu vực là bỏ phân công.
- Mỗi khu vực có tối đa một **người phụ trách**, thường là lớp phó hoạt động. Đặt người mới thì người cũ thôi vai trò. Sinh viên đổi khu vực cũng thôi vai trò này.
- **Nghiệm thu** check-out cùng lúc mọi sinh viên của khu vực đã check-in mà chưa check-out. Các khu vực khác không bị ảnh hưởng.

### 5.3. Quy tắc điểm danh

- Điểm danh chỉ thực hiện từ giờ bắt đầu của đợt. Trước đó cán bộ chỉ có thể loại sinh viên khỏi đợt.
- Check-in sau giờ bắt đầu quá 15 phút bị đánh dấu **Đến muộn**. Sinh viên đến muộn vẫn được tham gia và vẫn có thể được công nhận đủ buổi. Cán bộ lọc được danh sách người đến muộn.
- Cán bộ có thể nhập thời điểm check-in, check-out thực tế khi ghi bổ sung. Thời điểm không được ở tương lai, và check-out không được trước check-in.
- Cán bộ có thể hủy riêng check-in, riêng check-out hoặc toàn bộ lượt điểm danh nhập nhầm.
- Không ghi vắng được cho người đã có check-in hoặc check-out.
- Sau khi đợt kết thúc, cán bộ có thể **ghi vắng hàng loạt** những người chưa có lượt điểm danh nào.
- Đăng ký đã có kết quả và đợt đã hoàn tất thì không sửa điểm danh được.

### 5.4. Điểm danh bằng mã QR

1. Từ giờ bắt đầu của đợt, cán bộ mở mã QR cho lượt **vào** hoặc lượt **ra** và chiếu cho sinh viên. Mã tự đổi theo mốc ở mục 1.4.
2. Sinh viên đăng nhập bằng tài khoản của mình, bấm **Quét QR điểm danh** và quét. Không có camera thì nhập mã thủ công.
3. Hệ thống kiểm tra mã còn hạn và sinh viên có đăng ký còn hiệu lực trong đúng đợt, rồi ghi giờ theo máy chủ.

| Tình huống | Cách xử lý |
|---|---|
| Quét lại sau khi đã ghi nhận | Hiện giờ đã ghi, giữ nguyên lượt đầu tiên |
| Mã hết hạn hoặc bị sửa | Từ chối và yêu cầu quét mã mới trên màn hình cán bộ |
| Chưa đăng ký hoặc đã hủy | Từ chối; quét mã không tạo đăng ký |
| Quét lượt ra khi chưa có lượt vào | Từ chối |
| Đến sau giờ bắt đầu quá 15 phút | Ghi nhận và đánh dấu **Đến muộn** như điểm danh trực tiếp |
| Đợt đã hết giờ nhưng chưa hoàn tất | Vẫn quét được, để ghi nốt lượt ra |

**Vị trí khi quét.** Nếu đợt có tọa độ, hệ thống so khoảng cách của điện thoại với bán kính cho phép và hiện kết quả **đúng vị trí**, **ngoài phạm vi** hoặc **không lấy được vị trí**. Kết quả này chỉ để cán bộ đối chiếu, không chặn lượt quét.

Mã đổi liên tục giảm việc gửi ảnh chụp cho người vắng mặt nhưng không loại bỏ hoàn toàn. Cán bộ vẫn đối chiếu người có mặt. Quét mã chưa cộng buổi; buổi chỉ được cộng theo mục 6.1.

## 6. Kết quả lao động

### 6.1. Công nhận kết quả

Cán bộ công nhận sau khi đợt kết thúc, cho sinh viên đã được điểm danh có mặt.

| Trường hợp | Số buổi ghi nhận | Lý do |
|---|---|---|
| Hoàn thành đầy đủ | Đúng mức của đợt | Không bắt buộc |
| Hoàn thành một phần | Lớn hơn 0 và thấp hơn mức của đợt, tối đa hai chữ số thập phân, ví dụ 0,5 | Bắt buộc |
| Có mặt nhưng không đủ để công nhận | 0 | Bắt buộc |
| Vắng | 0 | Không cần |

Cán bộ có thể công nhận đủ mức hàng loạt cho mọi người có mặt chưa có kết quả. Trường hợp một phần hoặc 0 buổi phải xử lý từng người trước đó. Kết quả đã công nhận không sửa trực tiếp được. Kết quả do mưa được hoàn tác theo mục 6.3. Sai sót phát hiện sau khi hoàn tất đợt được sửa bằng phiếu điều chỉnh ở mục 6.4.

### 6.2. Xử lý khi trời mưa

| Tình huống | Quy trình |
|---|---|
| **Mưa nhỏ** | Sinh viên làm việc nhẹ, sau đó được ghi nhận buổi và cho nghỉ |
| **Mưa lớn** | Sinh viên đã có mặt nhưng không thể làm việc; vẫn được chấm hoàn thành và cho ra về |

Cán bộ ghi nhận mưa từ giờ bắt đầu và trước khi hoàn tất đợt, mỗi đợt một lần. Khi đó:

- Mọi sinh viên **đã có mặt** và chưa có kết quả được công nhận đủ mức buổi của đợt, kèm lý do mưa.
- Nếu đợt chưa hết giờ, đợt **kết thúc sớm** ngay lúc đó. Người được công nhận đã check-in mà chưa check-out thì được check-out cùng lúc.
- Sinh viên chưa đến không được công nhận. Cán bộ ghi vắng cho họ.

### 6.3. Hoàn tác ghi nhận mưa

Khi ghi nhận nhầm, cán bộ hoàn tác được nếu đợt chưa hoàn tất:

- Các kết quả được công nhận do mưa và số buổi tương ứng bị gỡ. Sinh viên trở về trạng thái Đã đăng ký.
- Các check-out do kết thúc sớm bị bỏ, và đợt dùng lại giờ kết thúc dự kiến.
- Kết quả cán bộ công nhận thủ công và lượt ghi vắng được giữ nguyên.

Hệ thống từ chối hoàn tác khi một sinh viên liên quan đang có giấy xác nhận còn hiệu lực. Cán bộ phải thu hồi giấy đó trước.

### 6.4. Phiếu điều chỉnh sau khi hoàn tất đợt

Ví dụ DEMO: An có đi lao động nhưng bị ghi Vắng. Đợt đã hoàn tất nên cán bộ lập phiếu đổi Vắng thành Có mặt, từ 0 thành 1 buổi.

1. **Cán bộ A** chọn sinh viên trong đợt đã hoàn tất, nhập kết quả đúng, số buổi đúng và lý do bắt buộc. Các cán bộ khác nhận thông báo.
2. **Cán bộ B** duyệt, hoặc từ chối kèm lý do. Người lập không tự duyệt hay từ chối được phiếu của mình.
3. Khi phiếu được duyệt, hệ thống thêm một khoản cộng hoặc trừ vào sổ ghi nhận buổi và báo cho sinh viên. Khoản ghi ban đầu vẫn được giữ.

| Trạng thái phiếu | Ý nghĩa |
|---|---|
| **Chờ duyệt** | Số buổi chưa thay đổi; người lập hủy được phiếu |
| **Đã duyệt** | Số buổi đã cập nhật đúng một lần |
| **Từ chối** | Số buổi giữ nguyên, có lý do |
| **Đã hủy** | Người lập rút phiếu trước khi được xử lý |

- Phiếu phải được lập trong hạn ở mục 1.4. Mỗi lượt tham gia chỉ có một phiếu chờ duyệt.
- Số buổi mới từ 0 đến mức của đợt, tối đa hai chữ số thập phân. Vắng thì số buổi bằng 0.
- Nếu trừ buổi làm sinh viên không còn đủ mốc mà giấy xác nhận còn hiệu lực, cán bộ phải thu hồi giấy trước khi duyệt. Giấy sinh viên đã nhận không thu hồi được trên hệ thống, nên phiếu đó bị chặn cho đến khi nhóm thống nhất cách xử lý.

## 7. Số buổi, giảm lao động và giấy xác nhận

### 7.1. Sổ ghi nhận buổi

Sổ ghi nhận buổi lưu từng khoản buổi của sinh viên và là nguồn duy nhất để tính tổng. Mỗi khoản gắn với đúng một kết quả lao động hoặc một phiếu điều chỉnh, nên không khoản nào được cộng hai lần. Tổng buổi vượt mốc vẫn được giữ nguyên, ví dụ 19 hoặc 20 buổi.

Dữ liệu cũ của bản giữa kỳ tính theo giờ. Cán bộ đặt số buổi cho từng đợt cũ một lần để quy đổi; số giờ gốc vẫn được giữ để đối chiếu.

### 7.2. Giảm lao động

- **Đối tượng được xem xét:** sinh viên khó khăn đi lại do vấn đề ở chân, mắc hen suyễn hoặc dễ ngất xỉu, có giấy tờ minh chứng.
- **Cách ghi nhận:** sau khi xem giấy tờ, cán bộ nhập **số buổi phải đạt sau giảm** và **căn cứ minh chứng**. Mốc sau giảm ít nhất 1 buổi và phải thấp hơn mốc chuẩn.
- **Bảo vệ thông tin sức khỏe:** căn cứ chỉ ghi số hiệu hoặc mô tả giấy tờ, không ghi chẩn đoán. Nội dung này không được gửi cho nhà cung cấp AI.
- **Hiệu lực:** mốc mới áp dụng cho tiến độ và điều kiện cấp giấy. Số buổi đã làm giữ nguyên.
- **Thay đổi:** cán bộ có thể đổi hoặc bỏ mức giảm khi sinh viên chưa có giấy xác nhận còn hiệu lực. Mọi quyết định được lưu lịch sử gồm mức, căn cứ, người quyết định và thời điểm.

### 7.3. Giấy xác nhận hoàn thành

| Trạng thái của sinh viên | Ý nghĩa |
|---|---|
| **Chưa đủ buổi** | Tổng buổi thấp hơn số buổi phải đạt |
| **Đủ buổi, chờ cấp giấy xác nhận** | Đã đủ, chưa có giấy còn hiệu lực |
| **Đã cấp giấy, chờ nhận** | Giấy đã lập, sinh viên chưa nhận |
| **Đã nhận giấy xác nhận** | Sinh viên đã nhận và tự nộp về khoa |

1. **Cấp giấy:** cán bộ lập giấy cho sinh viên đủ buổi. Giấy lưu tổng buổi và mốc áp dụng tại thời điểm cấp. Mỗi sinh viên chỉ có một giấy còn hiệu lực, kể cả khi hai cán bộ cấp cùng lúc.
2. **In giấy:** cán bộ mở giấy để in. Bản in ghi rõ "DEMO – không có giá trị pháp lý".
3. **Nhận giấy:** sinh viên nhận từ **ngày hôm sau** ngày cấp hoặc trong tuần kế tiếp. Cán bộ ghi nhận đã nhận; hệ thống từ chối nếu ghi nhận ngay trong ngày cấp.
4. **Nộp giấy:** sinh viên tự nộp về khoa. Bước này nằm ngoài hệ thống.

**Thu hồi và cấp lại:** giấy cấp nhầm mà sinh viên chưa nhận thì cán bộ thu hồi được, bắt buộc ghi lý do. Giấy cũ được giữ để đối chiếu. Sinh viên trở về trạng thái theo tổng buổi hiện có và có thể được cấp giấy mới với số khác. Giấy đã nhận không thu hồi được trên hệ thống.

## 8. Trợ lý AI và gợi ý đợt

### 8.1. Trợ lý AI

| Sinh viên có thể hỏi | Cách trả lời |
|---|---|
| Đợt đang mở, chi tiết đợt, số chỗ còn lại | Tra dữ liệu hiện tại của hệ thống |
| Lịch đã đăng ký, số buổi đã có, số buổi còn thiếu, tình trạng giấy xác nhận | Tra dữ liệu của chính sinh viên đang đăng nhập |
| Quy trình, quy định và cách dùng hệ thống | Tra tài liệu đã nạp và dẫn nguồn; không có căn cứ thì trả lời là chưa tìm thấy thông tin kèm gợi ý câu hỏi |
| Lời chào, cảm ơn, hỏi trợ lý làm được gì | Trả lời ngắn có sẵn, không gọi mô hình |
| Đăng ký một đợt | Tạo **thẻ xác nhận**, chưa ghi đăng ký |

**Kiểm chứng câu trả lời.** Câu trả lời từ dữ liệu hệ thống chỉ được hiện khi mọi con số có trong kết quả tra cứu của lượt đó và không nhận là trợ lý đã thao tác thay sinh viên. Nếu không đạt, hệ thống hiện câu tóm tắt do máy chủ tạo cùng thẻ dữ liệu.

**Đăng ký qua trợ lý.** Thẻ xác nhận có hiệu lực 5 phút. Đăng ký chỉ được ghi khi sinh viên bấm **Xác nhận** trên thẻ; nói "đồng ý" trong hội thoại không có tác dụng. Khi bấm, hệ thống kiểm tra lại toàn bộ điều kiện ở mục 4.1. Nếu thông tin đợt đã đổi so với thẻ, sinh viên phải yêu cầu thẻ mới.

**Giới hạn:**

- Trợ lý không tự hủy đăng ký, không điểm danh và không công nhận buổi.
- Trợ lý không khẳng định số buổi cần để xét tốt nghiệp vì hệ thống không có văn bản chính thức.
- Hội thoại được lưu riêng theo sinh viên. Câu hỏi và câu trả lời được kiểm duyệt nội dung; thông tin nhạy cảm được che trước khi gửi đi.
- Khi dịch vụ AI lỗi hoặc chưa cấu hình, hệ thống báo đúng tình trạng. Các chức năng khác vẫn dùng bình thường.

### 8.2. Gợi ý đợt phù hợp

Sinh viên chọn khoảng thời gian rảnh, tối đa 90 ngày, và có thể nhập sở thích công việc. Hệ thống lọc trước các đợt mà sinh viên thực sự đăng ký được và nằm trọn trong khoảng rảnh. AI chỉ xếp hạng trong danh sách đó và trả về tối đa 3 đợt.

Khi AI không dùng được, hệ thống hiển thị danh sách lọc cơ bản và ghi rõ đó không phải kết quả xếp hạng của AI. Gợi ý không giữ suất; sinh viên vẫn đăng ký theo mục 4.1.

### 8.3. Thống kê sử dụng AI

Cán bộ xem số lượt gọi AI, số lượt lỗi và lượng token theo chức năng và khoảng ngày. Báo cáo không hiển thị nội dung hội thoại của sinh viên.

## 9. Màn hình theo vai trò

| Vai trò | Màn hình | Nội dung chính |
|---|---|---|
| **Khách** | Trang chủ | Giới thiệu, thông báo chung, hướng dẫn nhanh, hỏi đáp, đăng nhập và quên mật khẩu |
| **Sinh viên** | Tổng quan | Tiến độ số buổi, trạng thái giấy xác nhận, thông báo chung, lịch sắp tới, thông báo đợt bị hủy |
| | Đợt lao động | Tìm, lọc, xem chi tiết và đăng ký |
| | Lao động của tôi | Lịch sử đăng ký, quét mã QR, khu vực, điểm danh, kết quả kèm lý do, đánh giá của cán bộ, tự hủy |
| | Góp ý & phản hồi | Gửi góp ý chung và đọc trả lời của cán bộ |
| | Gợi ý phù hợp | Chọn thời gian rảnh và xem đợt được gợi ý |
| | Hồ sơ | Thông tin cá nhân và tổng số buổi |
| | Trợ lý AI | Hội thoại và thẻ xác nhận đăng ký |
| | Đăng ký theo lớp | Chỉ hiện với lớp phó: lập, sửa, gửi yêu cầu theo lớp; xem kết quả ghi danh và lịch sử xử lý |
| **Cán bộ** | Tổng quan | Số liệu chung, số đợt chờ xử lý kết quả, số sinh viên chờ cấp giấy |
| | Sinh viên | Cấp tài khoản, nhập từ Excel, danh mục khoa và lớp, khôi phục mật khẩu, quản lý hồ sơ, khóa tài khoản, giảm lao động, cấp giấy |
| | Đợt lao động | Tạo, sửa, xóa đợt nháp, nhân bản, mở, đóng, hoàn tất, hủy đợt, gán danh sách và gửi thông báo |
| | Yêu cầu theo lớp | Xét yêu cầu do lớp phó gửi: duyệt và tạo đợt, trả lại để chỉnh sửa hoặc từ chối; cấp và thu hồi quyền lớp phó ở trang chi tiết sinh viên |
| | Thông báo chung | Viết, sửa, ghim và gỡ tin ngắn cho mọi người |
| | Điểm danh & kết quả | Điểm danh, chiếu mã QR, phân khu vực, nghiệm thu, xử lý mưa, công nhận, loại và khôi phục sinh viên, đánh giá từng sinh viên |
| | Giấy xác nhận | Danh sách chờ cấp, chờ nhận, đã nhận; cấp, in, thu hồi, ghi nhận nhận giấy |
| | Phiếu điều chỉnh | Xem phiếu theo trạng thái; duyệt, từ chối hoặc hủy phiếu |
| | Báo cáo & thống kê | Tiến độ theo khoa, lớp, khóa; lượt tham gia theo tháng; sinh viên còn thiếu buổi; xuất Excel và PDF |
| | Nhật ký | Ai đã làm gì, lúc nào và với đối tượng nào |
| | Thống kê AI | Lượt gọi và token |
| | Góp ý & phản hồi | Xem ý kiến sinh viên, lọc theo trạng thái và trả lời riêng |
| **Sinh viên và cán bộ** | Chuông thông báo | Thông báo của riêng tài khoản; đánh dấu đã đọc |

### 9.1. Đánh giá, góp ý và phản hồi (DEMO)

- Sau khi hoàn tất đợt, cán bộ mở **Điểm danh & kết quả**, chọn **Đánh giá** ở dòng của sinh viên đã tham gia và có kết quả, kể cả kết quả 0 buổi. Cán bộ chấm từ 1 đến 5 sao và có thể viết nhận xét. Mỗi lượt tham gia chỉ được đánh giá một lần.
- Sinh viên xem đánh giá của cán bộ cạnh kết quả trong **Lao động của tôi**. Sinh viên chỉ xem được đánh giá của mình và không có quyền chấm sao.
- Sinh viên có thể gửi nhiều góp ý chung trong **Góp ý & phản hồi** mà không cần tham gia đợt nào. Góp ý chung cần có nội dung và không chấm sao.
- Cán bộ thấy họ tên và mã sinh viên của người gửi. Mỗi ý kiến được trả lời một lần. Chỉ sinh viên gửi ý kiến và cán bộ xem được nội dung. Cả hai bên có thể lọc theo trạng thái chờ phản hồi hoặc đã phản hồi.
- Nhận xét, góp ý và câu trả lời dài tối đa 1.000 ký tự mỗi nội dung. Những thao tác này không thay đổi điểm danh, kết quả hay số buổi.

### 9.2. Thông báo và nhắc lịch

Thông báo hiện ở chuông trên thanh đầu trang. Mỗi người chỉ xem và đánh dấu được thông báo của mình.

- **Sinh viên** nhận thông báo khi được gán vào đợt, đợt bị hủy, có kết quả, đủ điều kiện cấp giấy, được trả lời góp ý và khi kết quả được điều chỉnh.
- **Lớp phó** nhận thêm kết quả xét yêu cầu theo lớp và tin thành viên tự hủy.
- **Cán bộ** nhận thông báo khi có yêu cầu khôi phục mật khẩu, yêu cầu theo lớp, góp ý mới, phiếu điều chỉnh chờ duyệt và sinh viên đủ điều kiện cấp giấy.

**Nhắc lịch.** Trước giờ bắt đầu 48 giờ (DEMO), hệ thống nhắc từng sinh viên còn đăng ký, mỗi người một lần cho mỗi đợt. Lúc đó sinh viên vẫn còn một ngày để tự hủy. Người đăng ký khi còn dưới 48 giờ không được nhắc thêm. Nếu máy chủ tắt đúng lúc cần nhắc thì nhắc ngay khi chạy lại, miễn là đợt chưa bắt đầu. Nhắc lịch chỉ gửi trên web, không qua email hay SMS.

**Thông báo do cán bộ gửi.** Ở trang chi tiết đợt, cán bộ bấm **Gửi thông báo**, chọn người nhận, thêm lời nhắn nếu cần (tối đa 300 ký tự), xem trước nội dung cùng số người nhận rồi mới gửi. Tên đợt, giờ, địa điểm, số buổi và số chỗ còn lại được điền sẵn. Sinh viên bấm thông báo để mở trang đợt.

| Người nhận | Ai nhận được | Khi nào gửi được |
|---|---|---|
| **Mời đăng ký** | Sinh viên tự đăng ký được ngay lúc đó và chưa đăng ký. Có thể thu hẹp theo khoa, lớp hoặc chỉ người còn thiếu buổi | Đợt đang mở, cho tự đăng ký, còn hạn và còn chỗ |
| **Nhắn người đã đăng ký** | Sinh viên đang giữ suất | Đợt đã mở hoặc đã chốt danh sách, chưa bắt đầu |

- Lời mời bỏ qua người không đúng khoa, lớp hoặc giới tính, người trùng lịch, người bị loại khỏi đợt, người ngoài lớp đang được ưu tiên và tài khoản bị khóa.
- "Còn thiếu buổi" tính theo sổ ghi nhận buổi và mức giảm của từng người.
- Giới hạn số lần ở mục 1.4 tính chung cho cả hai loại. Hai cán bộ gửi cùng lúc thì chỉ một lượt được nhận.
- Khi mở đăng ký, cán bộ có thể đánh dấu **Báo cho sinh viên phù hợp khi mở đăng ký** để gửi lời mời ngay. Nếu không gửi được, đợt vẫn mở và hệ thống báo lý do.
- Mỗi lượt gửi được lưu kèm người gửi, thời điểm, số người nhận và ghi vào nhật ký.

**Thông báo chung.** Cán bộ đăng tin ngắn không gắn với đợt nào, ví dụ lịch nghỉ cấp giấy. Tin không gửi vào chuông của từng người.

- Mỗi tin có tiêu đề (tối đa 150 ký tự), nội dung (tối đa 1.000 ký tự) và ngày hết hạn. Tin tự ẩn khi hết ngày đó.
- Trang chủ hiện tin theo hàng ngang, bấm nút trái hoặc phải để lật từng tin; khách chưa đăng nhập cũng đọc được. Sinh viên thấy ba tin đầu ở **Tổng quan**. **Xem tất cả** mở các tin còn hạn. Tin ghim đứng trước, sau đó là tin mới nhất.
- Người đọc không thấy tên cán bộ đăng. Vì ai cũng đọc được, không ghi thông tin cá nhân của sinh viên vào tin.
- Cán bộ sửa hoặc gỡ tin trong **Thông báo chung**. Tin hết hạn hiện lại được khi sửa sang ngày mới. Tin đã gỡ không khôi phục được.
- Không có ảnh, bình luận hay chuyên mục. Trợ lý AI chưa đọc thông báo chung.

### 9.3. Nhật ký thao tác

- Nhật ký ghi thao tác của cán bộ trong bảy nhóm: đợt lao động, đăng ký, kết quả, sinh viên, giấy xác nhận, danh mục và thông báo chung.
- Mỗi dòng gồm thời điểm, người thực hiện, thao tác, đối tượng và lý do nếu có. Cán bộ lọc được theo người, nhóm và khoảng ngày.
- Nhật ký được ghi cùng lúc với thao tác. Thao tác bị từ chối hoặc không thay đổi gì thì không có dòng nào.
- Hệ thống không có chức năng sửa hay xóa nhật ký. Nhật ký không chứa mật khẩu, mã khôi phục hay nội dung trò chuyện với trợ lý.
- Mỗi cán bộ cần dùng tài khoản riêng thì nhật ký mới cho biết đúng người.

### 9.4. Báo cáo & thống kê lao động

- Cán bộ chọn năm và lọc theo khoa, lớp, khóa học. Báo cáo cho biết số sinh viên đủ buổi, còn thiếu, chưa có mốc; lượt tham gia từng tháng; tỷ lệ hoàn thành, vắng và hủy.
- Tỷ lệ chỉ tính trên đăng ký đã có kết quả cuối cùng, không tính đăng ký đang chờ.
- Danh sách sinh viên thiếu buổi ghi số buổi đã đạt, phải đạt và còn thiếu. Số liệu lấy từ sổ ghi nhận buổi và có tính mức giảm của từng người.
- Xuất Excel và PDF theo đúng bộ lọc đang chọn.

## 10. Hướng mở rộng (chưa triển khai)

Quy trình hiện tại chưa nêu các nội dung dưới đây. Đây là đề xuất của nhóm và cần được duyệt trước khi làm.

| Đề xuất | Nội dung |
|---|---|
| **Phân quyền theo phạm vi** | Tách người điểm danh, người công nhận và quyền theo đơn vị hoặc khoa |
| **Dời lịch có xác nhận lại** | Đổi lịch đợt đã có đăng ký; sinh viên xác nhận lại trong hạn, quá hạn thì trả suất |
| **Minh chứng ảnh hoặc video** | Dùng để xác nhận kết quả từ xa |
| **Quy đổi hoạt động bên ngoài** | Công nhận buổi từ hoạt động không do bộ phận phụ trách tổ chức |
| **Khoa duyệt hồ sơ trên hệ thống** | Thay cho giấy xác nhận bản cứng |

## 11. Tình huống nghiệm thu

| Mã | Tình huống | Kết quả mong đợi |
|---|---|---|
| **Tài khoản** | | |
| N01 | Khách tự đăng ký hoặc gọi API đăng ký cũ | Không tạo được tài khoản. Chỉ cán bộ có quyền cấp tài khoản sinh viên |
| N02 | Sinh viên sử dụng mã khôi phục do cán bộ cấp | Chỉ mã đúng người, còn hạn và chưa dùng mới đặt lại được mật khẩu. Phiên cũ mất hiệu lực |
| N03 | Sinh viên gọi chức năng của cán bộ | Bị từ chối |
| **Đợt lao động** | | |
| N04 | Tạo đợt 14:00–16:00 thứ Bảy | Bị từ chối, thông báo nêu đúng khung giờ dành riêng |
| N05 | Đổi lịch đợt đã có đăng ký | Bị từ chối; vẫn sửa được tên, mô tả và địa điểm |
| N06 | Hoàn tất đợt khi còn đăng ký chưa có kết quả | Bị từ chối, thông báo số đăng ký cần xử lý |
| **Đăng ký** | | |
| N07 | Hai sinh viên cùng đăng ký suất cuối | Chỉ một người được nhận |
| N08 | Đã đăng ký đợt 7:00–9:00, đăng ký tiếp đợt 8:00–10:00 / 9:00–11:00 | Bị từ chối vì trùng lịch / được nhận |
| N09 | Tự hủy khi còn đúng 24 giờ / còn 23 giờ 59 phút | Hủy được và trả suất / bị từ chối |
| N10 | Gán danh sách lớp có một sinh viên trùng lịch | Báo rõ người bị trùng; những người hợp lệ vẫn được ghi nhận |
| N11 | Sinh viên bị loại tự đăng ký lại đợt đó | Bị từ chối; đăng ký có lại khi cán bộ khôi phục |
| N12 | Hủy cả đợt trước giờ bắt đầu | Mọi đăng ký được hủy; sinh viên thấy thông báo và lý do |
| **Điểm danh và kết quả** | | |
| N13 | Check-in lúc 7:25 với đợt bắt đầu 7:00 | Lưu đúng giờ đến và đánh dấu Đến muộn; vẫn công nhận đủ buổi được |
| N14 | Đặt sinh viên thứ hai phụ trách cùng khu vực | Người mới phụ trách, người cũ thôi vai trò |
| N15 | Nghiệm thu một khu vực | Sinh viên đã check-in của khu vực được check-out; khu vực khác giữ nguyên |
| N16 | Công nhận 0,5 buổi không ghi lý do / có lý do | Bị từ chối / lưu đúng 0,5 buổi và cộng vào tổng |
| N17 | Mưa lớn lúc 7:30, một người đã check-in và một người chưa đến | Người có mặt được đủ buổi; đợt kết thúc sớm; người chưa đến được ghi vắng; hoàn tất được đợt |
| N18 | Ghi nhận mưa lần thứ hai cho cùng đợt | Bị từ chối, không cộng thêm buổi |
| N19 | Hoàn tác ghi nhận mưa khi đợt chưa hoàn tất | Số buổi do mưa bị gỡ; đợt dùng lại giờ kết thúc dự kiến |
| N20 | Hoàn tác ghi nhận mưa khi sinh viên liên quan đã có giấy | Bị từ chối cho đến khi giấy được thu hồi |
| **Giảm lao động và giấy xác nhận** | | |
| N21 | Sinh viên có 12 buổi được giảm mốc từ 18 xuống 12 | Chuyển sang chờ cấp giấy; tổng vẫn là 12 buổi |
| N22 | Hai cán bộ cùng cấp giấy cho một sinh viên | Chỉ một giấy được tạo |
| N23 | Ghi nhận nhận giấy trong ngày cấp / từ ngày hôm sau | Bị từ chối / được ghi nhận |
| N24 | Thu hồi giấy chưa nhận rồi cấp lại | Giấy cũ được giữ kèm lý do; giấy mới có số khác; chỉ một giấy còn hiệu lực |
| **Trợ lý AI** | | |
| N25 | Nhờ trợ lý đăng ký nhưng không bấm Xác nhận | Không có đăng ký nào được ghi |
| N26 | Bấm Xác nhận trên thẻ đã quá 5 phút | Bị từ chối và được hướng dẫn tạo thẻ mới |
| N27 | Hỏi quy định không có trong tài liệu | Trả lời là chưa tìm thấy thông tin, không tự đưa ra quy định |
| N28 | Tìm gợi ý khi dịch vụ AI không dùng được | Hiển thị danh sách lọc cơ bản và ghi rõ không phải kết quả AI |
| **Đánh giá và góp ý (DEMO)** | | |
| N29 | Sinh viên tự chấm sao hoặc cán bộ đánh giá lượt vắng, đã hủy, thuộc đợt khác hay đợt chưa hoàn tất | Bị từ chối |
| N30 | Cán bộ gửi hai đánh giá đồng thời cho cùng lượt tham gia | Chỉ lưu một đánh giá, đúng sinh viên đọc được, số buổi giữ nguyên |
| N31 | Sinh viên gửi góp ý chung và cán bộ trả lời | Người gửi đọc được phản hồi, sinh viên khác không thấy ý kiến hay câu trả lời |
| N32 | Hai cán bộ cùng trả lời một ý kiến | Chỉ một phản hồi được lưu, nội dung không bị ghi đè |
| **Đăng ký theo lớp** | | |
| N33 | Sinh viên chưa có quyền lớp phó lập yêu cầu, hoặc lớp phó chọn sinh viên lớp khác | Bị từ chối |
| N34 | Cấp quyền lớp phó cho người thứ hai của cùng lớp | Bị từ chối; lớp đó vẫn chỉ có một lớp phó |
| N35 | Gửi yêu cầu khi còn dưới 72 giờ trước buổi mong muốn | Bị từ chối; gửi đúng hạn thì cán bộ thấy yêu cầu và chưa có suất nào bị giữ |
| N36 | Duyệt yêu cầu có một thành viên trùng lịch | Tạo một đợt; người trùng lịch được báo kèm lý do, những người còn lại được ghi nhận |
| N37 | Hai cán bộ cùng duyệt một yêu cầu | Chỉ một đợt được tạo |
| N38 | Cán bộ trả lại không ghi lý do / có lý do | Bị từ chối / lớp phó thấy lý do, sửa và gửi lại được |
| N39 | Đợt chọn ưu tiên cùng lớp: sinh viên lớp khác đăng ký trong 12 giờ đầu / sau 12 giờ | Bị từ chối, đợt không hiện trong danh sách có thể đăng ký / được nhận nếu còn chỗ; lớp phó thấy tổng số người ngoài lớp tăng |
| N40 | Đợt chọn cùng lớp / cùng khoa / tắt bổ sung, sinh viên ngoài phạm vi tự đăng ký | Bị từ chối vì không thuộc đối tượng / không thuộc đối tượng / đợt chỉ nhận theo danh sách |
| **Hồ sơ và truy cập (DEMO)** | | |
| N41 | Khóa tài khoản sinh viên đang đăng nhập / mở khóa | Phiên cũ mất hiệu lực, không đăng nhập hay khôi phục mật khẩu được, lịch sử giữ nguyên / đăng nhập lại được |
| N42 | Gán sinh viên bị khóa vào đợt hoặc cấp quyền lớp phó cho họ | Bị từ chối kèm lý do |
| N43 | Nhập Excel 40 dòng hợp lệ / có một dòng lỗi | Tạo đủ 40 tài khoản đăng nhập được / không tạo tài khoản nào |
| N44 | Sinh viên yêu cầu OTP qua email trường đã xác minh | Mã dùng được một lần trong 5 phút; đặt lại mật khẩu xong thì phiên cũ mất hiệu lực |
| **QR và giới tính (DEMO)** | | |
| N45 | Quét QR lần đầu / quét lại / quét mã hết hạn | Ghi giờ đến / giữ giờ đầu tiên / bị từ chối |
| N46 | Sinh viên chưa đăng ký quét QR | Bị từ chối, không tạo đăng ký |
| N47 | Sinh viên nữ hoặc chưa có giới tính đăng ký đợt Chỉ nam, trên web và qua trợ lý | Bị từ chối, báo đúng lý do |
| **Nhắc lịch, nhật ký, phiếu điều chỉnh và báo cáo (DEMO)** | | |
| N48 | Đến mốc 48 giờ, hệ thống kiểm tra hai lần | Mỗi sinh viên còn đăng ký nhận đúng một lời nhắc |
| N49 | Hai cán bộ thao tác, trong đó có thao tác bị từ chối | Nhật ký ghi đúng từng người; thao tác bị từ chối không có dòng nào |
| N50 | Người lập tự duyệt phiếu / hai cán bộ cùng duyệt | Bị từ chối / số buổi chỉ đổi một lần |
| N51 | Lọc báo cáo rồi xuất dữ liệu; sinh viên gọi API báo cáo | Số liệu đúng bộ lọc / bị từ chối |
| **Thông báo do cán bộ gửi (DEMO)** | | |
| N52 | Mời đăng ký đợt Chỉ nam của một lớp | Chỉ người đăng ký được mới nhận; người đã đăng ký, bị loại, bị khóa, trùng lịch hoặc sai giới tính không nhận |
| N53 | Mời chỉ người còn thiếu buổi | Người đủ buổi không nhận, kể cả người đủ theo mốc đã giảm |
| N54 | Nhắn người đã đăng ký sau khi đóng đăng ký | Chỉ người đang giữ suất nhận; lời mời đăng ký lúc này bị từ chối |
| N55 | Hai cán bộ gửi cùng lúc / gửi lại trước 6 giờ / gửi lần thứ tư | Chỉ một lượt được gửi / bị từ chối / bị từ chối |
| N56 | Sinh viên gọi API gửi thông báo | Bị từ chối, không có dòng nhật ký |
| N57 | Xem thông báo chung vào ngày hết hạn / sang ngày hôm sau | Vẫn hiện / tự ẩn, cán bộ vẫn thấy và gia hạn được |
| N58 | Có tin ghim và nhiều tin mới hơn | Tin ghim đứng trước, còn lại theo thứ tự mới nhất |
| N59 | Khách đọc thông báo chung / sinh viên gọi API đăng, sửa, gỡ | Đọc được, không có tên người đăng / bị từ chối |
| N60 | Đăng tin thiếu nội dung hoặc ngày hết hạn đã qua / sửa tin đã gỡ | Báo lỗi ở đúng ô / báo không tìm thấy |
| N61 | Cán bộ xóa đợt nháp / sinh viên gọi API xóa | Đợt mất hẳn, nhật ký có đúng một dòng ghi tên đợt / bị từ chối |
| N62 | Xóa đợt đang mở, đã đóng, hoàn tất, đã hủy hoặc đợt nháp có dữ liệu liên quan | Bị từ chối, dữ liệu giữ nguyên |
| N63 | Một cán bộ mở đăng ký cùng lúc người khác xóa đợt nháp | Chỉ một thao tác thành công |
