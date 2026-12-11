# Đặc tả nghiệp vụ Hệ thống Quản lý và Đăng ký Lao động Sinh viên Số

Bản đặc tả mở rộng của nhóm, đi kèm [đặc tả demo giữa kỳ v1.1](DAC_TA_NGHIEP_VU_DEMO_GIUA_KY_CODEX_v1.1.md). Hai điểm mới nhất là **sinh viên phải tự hủy trước giờ bắt đầu ít nhất 24 giờ** và **ảnh hoặc video là tùy chọn**. Người tạo đợt có thể kiểm tra công việc trực tiếp rồi xác nhận hoàn thành ngay trên hệ thống.

## 1. Mục tiêu và nguyên tắc

Hệ thống quản lý quá trình từ khi đơn vị mở đợt lao động đến khi khoa xác nhận sinh viên đủ điều kiện lao động phục vụ xét tốt nghiệp.

- **Sinh viên** tìm đợt, tự đăng ký hoặc tham gia theo danh sách lớp, xem kết quả và gửi hồ sơ xác nhận.
- **Đơn vị tổ chức** quản lý đợt, sức chứa, danh sách tham gia, điểm danh và kết quả công việc.
- **Khoa** theo dõi tiến độ, duyệt hồ sơ của sinh viên mình quản lý và xử lý các trường hợp cần đối soát.
- **Đầu mối của trường** quản lý quy chế, theo dõi số liệu toàn trường và xử lý các trường hợp thuộc thẩm quyền.

**Đơn vị công nhận là buổi.** Người tạo nhập mức công nhận của từng đợt theo tính chất công việc. Ví dụ, một đợt có thể tính 1 buổi, đợt khác tính 2 hoặc 3 buổi. Giờ bắt đầu và kết thúc dùng để xếp lịch, kiểm tra trùng lịch và ghi nhận việc tham gia.

**Mốc của khóa đang xét là từ 18 buổi trở lên.** Sinh viên có 18, 19 hoặc 20 buổi đều đủ ngưỡng gửi hồ sơ. Hệ thống giữ và hiển thị tổng thực tế.

## 2. Vai trò và phân quyền

| Vai trò | Nhiệm vụ chính | Phạm vi |
|---|---|---|
| **Sinh viên** | Đăng ký, tự hủy đúng hạn, nộp minh chứng nếu cần, xem kết quả, gửi phiếu và hồ sơ xác nhận | Hồ sơ của mình |
| **Cán bộ tổ chức** | Tạo và công bố đợt, gán danh sách, dời lịch và chốt đợt | Đợt của đơn vị được giao |
| **Người điểm danh** | Ghi nhận check-in, check-out, đi muộn, về sớm và xử lý lượt ghi nhận còn thiếu | Đợt được phân công |
| **Người công nhận kết quả** | Kiểm tra phần việc, quyết định mức buổi và ghi lý do khi công nhận một phần hoặc 0 buổi | Đợt được phân công |
| **Cán bộ khoa** | Rà soát tiến độ, duyệt hồ sơ xác nhận và xử lý điều chỉnh thuộc thẩm quyền | Sinh viên do khoa quản lý |
| **Đầu mối của trường** | Quản lý quy chế, xem báo cáo và xử lý đối soát cấp trường | Toàn trường hoặc phạm vi được giao |
| **Quản trị kỹ thuật** | Quản lý tài khoản, cấp và thu hồi quyền, vận hành hệ thống | Phạm vi quản trị được giao |

Một tài khoản có thể được cấp cả năm vai trò nghiệp vụ của cán bộ. Mỗi quyền có phạm vi, người cấp và thời gian hiệu lực. Người tạo đợt có thể kiêm điểm danh và công nhận khi được giao các quyền tương ứng.

**Phạm vi tổ chức đợt và phạm vi quản lý sinh viên được lưu riêng.** Ví dụ, Đoàn trường quản lý đợt do mình tổ chức. Khoa CNTT xem được kết quả của sinh viên thuộc khoa mình tại đợt đó để xét hồ sơ.

- **Duyệt ảnh, video.** Người tạo đợt hoặc Admin được cấp quyền có thể xét duyệt.
- **Xử lý phiếu điều chỉnh.** Người tạo đợt, Admin hoặc cán bộ khoa xử lý theo phạm vi được giao. Theo phương án kiểm soát đã bàn, người lập và người duyệt phiếu là hai người khác nhau.
- **Xác nhận điều kiện lao động.** Khoa có thẩm quyền duyệt hồ sơ của sinh viên thuộc phạm vi quản lý.

