# Quản lý lao động sinh viên – Tổng hợp chức năng từ các cuộc trao đổi

> Bản rà soát tại một thời điểm, không cập nhật tiếp. QR, giới tính, nhắc lịch, nhật ký, phiếu điều chỉnh và nhiều mục khác đã được làm sau ngày này; xem đặc tả mở rộng để biết hiện trạng.

**Ngày rà soát 22/12/2026** · Đối chiếu với `main` tại `229a82e` và [đặc tả mở rộng](../DAC_TA_NGHIEP_VU_MO_RONG.md). “Đã có” nghĩa là tìm thấy phần triển khai trên nhánh này. Các đề xuất cũ cần được nhóm xem xét trước khi đưa vào phạm vi thực hiện.

## 1. Tìm lại đoạn chat ban đầu

Tìm thấy 5 phiên Codex trước phiên hiện tại có nội dung về dự án trên máy này. Bảng dưới dùng giờ Việt Nam. Hai dòng ngày 02/12 và 10/12 thuộc cùng một phiên dài bắt đầu ngày 29/11. Không có dữ liệu để xác nhận toàn bộ lịch sử trên ChatGPT web hoặc thiết bị khác.

| Thời điểm | Tên phiên hoặc dấu hiệu để tìm | Nội dung đáng xem |
|---|---|---|
| 28–29/11, lúc 15:06 ngày 29/11 | Đọc tài liệu và triển khai dự án | Prompt thiết kế từng trang, trong đó có màn hình điểm danh và giới hạn phạm vi QR |
| 29/11, lúc 16:12 | Phiên thiết kế giao diện Open Design | Thiết kế giao diện cho dự án lao động sinh viên |
| 02/12, lúc 21:57 | Phiên mở đầu bằng liên kết Open Design, tìm “gửi lại bản full sau chỉnh sửa” | Bản nghiệp vụ từng đề xuất 7 vai trò, minh chứng, phiếu điều chỉnh, duyệt hồ sơ |
| 10/12, lúc 21:28 | Cùng phiên trên, tìm “chia ra làm 4 phần” | 12 đầu việc, thay phần chatbot trong nhóm 4 bằng Q&A và để AI riêng |
| 14/12, lúc 12:13 | Kiểm tra nhánh Git trên repo | Minh chứng trên web, đối chiếu 9 chương, ý tưởng xác thực giấy hoàn thành |
| 15/12, lúc 10:42 | Thêm phần đánh giá và góp ý | 7 trang đề xuất, góp ý, hướng đánh giá từ cán bộ xuống sinh viên, tài khoản trường cấp |
| 22/12 | Kiểm tra nhánh và cập nhật main | Thử cấp giấy, phân loại việc nặng nhẹ, phân biệt khuyến nghị với giới hạn đăng ký |

## 2. Điểm danh bằng QR

