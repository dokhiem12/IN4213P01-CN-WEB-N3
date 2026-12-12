# Đặc tả nghiệp vụ Hệ thống Quản lý và Đăng ký Lao động Sinh viên Số

Bản đặc tả mở rộng của nhóm, đã đối chiếu với tài liệu **Đặc tả quy trình đăng ký và thực hiện lao động sinh viên** (mô tả quy trình hiện tại). Mục 1–9 mô tả những gì hệ thống làm theo quy trình đó. Mục 10 gom các đề xuất của nhóm mà quy trình hiện tại chưa có. Số buổi phải đạt, điều kiện miễn giảm và chi tiết quy định cần đối chiếu với văn bản chính thức của trường; các mốc trong hệ thống đều là **DEMO**.

## 1. Đơn vị quản lý và nguyên tắc chung

- **Đơn vị phụ trách:** công tác lao động sinh viên do Phòng Thiết bị và Xây dựng cơ bản quản lý. Trong hệ thống, cán bộ của bộ phận này dùng vai trò `Admin`.
- **Hệ thống theo dõi:** dữ liệu tham gia lao động được nhập và quản lý trên hệ thống riêng của bộ phận phụ trách, không thuộc hệ thống của khoa. Khoa không đăng nhập hệ thống này; khoa nhận **giấy xác nhận hoàn thành** do sinh viên nộp.
- **Văn bản quy định:** quy định về số buổi và chính sách miễn, giảm được công khai trên trang web của trường. Chatbot chỉ trả lời theo tài liệu đã nạp và dẫn nguồn.

**Đơn vị công nhận là buổi.** Người tạo đợt nhập mức công nhận của từng đợt theo tính chất công việc, ví dụ 1, 2 hoặc 3 buổi. Giờ bắt đầu và kết thúc dùng để xếp lịch, kiểm tra trùng lịch và ghi nhận việc tham gia.

**Số buổi phải đạt.** Mô tả quy trình lấy ví dụ 18 buổi. Hệ thống dùng mốc cấu hình `Demo:RequiredSessions` (DEMO 18). Sinh viên có 18, 19 hoặc 20 buổi đều đủ; hệ thống giữ và hiển thị tổng thực tế.

## 2. Vai trò

| Vai trò | Nhiệm vụ trong quy trình | Trên hệ thống |
|---|---|---|
| **Sinh viên** | Đăng ký trực tuyến, tham gia, nhận giấy xác nhận và nộp về khoa | Tài khoản `Student`, chỉ xem dữ liệu của mình |
| **Cán bộ phụ trách lao động** | Tạo đợt, nhận đăng ký, điểm danh, phân khu vực, nghiệm thu, công nhận buổi, xét giảm lao động, cấp giấy xác nhận | Tài khoản `Admin` |
| **Lớp phó hoạt động** | Khi lớp đi theo nhóm, quản lý và kiểm tra đủ mọi nhóm của lớp; nếu khu vực còn bẩn thì ở lại tự làm | Không có tài khoản riêng; cán bộ ghi nhận kết quả nghiệm thu khu vực |
| **Khoa** | Nhận giấy xác nhận hoàn thành do sinh viên nộp | Ngoài hệ thống |

## 3. Tạo và quản lý đợt lao động

### 3.1. Thông tin khi tạo đợt

- Tên đợt, **loại công việc**, địa điểm và mô tả công việc.
- Giờ bắt đầu, giờ kết thúc và hạn đăng ký nếu mở cho sinh viên tự đăng ký.
- Đối tượng tham gia (khoa, lớp), sức chứa và cách nhận danh sách.
- Tiêu chí hoàn thành và **số buổi được công nhận khi hoàn thành đầy đủ**.

**Loại công việc** theo phạm vi công việc hiện tại:

| Loại | Ví dụ |
|---|---|
| **Vệ sinh khuôn viên, phòng ban** | Quét dọn sân, nhổ cỏ, quét dọn phòng học, phòng ban, hỗ trợ dọn dẹp khi khoa chuyển địa điểm |
| **Phục vụ sự kiện** | Hỗ trợ sự kiện của trường, khiêng bàn ghế |