## 3. Tạo và quản lý đợt lao động

### 3.1. Thông tin khi tạo đợt

Cán bộ tổ chức khai báo các thông tin sau.

- Tên đợt, đơn vị tổ chức, địa điểm và nội dung công việc.
- Giờ bắt đầu, giờ kết thúc và hạn đăng ký nếu mở cho sinh viên tự đăng ký.
- Đối tượng tham gia, sức chứa và cách nhận danh sách.
- Tiêu chí để xác định công việc đã hoàn thành.
- **Số buổi được công nhận khi hoàn thành đầy đủ.**
- Người phụ trách điểm danh và công nhận kết quả.

Đợt có thể nhận **sinh viên tự đăng ký**, **danh sách do cán bộ gán**, hoặc kết hợp cả hai.

### 3.2. Vòng đời của đợt

| Trạng thái | Ý nghĩa |
|---|---|
| **Nháp** | Đơn vị đang chuẩn bị thông tin. |
| **Mở đăng ký** | Sinh viên đủ điều kiện có thể đăng ký và giữ chỗ. |
| **Chốt danh sách** | Danh sách đã chốt và đợt đang chờ diễn ra. |
| **Đang diễn ra** | Người phụ trách ghi nhận việc tham gia. |
| **Chờ xử lý kết quả** | Đợt đã kết thúc, cán bộ đang kiểm tra phần việc, duyệt minh chứng nếu có và công nhận kết quả. |
| **Hoàn thành** | Các đăng ký đã có kết quả cuối cùng và đợt đã chốt. |
| **Đã hủy** | Đợt bị hủy. Hệ thống lưu lý do và thông báo cho người liên quan. |

Trạng thái của đợt và trạng thái của từng đăng ký được lưu riêng. Đợt đang diễn ra có thể có người đã check-in, người chưa đến và người đã hủy đúng hạn.

Sau khi có người đăng ký, lịch, mức buổi và tiêu chí đã công bố được giữ cố định. Khi cần đổi lịch, cán bộ sử dụng luồng **Dời lịch**. Sức chứa có thể điều chỉnh trong giới hạn vẫn đủ cho người đang giữ chỗ. Thay đổi đối tượng tham gia phải bảo đảm quyền lợi của các đăng ký hiện hữu.

## 4. Đăng ký, gán danh sách, hủy và dời lịch

### 4.1. Sinh viên tự đăng ký

Backend kiểm tra đợt còn mở, còn trong hạn, còn chỗ, sinh viên thuộc đúng đối tượng, chưa có đăng ký hiệu lực trong cùng đợt và lịch cá nhân phù hợp.

Hệ thống kiểm tra và giữ chỗ trong cùng một giao dịch. Nếu hai sinh viên cùng đăng ký suất cuối, chỉ một người giữ được suất. Đăng ký trên web và qua AI dùng chung các quy tắc này.

### 4.2. Gán danh sách cho đợt theo lớp hoặc đợt đột xuất

1. Lớp gom danh sách trong nhóm. Các bạn còn thiếu buổi và muốn đi theo lớp gửi tên hoặc mã số sinh viên cho người tổng hợp.
2. Cán bộ tổ chức chọn sinh viên theo mã số và xác nhận danh sách trên web trước khi đợt bắt đầu.
3. Hệ thống kiểm tra từng người về đối tượng tham gia, đăng ký trùng, lịch cá nhân và sức chứa. Trường hợp lỗi được hiển thị theo từng sinh viên để cán bộ xử lý.
4. Sinh viên được gán thành công thấy đợt trong mục **Lao động của tôi**. Suất gán trực tiếp và suất tự đăng ký cùng tính vào sức chứa của đợt.

Người tổng hợp trong lớp chuẩn bị danh sách. Thao tác ghi danh có hiệu lực khi cán bộ tổ chức xác nhận trên hệ thống.

### 4.3. Nhiều đợt cùng khung giờ

Trường có thể tổ chức đồng thời đợt dọn khuôn viên, đợt hỗ trợ thư viện và đợt chuẩn bị hội trường từ 7 giờ đến 9 giờ. **Trùng lịch được kiểm tra theo từng sinh viên**, cả khi tự đăng ký và khi được cán bộ gán danh sách.