Trong phiên 29/11, phần hướng dẫn thiết kế màn hình điểm danh ghi “Không thêm điểm danh hàng loạt, QR hoặc nhập số giờ tùy ý.” [Đặc tả giữa kỳ, dòng 233](../DAC_TA_NGHIEP_VU_DEMO_GIUA_KY_CODEX_v1.1.md#L233) cũng xếp QR/GPS ngoài phạm vi lúc đó. [Quy ước hiện hành](../AGENTS.md#L117) vẫn chưa cho tự mở rộng sang QR. Chưa tìm thấy đoạn chốt triển khai QR hoặc mã xử lý QR trên `main`.

**Ý tưởng để nhóm xem xét lần sau.** Cán bộ mở lượt điểm danh cho đợt đang diễn ra. Sinh viên đăng nhập, quét mã của đợt và nhận kết quả check-in. Hệ thống kiểm tra đúng đợt, đúng sinh viên đã đăng ký, hiệu lực của mã và lượt điểm danh trước đó. Cán bộ vẫn có thể ghi nhận trực tiếp nếu thiết bị không quét được. Mã có thể bị chia sẻ nên cần cân nhắc cách đối chiếu người có mặt. Vẫn giữ bước nghiệm thu và công nhận kết quả riêng. Quét mã không tự cộng buổi.

## 3. Bản phân công 12 đầu việc ngày 10/12, cập nhật theo main

| STT | Nhóm | Đầu việc từng bàn | Hiện trạng và phần còn lại |
|---|---|---|---|
| 1 | Tài khoản | Chuẩn hóa đơn vị tổ chức, khoa, lớp, khóa | **Một phần.** Hồ sơ có khoa, lớp, khóa. Chưa có bộ danh mục dùng chung để phân quyền từng đơn vị |
| 2 | Tài khoản | Một tài khoản có nhiều vai trò, lưu lịch sử cấp và thu hồi | **Chưa có.** Hiện có Student và Admin. Bản cũ đề xuất sinh viên, cán bộ tổ chức, người điểm danh, người công nhận, cán bộ khoa, đầu mối trường và quản trị kỹ thuật |
| 3 | Tài khoản | Phân quyền theo đơn vị, khoa, từng đợt | **Chưa có trên main.** Điều kiện khoa, lớp của người đăng ký hiện có mục đích khác với phạm vi quản lý của cán bộ |
| 4 | Đợt | Dời lịch đã có người đăng ký | **Đề xuất.** Giữ lịch cũ, thông báo lịch mới, yêu cầu xác nhận lại, kiểm tra trùng lịch, trả suất khi từ chối hoặc hết hạn |
| 5 | Đợt | Giai đoạn đợt và xử lý gián đoạn | **Một phần.** Đã có đang diễn ra, chờ kết quả và kết thúc sớm do mưa. Chưa có hủy giữa chừng vì lý do khác. Đặc tả hiện hành chỉ cho hủy trước giờ bắt đầu |
| 6 | Đợt | Nộp và duyệt ảnh hoặc video trên web | **Đề xuất.** Sinh viên gửi minh chứng, cán bộ duyệt hoặc yêu cầu bổ sung. Hiện nghiệm thu trực tiếp theo khu vực |
| 7 | Số buổi | Sổ ghi nhận, chuyển đổi dữ liệu giờ cũ | **Đã có phần chính.** Kết quả ghi vào sổ buổi, có cơ chế cấu hình quy đổi đợt cũ. Cần kiểm tra dữ liệu thực tế nếu có chênh lệch |
| 8 | Số buổi | Phiếu điều chỉnh sau khi chốt | **Đề xuất.** Lưu kết quả gốc, lý do, mức cộng hoặc trừ, tách người lập và người duyệt. Hoàn tác mưa hiện chỉ áp dụng trước khi chốt |
| 9 | Số buổi | Quy đổi hoạt động ngoài trường và miễn giảm | **Một phần.** Đã có giảm mốc và lịch sử quyết định. Chưa có phiếu cộng buổi hoạt động ngoài trường hoặc miễn toàn bộ |
| 10 | Khoa | Quản lý mốc theo khóa, kỳ xét và gửi hồ sơ | **Chưa có trên main.** Hiện dùng mốc DEMO và mức giảm cá nhân, sinh viên nhận giấy rồi tự nộp |
| 11 | Khoa | Duyệt và đối soát hồ sơ | **Chưa có trên main.** Kịch bản từng bàn là hồ sơ đã duyệt ở 19 buổi giảm xuống 17 khi mốc là 18, cần chuyển sang đối soát |
| 12 | Khoa | Trang hỏi đáp có tìm kiếm theo chủ đề | **Một phần.** Trang chủ có FAQ. Chưa có trang tra cứu riêng theo nhóm câu hỏi và từ khóa trên main |

**Dấu vết cần giữ lại khi phân công.** Bản lưu Git trên máy tại `9ca2943` của `Linh/faculty-review-ci` có mã cho hồ sơ khoa, quy chế và FAQ. Nhánh này không xuất hiện trong danh sách nhánh GitHub ở lần kiểm tra 22/12. Nên đối chiếu bản lưu với thành viên phụ trách trước khi giao lại các mục 10–12. Đặc tả hiện hành vẫn để khoa duyệt trực tuyến ở mục đề xuất.

## 4. Bảy trang từng đề xuất ngày 15/12

| Trang | Trạng thái tính đến 22/12 |
|---|---|
| Báo cáo và thống kê lao động | Có mã báo cáo, Excel và PDF tại `tqui-bao-cao-thong-ke-lao-dong`, commit `6133b7e`. Chưa gộp vào main. Trang thống kê AI đã có riêng |
| Chi tiết sinh viên cho cán bộ | Đã có hồ sơ, lịch sử lao động, điểm danh, đánh giá, giảm lao động và giấy xác nhận |
| Trung tâm thông báo | Đã có cho sinh viên và quản trị viên |
| Lịch lao động dạng tháng | Đã có lịch sắp tới và lịch sử. Chưa thấy màn hình lịch tháng riêng |
| Đổi mật khẩu | Đã có trên hồ sơ sinh viên. Chưa thấy giao diện đổi mật khẩu riêng cho Admin |
| Quy định lao động | Có tài liệu và hỏi đáp cơ bản. Trang quy chế riêng có trong bản lưu của Linh |
| Nhật ký hoạt động của Admin | Có lịch sử một số nghiệp vụ. Chưa thấy trang tổng hợp thao tác quản trị |

## 5. Các nội dung khác từng bàn

- **Tài khoản.** Ý tưởng tự đăng ký ngày 12/12 được thay bằng tài khoản trường cấp và quên mật khẩu ngày 15/12. Các chức năng cấp tài khoản, khôi phục và đổi mật khẩu sinh viên đã có.
- **Đánh giá và góp ý.** Đã có đánh giá của cán bộ dành cho sinh viên sau khi hoàn thành đợt. Sinh viên gửi góp ý chung và đọc phản hồi riêng. Hai luồng có mục đích khác nhau.
- **Đăng ký và thực hiện.** Đã có tự đăng ký, gán theo lớp, kiểm tra trùng lịch và sức chứa, hạn tự hủy 24 giờ, loại và khôi phục, check-in, check-out, đến muộn, phân khu vực, phụ trách nhóm, nghiệm thu, ghi vắng, xử lý mưa và công nhận đủ, một phần hoặc 0 buổi.
- **Giấy xác nhận.** Đã có xét đủ buổi, cấp, in, ghi nhận đã nhận, thu hồi và cấp lại. Việc duyệt hồ sơ trực tuyến ở khoa là luồng mở rộng riêng.
- **AI phụ trách riêng.** Đã có chatbot, truy vấn dữ liệu cá nhân, hỏi quy định có dẫn nguồn, thẻ xác nhận đăng ký, gợi ý và thống kê sử dụng. Ý tưởng cũ còn có lọc tài liệu theo khóa, khoa, thời gian hiệu lực và tra cứu hồ sơ khoa. Cần kiểm tra cảnh báo hạn tự hủy trên thẻ AI và cách hiển thị đúng mốc 24 giờ ở giao diện thường.
- **Phân loại công việc.** [Đề xuất 22/12](./de-xuat-phan-cong-lao-dong.md) mô tả mức độ công việc và nhóm khuyến khích. Ý kiến tiếp theo là cho Admin giới hạn đăng ký, làm mờ thẻ và giải thích lý do khóa. Chưa có quyết định áp dụng giới hạn theo giới tính. Hệ thống hiện không lưu giới tính.
- **Ý tưởng theo giáo trình.** Xác thực giấy hoàn thành bằng blockchain chỉ được nêu nếu giảng viên yêu cầu. Kiểm thử tải, báo cáo độ bao phủ kiểm thử, giám sát hệ thống và kiểm chứng CI/CD là đầu việc kỹ thuật. Repo đã có Dockerfile và cấu hình GitHub Actions.

## 6. Gợi ý sắp xếp cho buổi họp nhóm

1. Đối chiếu nhánh báo cáo và bản lưu phần khoa trước khi giao người viết tiếp.
2. Rà lại các luồng đã có bằng bộ tình huống N01–N32. Ưu tiên cảnh báo 24 giờ, đăng ký đồng thời và cấp giấy.
3. Chọn chức năng mở rộng theo vấn đề muốn giải quyết. Nếu mất nhiều thời gian gọi tên tại điểm tập trung, có thể đưa QR ra thảo luận. Nếu thường đổi kế hoạch hoặc cần sửa kết quả sau khi chốt, ưu tiên dời lịch hoặc phiếu điều chỉnh.

Tài liệu này tổng hợp các trao đổi và trạng thái mã nguồn. Các mục mới chỉ được đưa vào kế hoạch triển khai sau khi nhóm chốt phạm vi.