Quy trình có nêu công việc nặng như khiêng bàn ghế có thể ưu tiên sinh viên nam. Hệ thống **không lưu giới tính và không lọc đăng ký theo giới tính**; cán bộ phân công việc cụ thể tại nơi tập trung.

### 3.2. Lịch dành cho đăng ký và thống kê

Chiều thứ Bảy hằng tuần, bộ phận phụ trách không tổ chức lao động để dành thời gian cho đăng ký, thống kê số buổi và lập giấy xác nhận. Hệ thống **không cho xếp đợt chồng lên 13:00–17:00 thứ Bảy** (giờ Việt Nam, khung giờ DEMO). Quy tắc áp dụng khi tạo đợt hoặc đổi lịch; đợt cũ đã nằm trong khung này vẫn sửa được thông tin khác.

Khung giờ là cấu hình triển khai (`LaborSchedule:ReservedDay`, `ReservedFrom`, `ReservedTo`), không phải quy định cố định. Đặt `ReservedDay` là `None` để tắt quy tắc. Thông báo lỗi hiển thị đúng khung đang cấu hình.

### 3.3. Vòng đời của đợt

| Giai đoạn | Ý nghĩa |
|---|---|
| **Nháp** | Đơn vị đang chuẩn bị thông tin. |
| **Mở đăng ký** | Sinh viên đủ điều kiện có thể đăng ký và giữ chỗ. |
| **Chốt danh sách** | Danh sách đã chốt và đợt đang chờ diễn ra. |
| **Đang diễn ra** | Cán bộ điểm danh, phân khu vực và nghiệm thu. |
| **Chờ xử lý kết quả** | Đợt đã kết thúc (đúng giờ hoặc sớm do mưa), cán bộ công nhận kết quả. |
| **Hoàn thành** | Các đăng ký đã có kết quả cuối cùng và đợt đã chốt. |
| **Đã hủy** | Đợt bị hủy trước giờ bắt đầu, có lý do. |

Giai đoạn hiển thị được backend suy ra từ trạng thái lưu trữ và thời gian. Từ giờ bắt đầu, cán bộ chỉ sửa được tên, mô tả và địa điểm. Lịch, loại công việc, số buổi, sức chứa, hạn đăng ký, điều kiện tham gia, cách ghi danh và tiêu chí hoàn thành bị khóa. Đợt đã hoàn tất hoặc đã hủy thì khóa toàn bộ. Sau khi có đăng ký, lịch, mức buổi và tiêu chí được giữ cố định.

## 4. Hình thức tham gia và đăng ký

### 4.1. Đi lẻ: sinh viên tự đăng ký trực tuyến

Sinh viên đăng ký qua hệ thống trực tuyến của trường, thay cho việc đăng ký qua Zalo trước đây (năm 2019). Backend kiểm tra đợt còn mở, còn trong hạn, còn chỗ, sinh viên thuộc đúng đối tượng, chưa có đăng ký hiệu lực trong cùng đợt và lịch cá nhân không trùng. Kiểm tra và giữ chỗ nằm trong cùng một giao dịch: hai sinh viên cùng đăng ký suất cuối thì chỉ một người giữ được. Đăng ký trên web và qua AI dùng chung các quy tắc này.

### 4.2. Đi theo lớp: cán bộ gán danh sách

1. Lớp gom danh sách các bạn muốn đi theo lớp; lớp có thể chia thành nhiều nhóm.
2. Cán bộ nhập mã sinh viên và xác nhận danh sách trên web trước giờ bắt đầu.
3. Hệ thống kiểm tra từng người về đối tượng, đăng ký trùng, lịch cá nhân và sức chứa; lỗi hiển thị theo từng sinh viên.
4. Suất gán và suất tự đăng ký cùng tính vào sức chứa của đợt.

### 4.3. Trùng lịch