Nếu A đã đăng ký dọn khuôn viên từ 7 giờ đến 9 giờ, hệ thống báo trùng khi A đăng ký vào đợt thư viện cùng giờ. B vẫn có thể đăng ký đợt thư viện. Hai đợt từ 7 giờ đến 9 giờ và từ 9 giờ đến 11 giờ được xem là liền nhau.

### 4.4. Tự hủy trước giờ bắt đầu ít nhất 24 giờ

Sinh viên có thể tự hủy khi **còn ít nhất 24 giờ trước giờ bắt đầu đợt**. Ví dụ, đợt bắt đầu lúc **8 giờ sáng thứ Bảy** thì hạn tự hủy là **8 giờ sáng thứ Sáu**. Sau mốc này, thao tác **Tự hủy** hết hiệu lực.

Khi hủy thành công, hệ thống trả suất và lưu lịch sử. Sinh viên có thể đăng ký lại nếu đợt còn mở, còn chỗ và đáp ứng điều kiện. Khi đợt diễn ra, người phụ trách ghi nhận tình trạng tham gia thực tế qua điểm danh.

### 4.5. Dời lịch đã có người đăng ký

1. Cán bộ nhập lịch mới, lý do và hạn xác nhận lại. Hệ thống lưu lịch cũ và thông báo cho sinh viên.
2. Đăng ký chuyển sang **Chờ xác nhận lịch mới**. Suất được giữ tạm trong thời gian chờ phản hồi.
3. Khi sinh viên đồng ý, backend kiểm tra trùng lịch theo giờ mới. Nếu lịch bị trùng, hệ thống hiển thị **Xung đột lịch** để sinh viên xử lý trước hạn.
4. Nếu sinh viên từ chối lịch mới, hệ thống trả suất ngay. **Nếu đến hết hạn mà sinh viên chưa xác nhận thành công, hệ thống trả suất và lưu lịch sử.** Nếu đợt còn mở đăng ký, người khác có thể sử dụng suất đó.

Hạn xác nhận lại áp dụng riêng khi ban tổ chức đổi lịch. Ví dụ, đợt chuyển từ sáng thứ Bảy sang chiều Chủ nhật. A xác nhận đúng hạn và giữ suất. B hết hạn phản hồi nên suất được trả.

Nếu cả đợt bị hủy, hệ thống cập nhật lịch cho người đã đăng ký và lưu lý do. Trường hợp công việc đã diễn ra một phần được xử lý theo quyết định của người có thẩm quyền.

## 5. Điểm danh, kiểm tra công việc và công nhận

### 5.1. Check-in đầu đợt và check-out cuối đợt

- **Check-in** ghi nhận sinh viên đã đến, thời điểm thực tế và người thực hiện. Sinh viên đến trễ vẫn có thể được check-in.
- **Check-out** ghi nhận thời điểm sinh viên kết thúc tham gia. Nếu thiếu một lượt, cán bộ kiểm tra và bổ sung theo tình hình thực tế.
- Người tạo đợt hoặc người được phân công có thể thực hiện hai lượt trên cùng danh sách. Việc đi muộn hoặc về sớm được xem xét cùng phần việc thực tế và tiêu chí của đợt.

Điểm danh ghi nhận **việc tham gia**. Công nhận kết quả ghi nhận **mức độ hoàn thành công việc**. Một cán bộ được giao cả hai quyền có thể thực hiện các bước trên cùng màn hình.

### 5.2. Kiểm tra trực tiếp hoặc duyệt minh chứng từ xa

| Cách xác nhận | Quy trình |
|---|---|
| **Kiểm tra trực tiếp** | Sau khi sinh viên làm xong, người tạo đợt đến kiểm tra phần việc. Nếu đạt đầy đủ, người tạo bấm **Xác nhận hoàn thành** trên hệ thống. **Ảnh hoặc video là tùy chọn.** |
| **Xác nhận từ xa** | Khi cần kiểm tra từ xa, sinh viên nộp ảnh hoặc video gắn với phần việc và đăng ký của mình. Người tạo đợt hoặc Admin xem, duyệt hoặc yêu cầu bổ sung kèm lý do. |

Ví dụ, sinh viên được giao dọn khu vực trước nhà ăn. Người tạo có thể đến xem khu vực rồi xác nhận ngay. Nếu cần kiểm tra từ xa, sinh viên có thể gửi ảnh hoặc video để người tạo đợt hoặc Admin đối chiếu với tiêu chí.

### 5.3. Công nhận đủ, một phần hoặc 0 buổi

| Kết quả | Cách xử lý |
|---|---|
| **Hoàn thành đầy đủ** | Công nhận đúng mức buổi của đợt. |
| **Hoàn thành một phần** | Người giám sát chọn mức phù hợp, có thể là **0,5 buổi**, trong giới hạn của đợt và ghi lý do. |
| **Có tham gia nhưng phần việc chưa đủ để công nhận** | Người giám sát ghi **0 buổi** và nêu lý do. |
| **Chưa đủ thông tin để kết luận** | Giữ trạng thái **Chờ xử lý** để kiểm tra điểm danh, phần việc hoặc minh chứng nếu có. |
| **Vắng** | Ghi nhận vắng và cộng 0 buổi. |

Ví dụ, đợt có mức tối đa **3 buổi**. A hoàn thành đủ nên nhận 3 buổi. B hoàn thành một phần nên người giám sát có thể công nhận 1 buổi. C làm được ít hơn nên có thể nhận 0,5 buổi hoặc 0 buổi theo kết quả thực tế. Khoản buổi chỉ được cộng sau khi cán bộ xác nhận.

## 6. Chốt đợt và điều chỉnh kết quả

Cán bộ tổ chức chốt đợt khi các đăng ký đã có kết quả cuối cùng. Sau khi chốt, sai sót được xử lý qua **phiếu điều chỉnh**. Ví dụ gồm ghi vắng nhầm, cộng thiếu, cộng thừa hoặc thu hồi buổi đã công nhận.

Phiếu lưu sinh viên, đợt, đăng ký liên quan, kết quả gốc, mức tăng hoặc giảm, lý do, căn cứ, người lập, người duyệt và thời điểm. Phiếu chỉ tác động đến tổng buổi sau khi duyệt và được áp dụng đúng một lần. Cán bộ tra lại được cả kết quả ban đầu và quyết định điều chỉnh.

## 7. Tổng buổi, dữ liệu cũ, miễn giảm và hoạt động bên ngoài

### 7.1. Nguồn tính tổng

**Sổ ghi nhận buổi** là nguồn chung cho dashboard, hồ sơ, màn hình khoa và chatbot. Tổng có hiệu lực gồm các buổi đã công nhận từ đợt lao động, các khoản quy đổi đã duyệt và chênh lệch từ phiếu điều chỉnh. Mỗi khoản liên kết về nguồn để tra cứu và tránh cộng trùng.

### 7.2. Chuyển dữ liệu cũ sang buổi

Với đợt cũ lưu theo giờ, Admin cài số buổi cho đợt để áp dụng vào các kết quả đã duyệt. Hệ thống giữ số giờ gốc để đối chiếu. Tiến độ và hồ sơ xét điều kiện lao động dùng số buổi đã được xác nhận quy đổi.

Nếu cùng một đợt có người được ghi 2 giờ và người khác được ghi 6 giờ, dữ liệu được đưa vào đối soát trước khi chốt mức quy đổi. Sai sót phát hiện sau khi đã chốt được xử lý qua phiếu điều chỉnh.

### 7.3. Phiếu miễn giảm và hoạt động bên ngoài

Sinh viên nộp **phiếu đề nghị** kèm căn cứ. Người có thẩm quyền xét duyệt và hệ thống chỉ áp dụng quyết định sau khi phiếu đã được duyệt.

- **Hoạt động bên ngoài.** Cộng số buổi đã được duyệt vào tổng của sinh viên.
- **Miễn giảm.** Áp dụng theo nội dung quyết định. Ví dụ, nếu trường giảm ngưỡng từ 18 xuống 12 thì hệ thống dùng mốc 12 khi xét cho sinh viên đó và giữ nguyên số buổi thực tế đã làm.

Phiếu có lịch sử riêng để cán bộ tra cứu và để báo cáo đợt lao động phản ánh đúng hoạt động thực tế.

## 8. Hồ sơ xác nhận đủ điều kiện lao động

### 8.1. Sinh viên gửi hồ sơ