Trùng lịch được kiểm tra theo từng sinh viên. Hai đợt cùng 7:00–9:00 vẫn hoạt động song song; chỉ báo trùng khi cùng một sinh viên đăng ký hai lịch chồng nhau. Hai đợt 7:00–9:00 và 9:00–11:00 được xem là liền nhau.

### 4.4. Hủy đăng ký và loại khỏi đợt

- **Sinh viên tự hủy** khi còn ít nhất 24 giờ trước giờ bắt đầu. Hủy thành công thì trả suất và lưu lịch sử.
- **Cán bộ loại sinh viên** trước giờ bắt đầu, bắt buộc ghi lý do. Sinh viên thấy lý do và không tự đăng ký lại đợt đó; cán bộ có thể khôi phục hoặc gán lại.
- **Hủy cả đợt** trước giờ bắt đầu, bắt buộc ghi lý do; mọi đăng ký được trả suất và sinh viên thấy lý do hủy.

## 5. Điểm danh và thực hiện buổi lao động

### 5.1. Các bước tại nơi tập trung

| Bước | Quy trình | Trên hệ thống |
|---|---|---|
| **1. Tập trung, điểm danh đầu giờ** | Sinh viên có mặt lúc 7:00; đến 7:15 vào ghi danh sách để điểm danh bước đầu | Cán bộ **check-in**. Check-in sau giờ bắt đầu quá 15 phút được đánh dấu **Đến muộn**; sinh viên đến muộn vẫn được check-in |
| **2. Phân công, nhận dụng cụ** | Sinh viên được phân khu vực làm việc và nhận dụng cụ | Cán bộ chọn sinh viên và gán **khu vực làm việc** |
| **3. Giám sát** | Với lớp đi theo nhóm, lớp phó hoạt động kiểm tra đủ mọi nhóm | Việc giám sát diễn ra ngoài hệ thống. Cán bộ có thể đánh dấu một sinh viên **phụ trách khu vực**; mỗi khu vực có tối đa một người, đặt người mới thì người cũ được bỏ. Đổi khu vực của sinh viên sẽ bỏ vai trò này |
| **4. Nghiệm thu và ra về** | Chỉ ra về khi khu vực đã sạch và kiểm tra xong; còn bẩn thì lớp phó hoạt động ở lại tự làm | Cán bộ bấm **Nghiệm thu khu vực**: mọi sinh viên đã check-in của khu vực được **check-out** cùng lúc |

Cán bộ lọc nhanh **chỉ sinh viên đến muộn** trên danh sách điểm danh. Cán bộ vẫn có thể check-in, check-out từng người với thời điểm bất kỳ trong quá khứ (phạm vi DEMO) và hủy lượt điểm danh nhập nhầm. Đăng ký đã có kết quả và đợt đã chốt không sửa điểm danh được. Điểm danh ghi nhận **việc tham gia**; chỉ khi cán bộ công nhận kết quả thì buổi mới được cộng.

### 5.2. Xử lý khi trời mưa

| Tình huống | Quy trình | Trên hệ thống |
|---|---|---|
| **Mưa nhỏ** | Sinh viên làm một số việc nhẹ, sau đó được ghi nhận buổi và cho nghỉ | Cán bộ ghi nhận **Mưa nhỏ** |
| **Mưa lớn** | Sinh viên đã có mặt tại nơi tập trung nhưng không thể làm việc vẫn được chấm hoàn thành và cho ra về | Cán bộ ghi nhận **Mưa lớn** |

Khi ghi nhận mưa (từ giờ bắt đầu, một lần cho mỗi đợt):

- Mọi sinh viên **đã có mặt** và chưa có kết quả được công nhận **đủ mức buổi của đợt**, kèm lý do theo loại mưa. Người chưa check-out được check-out tại thời điểm ghi nhận.
- Nếu đợt chưa hết giờ, đợt **kết thúc sớm** tại thời điểm đó và chuyển sang Chờ xử lý kết quả.
- Sinh viên chưa đến được xử lý như vắng (có thể dùng thao tác ghi vắng hàng loạt).