- **17,5/18 buổi** hiển thị *Còn thiếu 0,5 buổi*.
- **18/18 buổi** hiển thị *Đủ buổi, có thể gửi hồ sơ*.
- **19/18 buổi** vẫn đủ điều kiện, với tổng thực tế là 19.

Sinh viên chủ động bấm **Gửi hồ sơ xác nhận**. Hồ sơ chuyển đến khoa đang quản lý sinh viên. Khoa có danh sách **Đủ buổi, chưa gửi hồ sơ** để rà soát theo kỳ xét.

### 8.2. Khoa duyệt hồ sơ

Cán bộ khoa xem các khoản cấu thành tổng, bao gồm kết quả từ đơn vị khác. Backend tính lại tổng có hiệu lực tại thời điểm duyệt. Khi xác nhận, hệ thống lưu sinh viên, khoa, khóa, kỳ xét, mốc áp dụng, tổng buổi, các kết quả được tính, người duyệt và ngày duyệt.

Sinh viên theo dõi các trạng thái **Chưa đủ buổi**, **Đủ buổi, chưa gửi**, **Chờ khoa duyệt**, **Yêu cầu bổ sung** và **Đã xác nhận điều kiện lao động**. Xác nhận của khoa là một đầu vào của quy trình xét tốt nghiệp.

### 8.3. Điều chỉnh sau khi khoa đã duyệt

| Tình huống | Cách xử lý |
|---|---|
| **20 buổi giảm còn 18** | Hồ sơ vẫn đủ ngưỡng. Hệ thống lưu tổng mới và lý do. |
| **19 buổi giảm còn 17** | Hồ sơ chuyển sang **Cần đối soát** để người có thẩm quyền xử lý. |
| **Hồ sơ đang đối soát được bổ sung đủ buổi** | Cán bộ xem tổng mới và lưu quyết định đối soát tiếp theo. |

Ví dụ, sinh viên có 17 buổi, được cộng thêm 2 và được khoa duyệt hồ sơ với tổng 19. Sau đó trường phát hiện 2 buổi bị ghi nhầm. Khi phiếu thu hồi được duyệt, tổng về 17 và hồ sơ chuyển sang **Cần đối soát**. Quyết định duyệt ban đầu, kết quả bị thu hồi và lý do đều tra lại được.

Nếu sinh viên chuyển khoa khi hồ sơ đang chờ duyệt, hồ sơ chuyển đến khoa mới. Hồ sơ đã duyệt giữ thông tin khoa và người đã duyệt tại thời điểm ra quyết định.

## 9. Các màn hình chính

| Người dùng | Nội dung trên web |
|---|---|
| **Sinh viên** | Tiến độ theo buổi, đợt lao động, lịch tự đăng ký hoặc được gán, tự hủy đúng hạn, thông báo dời lịch, điểm danh, minh chứng tùy chọn, kết quả, phiếu và hồ sơ xác nhận |
| **Cán bộ tổ chức** | Tạo đợt, quản lý sức chứa, gán danh sách lớp, dời lịch, theo dõi phản hồi và chốt đợt |
| **Người điểm danh và công nhận** | Danh sách được giao, check-in/check-out, kiểm tra phần việc và nhập mức buổi |
| **Người tạo đợt hoặc Admin duyệt minh chứng** | Xem ảnh hoặc video đã nộp, duyệt hoặc yêu cầu bổ sung |
| **Cán bộ khoa** | Tiến độ theo khóa, sinh viên đủ buổi chưa gửi, hồ sơ chờ duyệt và hồ sơ cần đối soát |
| **Đầu mối của trường** | Báo cáo, quy chế theo khóa và đối soát cấp trường |
| **Quản trị kỹ thuật** | Tài khoản, quyền theo phạm vi và lịch sử cấp hoặc thu hồi quyền |

## 10. Trợ lý AI và RAG

- **Tra cứu cá nhân.** Chatbot đọc lịch đã đăng ký, tổng buổi và trạng thái hồ sơ từ backend theo tài khoản đăng nhập.
- **Hỏi quy chế.** Tài liệu được chia đoạn và gắn thông tin khóa, khoa, số hiệu, thời điểm áp dụng và hiệu lực. Backend lọc đúng phạm vi trước khi tìm kiếm theo vector. Chatbot dẫn nguồn hoặc báo chưa đủ căn cứ.
- **Đăng ký qua AI.** Sinh viên xác nhận bằng thẻ có thời hạn. Backend kiểm tra lại đối tượng, sức chứa, đăng ký trùng và lịch cá nhân trước khi ghi nhận.
- **Gợi ý cá nhân hóa.** Hệ thống gợi ý đợt phù hợp theo lịch rảnh, sở thích và điều kiện tham gia. Sinh viên tự quyết định đăng ký.

## 11. Tình huống nghiệm thu chính

| Tình huống | Kết quả mong đợi |
|---|---|
| Sinh viên tự hủy khi còn đúng 24 giờ | Hủy thành công, trả suất và lưu lịch sử. |
| Sinh viên muốn tự hủy khi còn 23 giờ 59 phút | Thao tác tự hủy đã hết hạn. |
| Cán bộ gán danh sách lớp có một sinh viên trùng lịch | Báo rõ sinh viên bị trùng. Các đăng ký hợp lệ được ghi nhận trong sức chứa. |
| Hai đợt khác nhau diễn ra cùng giờ | Cả hai đợt hoạt động. Cảnh báo trùng chỉ áp dụng khi cùng một sinh viên đăng ký hai lịch chồng nhau. |
| Sinh viên không xác nhận lại sau khi đợt đổi lịch | Hết hạn phản hồi thì hệ thống trả suất và lưu lý do. |
| Sinh viên đi trễ nhưng hoàn thành đầy đủ | Lưu giờ đến thực tế. Người giám sát có thể công nhận đủ buổi. |
| Người tạo kiểm tra trực tiếp và xác nhận hoàn thành | Kết quả được ghi nhận bằng thao tác xác nhận, kể cả khi sinh viên chưa tải ảnh hoặc video. |
| Sinh viên chọn gửi video để xác nhận từ xa | Người tạo đợt hoặc Admin có thể duyệt hoặc yêu cầu bổ sung. |
| Người giám sát công nhận 0,5 buổi | Lưu đúng 0,5 buổi cùng lý do và cộng đúng vào tổng. |
| Phiếu hoạt động bên ngoài được duyệt | Tổng tăng đúng số buổi trong quyết định, một lần. |
| Sinh viên có 17,5 buổi được công nhận thêm 0,5 | Tổng đạt 18 và sinh viên có thể gửi hồ sơ lên khoa. |
| Hồ sơ đã duyệt giảm từ 19 xuống 17 | Chuyển sang **Cần đối soát**, tra được cả quyết định ban đầu và phiếu điều chỉnh. |

## Phạm vi triển khai

Nhánh `develop` chứa bản giữa kỳ với vai trò `Student` và `Admin`. Nhánh `feature/expanded-labor-workflows` triển khai hạn đăng ký riêng, tự hủy trước ít nhất 24 giờ, check-in/check-out và công nhận một phần hoặc 0 buổi sau khi kiểm tra trực tiếp. Nhánh này cũng có gán danh sách theo mã sinh viên, giới hạn khoa và lớp, tiêu chí hoàn thành và hủy cả đợt trước giờ bắt đầu. Giai đoạn hiển thị ở mục 3.2 (Chốt danh sách, Đang diễn ra, Chờ xử lý kết quả) được backend suy ra từ trạng thái lưu trữ và thời gian, không thêm trạng thái mới vào CSDL. Sinh viên thấy hạn tự hủy trước khi đăng ký và được cảnh báo nếu đăng ký trong vòng 24 giờ trước giờ bắt đầu. Sau khi đợt kết thúc, cán bộ có thể ghi vắng một lần cho các đăng ký chưa có lượt điểm danh nào để chốt đợt. Trước giờ bắt đầu, cán bộ chỉ hủy cả đợt hoặc loại từng sinh viên kèm lý do; sinh viên bị loại thấy lý do và không tự đăng ký lại đợt đó, cán bộ vẫn có thể gán lại. Từ giờ bắt đầu, cán bộ check-in, check-out với thời điểm bất kỳ trong quá khứ (phạm vi DEMO) và hủy lượt điểm danh nhập nhầm; đăng ký đã công nhận kết quả và đợt đã chốt không sửa điểm danh được. Các thao tác quản lý sử dụng quyền Admin hiện có. Phân quyền theo phạm vi, dời lịch, xử lý đợt đã diễn ra một phần, tải minh chứng, phiếu và hồ sơ gửi khoa được theo dõi theo các mục tương ứng ở trên.