**Hoàn tác khi ghi nhận nhầm:** khi đợt chưa hoàn tất, cán bộ có thể hoàn tác ghi nhận mưa. Thao tác này xóa đúng các kết quả được công nhận do mưa và khoản buổi tương ứng trong sổ, trả các đăng ký đó về Đã đăng ký và bỏ các check-out đã ghi tại thời điểm kết thúc sớm. Đợt dùng lại giờ kết thúc dự kiến, sau đó có thể ghi nhận mưa lại. Kết quả công nhận thủ công và lượt ghi vắng được giữ nguyên; cán bộ hủy lượt điểm danh nếu cần. Hệ thống từ chối hoàn tác khi một sinh viên liên quan đã có giấy xác nhận còn hiệu lực (thu hồi giấy trước) hoặc khi đợt đã hoàn tất.

### 5.3. Công nhận kết quả

| Kết quả | Cách xử lý |
|---|---|
| **Hoàn thành đầy đủ** | Công nhận đúng mức buổi của đợt; có thể công nhận hàng loạt cho mọi người có mặt chưa có kết quả. |
| **Hoàn thành một phần** | Cán bộ chọn mức phù hợp, ví dụ 0,5 buổi, trong giới hạn của đợt và ghi lý do. |
| **Có tham gia nhưng chưa đủ để công nhận** | Ghi 0 buổi và nêu lý do. |
| **Vắng** | Ghi nhận vắng, cộng 0 buổi. |

Sau giờ kết thúc (hoặc sau khi kết thúc sớm do mưa), cán bộ ghi kết quả và hoàn tất đợt ngay cả khi đợt vẫn ở trạng thái Đang mở. Khoản buổi chỉ được cộng sau khi cán bộ xác nhận và mỗi kết quả chỉ ghi một lần.

## 6. Tổng buổi

**Sổ ghi nhận buổi** là nguồn chung cho dashboard, tiến độ, danh sách giấy xác nhận và chatbot. Mỗi khoản liên kết về đúng một nguồn và mỗi nguồn chỉ được ghi một lần. Hiện nguồn là kết quả đợt lao động. Với đợt cũ lưu theo giờ, Admin cài số buổi cho đợt để quy đổi các kết quả đã duyệt và hệ thống giữ số giờ gốc để đối chiếu.

## 7. Giảm lao động

- **Trường hợp được xem xét:** sinh viên khó khăn đi lại do vấn đề ở chân; sinh viên mắc bệnh hen suyễn, dễ ngất xỉu.
- **Điều kiện:** sinh viên nộp giấy tờ minh chứng cho bộ phận phụ trách để xác nhận tình trạng.
- **Trên hệ thống:** sau khi xem giấy tờ, cán bộ ghi **số buổi phải đạt sau giảm** (nhỏ hơn mốc chuẩn) và **căn cứ minh chứng** (số hiệu hoặc mô tả giấy tờ). Hệ thống **không lưu chẩn đoán**, và căn cứ minh chứng không được gửi cho nhà cung cấp AI. Tiến độ và điều kiện cấp giấy dùng mốc đã giảm; số buổi thực tế đã làm được giữ nguyên.
- Khi sinh viên đã được cấp giấy xác nhận còn hiệu lực, mức giảm được giữ cố định.
- Mỗi lần đặt, đổi hoặc bỏ mức giảm được lưu thành **lịch sử quyết định** (mức, căn cứ, người quyết định, thời điểm) và hiển thị trong hồ sơ sinh viên.

## 8. Cấp và nộp giấy xác nhận hoàn thành

1. Khi tổng buổi đạt số buổi phải đạt (mốc chuẩn hoặc mốc đã giảm), sinh viên chuyển sang **Đủ buổi, chờ cấp giấy** và xuất hiện trong danh sách của cán bộ.
2. Cán bộ lập **giấy xác nhận hoàn thành** (thường vào buổi chiều thứ Bảy dành cho thống kê). Hệ thống lưu số giấy (`DEMO-LD-<ngày cấp>-<mã SV>-<lần cấp>`), tổng buổi và mốc áp dụng tại thời điểm cấp, người cấp và thời điểm cấp. Mỗi sinh viên chỉ có **một giấy còn hiệu lực**; cấp đồng thời vẫn chỉ tạo một giấy. Tổng quan của cán bộ hiển thị số sinh viên đang chờ cấp giấy.
3. Sinh viên đến nhận giấy **từ ngày hôm sau** hoặc trong tuần kế tiếp. Cán bộ ghi nhận **Đã nhận giấy**; hệ thống không cho ghi nhận nhận giấy ngay trong ngày cấp.
4. Sinh viên mang giấy nộp về khoa của mình (ngoài hệ thống).

**Bản in:** cán bộ mở trang giấy xác nhận để in. Trang in ghi rõ "DEMO – không có giá trị pháp lý".

**Thu hồi và cấp lại:** giấy chưa được nhận có thể bị thu hồi khi cấp nhầm (sai thông tin, sai mốc), kèm lý do bắt buộc (tối đa 500 ký tự). Giấy bị thu hồi vẫn được lưu cùng lý do để đối chiếu và không ghi nhận nhận giấy được nữa. Sau khi thu hồi, sinh viên trở về trạng thái theo tổng buổi và cán bộ có thể cấp giấy mới với số thứ tự lần cấp tiếp theo. Giấy đã nhận không thu hồi được trên hệ thống.

Sinh viên theo dõi các trạng thái **Chưa đủ buổi**, **Đủ buổi, chờ cấp giấy xác nhận**, **Đã cấp giấy, chờ nhận** và **Đã nhận giấy xác nhận**.

## 9. Màn hình và trợ lý AI

| Người dùng | Nội dung trên web |
|---|---|
| **Sinh viên** | Tiến độ theo buổi và trạng thái giấy xác nhận, tìm và đăng ký đợt, tự hủy đúng hạn, lịch sử điểm danh, khu vực được phân, kết quả, trợ lý AI |
| **Cán bộ phụ trách** | Tạo đợt, gán danh sách lớp, điểm danh, phân khu vực và nghiệm thu, xử lý khi mưa, công nhận kết quả, giảm lao động trong hồ sơ sinh viên, danh sách giấy xác nhận |

**Trợ lý AI** đọc lịch đã đăng ký, tổng buổi, mốc phải đạt (kể cả mức giảm) và trạng thái giấy xác nhận từ backend theo tài khoản đăng nhập. Chatbot trả lời quy định theo tài liệu đã nạp và dẫn nguồn, hoặc báo chưa đủ căn cứ. Đăng ký qua AI cần sinh viên xác nhận bằng thẻ có thời hạn, và backend kiểm tra lại toàn bộ điều kiện.

## 10. Hướng mở rộng (chưa có trong quy trình hiện tại)

Các mục sau là đề xuất của nhóm. Mô tả quy trình hiện tại chưa nêu, nên hệ thống chưa triển khai:

- **Phân quyền theo phạm vi:** tách người điểm danh, người công nhận và quyền theo đơn vị hoặc khoa.
- **Dời lịch có xác nhận lại:** đổi lịch đợt đã có đăng ký, sinh viên xác nhận lại trước hạn, quá hạn thì trả suất.
- **Minh chứng ảnh hoặc video** để xác nhận từ xa.
- **Phiếu điều chỉnh sau khi chốt:** ghi vắng nhầm, cộng thiếu, cộng thừa, thu hồi buổi; người lập và người duyệt khác nhau. Phiếu sẽ thêm nguồn mới vào sổ ghi nhận buổi.
- **Hoạt động bên ngoài được quy đổi buổi.**
- **Khoa duyệt hồ sơ trên hệ thống** thay cho giấy xác nhận bản cứng.

## 11. Tình huống nghiệm thu chính

| Tình huống | Kết quả mong đợi |
|---|---|
| Sinh viên tự hủy khi còn đúng 24 giờ / còn 23 giờ 59 phút | Hủy thành công và trả suất / thao tác tự hủy đã hết hạn. |
| Cán bộ gán danh sách lớp có một sinh viên trùng lịch | Báo rõ sinh viên bị trùng; các đăng ký hợp lệ được ghi nhận trong sức chứa. |
| Cán bộ tạo đợt 14:00–16:00 thứ Bảy | Bị từ chối: chiều thứ Bảy dành cho đăng ký, thống kê và cấp giấy. |
| Sinh viên check-in lúc 7:25 với đợt bắt đầu 7:00 | Lưu giờ đến thực tế và đánh dấu Đến muộn; cán bộ vẫn có thể công nhận đủ buổi. |
| Khu vực "Sân trước nhà ăn" được nghiệm thu | Mọi sinh viên đã check-in của khu vực được check-out; khu vực khác giữ nguyên. |
| Mưa lớn lúc 7:30, có 1 sinh viên đã check-in và 1 người chưa đến | Người có mặt được công nhận đủ buổi với lý do mưa lớn; đợt kết thúc sớm; người chưa đến được ghi vắng; đợt hoàn tất được. |
| Ghi nhận mưa lần thứ hai cho cùng đợt | Bị từ chối, không cộng buổi lần nữa. |
| Cán bộ công nhận 0,5 buổi | Lưu đúng 0,5 buổi cùng lý do và cộng đúng vào tổng. |
| Sinh viên có 12 buổi, được giảm mốc từ 18 xuống 12 | Chuyển sang Đủ buổi, chờ cấp giấy; tổng thực tế vẫn là 12. |
| Hai cán bộ cùng cấp giấy cho một sinh viên | Chỉ một giấy được tạo. |
| Ghi nhận nhận giấy ngay trong ngày cấp | Bị từ chối; nhận được từ ngày hôm sau. |
| Hoàn tác ghi nhận mưa của đợt chưa chốt | Khoản buổi do mưa bị gỡ khỏi sổ, đăng ký trở về Đã đăng ký, đợt dùng lại giờ kết thúc dự kiến. |
| Hoàn tác ghi nhận mưa khi sinh viên liên quan đã có giấy | Bị từ chối cho đến khi giấy được thu hồi. |
| Thu hồi giấy chưa nhận rồi cấp lại | Giấy cũ giữ lý do thu hồi; giấy mới mang số lần cấp `-02`; luôn chỉ một giấy còn hiệu lực. |
| Đặt sinh viên thứ hai phụ trách cùng khu vực | Người mới phụ trách, người cũ được bỏ; cơ sở dữ liệu không cho hai người cùng phụ trách. |

## Phạm vi triển khai

Nhánh `feature/expanded-labor-workflows` triển khai mục 1–9. Cụ thể gồm:

- **Đăng ký:** hạn đăng ký riêng, tự hủy trước ít nhất 24 giờ, gán danh sách theo mã sinh viên, giới hạn khoa và lớp, loại khỏi đợt có lý do và khôi phục, hủy cả đợt trước giờ bắt đầu.
- **Đợt lao động:** loại công việc, khóa khung giờ dành cho thống kê (mặc định chiều thứ Bảy 13:00–17:00, cấu hình được), giai đoạn hiển thị suy ra từ trạng thái và thời gian.
- **Điểm danh:** check-in/check-out, đánh dấu và lọc người đến muộn sau 15 phút, phân khu vực, người phụ trách khu vực, nghiệm thu khu vực.
- **Kết quả:** xử lý khi mưa có kết thúc sớm và hoàn tác khi ghi nhầm, công nhận đủ, một phần hoặc 0 buổi, công nhận và ghi vắng hàng loạt.
- **Hoàn thành:** sổ ghi nhận buổi làm nguồn tổng duy nhất, giảm lao động có căn cứ minh chứng và lịch sử quyết định, cấp, in, thu hồi và cấp lại giấy xác nhận, ghi nhận nhận giấy, số sinh viên chờ cấp giấy trên tổng quan.

Các thao tác quản lý dùng quyền `Admin` hiện có. Mục 10 chưa triển khai.
