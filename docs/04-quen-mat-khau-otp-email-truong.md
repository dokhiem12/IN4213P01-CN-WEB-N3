# Quên mật khẩu sinh viên bằng OTP qua email trường

**Hệ thống Quản lý & Đăng ký Lao động Sinh viên Số · Bản nghiệp vụ ngày 24/12/2026**

**Phương án đã chọn** — Sinh viên nhập mã sinh viên, nhận mã xác thực dùng một lần (OTP) qua email trường đã xác minh, sau đó tự đặt lại mật khẩu. Cán bộ tiếp tục hỗ trợ khi sinh viên không dùng được email.

**Tình trạng** — Đây là tài liệu để nhóm triển khai. Đặc tả hiện hành ở mục 2.3 và tình huống nghiệm thu N02 mô tả luồng cán bộ cấp mã. Bản này đề xuất bổ sung luồng email và giữ N02 cho trường hợp dự phòng. Các thông số OTP là lựa chọn DEMO, chưa phải quy định chính thức của trường.

**Điều kiện trước khi triển khai** — `AGENTS.md` mục 9 đang xếp email ngoài phạm vi và đặc tả mục 2.3 ghi hệ thống chưa gửi email. Cả nhóm cần duyệt phương án này và cập nhật hai tài liệu đó trước khi viết code.

## 1. Mục tiêu

Sinh viên có thể tự lấy lại quyền truy cập tài khoản ngay cả ngoài giờ làm việc. Cán bộ chỉ cần xử lý các trường hợp sinh viên chủ động yêu cầu hỗ trợ. Giao diện chia thành từng bước để sinh viên biết lấy mã ở đâu, khi nào được gửi lại và khi nào có thể tạo mật khẩu mới.

Tài khoản vẫn do trường cấp. Phạm vi này chỉ áp dụng cho khôi phục tài khoản sinh viên. Không thêm đăng ký công khai, SMS, OTP mỗi lần đăng nhập hay khôi phục tài khoản Admin.

## 2. Phân quyền

| Người dùng | Thao tác |
|---|---|
| Sinh viên quên mật khẩu | Tại màn hình Đăng nhập, chọn Quên mật khẩu, nhập mã sinh viên, xác thực OTP và đặt mật khẩu mới. |
| Sinh viên còn đăng nhập và nhớ mật khẩu | Vào Hồ sơ → Đổi mật khẩu, nhập mật khẩu hiện tại và mật khẩu mới như trước. |
| Cán bộ | Đối chiếu email trường khi quản lý hồ sơ. Xác minh danh tính và cấp mã dự phòng khi sinh viên yêu cầu hỗ trợ. |
| Hệ thống | Chọn đúng hộp thư, gửi và kiểm tra OTP, giới hạn số lần thử, cập nhật mật khẩu và kết thúc phiên cũ. |

Sinh viên chỉ được đặt lại mật khẩu của tài khoản vừa xác thực. Cán bộ không xem được OTP gửi qua email hoặc mật khẩu của sinh viên.

## 3. Điều kiện gửi OTP

Hồ sơ hiện có trường `SchoolEmail` tùy chọn. Có địa chỉ trong hồ sơ chưa đủ để bật khôi phục qua email.

1. Đề xuất cán bộ đối chiếu cặp mã sinh viên và email với nguồn tài khoản do trường quản lý. Chỉ ghi nhận đã xác minh khi có căn cứ địa chỉ đó được cấp cho đúng sinh viên. Lưu người xác nhận và thời điểm. Hồ sơ cũ mặc định chưa xác minh.
2. Chỉ gửi tới địa chỉ đã xác minh của tài khoản sinh viên đủ điều kiện, thuộc tên miền trường được cấu hình và không gắn với nhiều sinh viên. Chưa có tên miền chính thức trong tài liệu nên không tự điền. Nếu thiếu căn cứ, dùng hỗ trợ thủ công.
3. Khi cán bộ sửa hoặc xóa email, hệ thống bỏ trạng thái xác minh và thu hồi OTP, phiên đặt lại qua địa chỉ cũ. Kiểm tra lại điều kiện trước khi gửi, khi xác thực và khi lưu mật khẩu.
4. Màn hình công khai chỉ nhận mã sinh viên. Không nhận địa chỉ thay thế, không hiển thị lại địa chỉ trong hồ sơ. Cán bộ không xem được OTP email.

## 4. Quy trình tổng thể

```mermaid
flowchart TD
    A[Quên mật khẩu] --> B[Nhập mã sinh viên]
    B --> C{Sinh viên chọn cách khôi phục}
    C -->|Email trường| D[Yêu cầu gửi OTP]
    D --> E[Nhập và xác thực OTP]
    E -->|Hợp lệ| F[Tạo mật khẩu mới]
    E -->|Chưa nhận thư hoặc mã hết hạn| D
    C -->|Nhờ cán bộ hỗ trợ| G[Gửi yêu cầu hỗ trợ]
    D -->|Không dùng được email| G
    G --> H[Cán bộ xác minh danh tính và cấp mã]
    H --> I[Nhập mã dự phòng và mật khẩu mới]
    F --> J[Lưu mật khẩu và kết thúc các phiên cũ]
    I -->|Mã hợp lệ| J
    J --> K[Đăng nhập lại bằng mật khẩu mới]
```

## 5. Giao diện và xử lý từng bước

### Bước 1. Nhập mã sinh viên

```text
Quên mật khẩu
Mã sinh viên  [ DEMO001                 ]

[ Gửi mã xác thực ]
Tôi không truy cập được email trường
← Quay lại đăng nhập
```

- Hiển thị một ô **Mã sinh viên**, nút **Gửi mã xác thực**, liên kết **Tôi không truy cập được email trường** và **Quay lại đăng nhập**.
- Nếu bỏ trống, báo “Vui lòng nhập mã sinh viên.” Khi đang gửi, tạm khóa nút để tránh nhấn lặp.
- Với mã đúng định dạng, hiển thị cùng một thông báo dù tài khoản có tồn tại hoặc đủ điều kiện nhận thư hay không.

> Nếu thông tin hợp lệ, mã xác thực sẽ được gửi đến email trường của bạn. Hãy kiểm tra cả thư mục thư rác. Nếu không nhận được mã, bạn có thể gửi lại hoặc nhờ cán bộ hỗ trợ.

Không tạo thông báo cho cán bộ chỉ vì có người bấm gửi OTP.

### Bước 2. Nhận email xác thực

Máy chủ kiểm tra điều kiện gửi, giới hạn tần suất và tạo OTP. Dưới đây là mẫu email DEMO.

**Tiêu đề** — Mã xác thực đặt lại mật khẩu | Cổng Lao động Sinh viên

> Chào bạn,
>
> Cổng Lao động Sinh viên vừa nhận được yêu cầu đặt lại mật khẩu cho tài khoản của bạn.
>
> **Mã xác thực của bạn là 048 216**
>
> Mã chỉ dùng được một lần trong **5 phút**. Hãy nhập mã trên màn hình Quên mật khẩu. Nếu đã yêu cầu gửi lại, hãy dùng mã trong thư mới nhất.
>
> Vui lòng không chia sẻ mã này với bất kỳ ai, kể cả người tự xưng là cán bộ hỗ trợ.
>
> Nếu bạn không yêu cầu đặt lại mật khẩu, hãy bỏ qua thư này. Mật khẩu của bạn vẫn giữ nguyên.

Mã trên chỉ minh họa giao diện. Thư thật dùng mã sinh ngẫu nhiên cho từng yêu cầu.

### Bước 3. Xác thực OTP

```text
Xác thực tài khoản
[ 0 ] [ 4 ] [ 8 ] [ 2 ] [ 1 ] [ 6 ]
Mã hết hạn sau 04:59

[ Xác nhận ]
Gửi lại mã sau 60 giây
Nhờ cán bộ hỗ trợ · Sửa mã sinh viên
```

- Hiển thị **Nhập mã gồm 6 chữ số**, thời hạn 5 phút, nút **Xác nhận**, **Gửi lại mã sau 60 giây**, **Sửa mã sinh viên** và **Nhờ cán bộ hỗ trợ**.
- Cho phép dán cả mã, nhập số 0 ở đầu, thao tác bằng bàn phím và dùng bàn phím số trên điện thoại. Nếu chia thành sáu ô, tự chuyển ô khi nhập và quay lại khi xóa.
- Gửi lại thành công sẽ thay thế OTP cũ. Khi có nhiều thư, dùng mã mới nhất. Thời gian trên giao diện chỉ để hướng dẫn, máy chủ quyết định hiệu lực.
- Nếu mã không hợp lệ, thông báo “Mã xác thực không đúng hoặc đã hết hạn. Vui lòng kiểm tra mã mới nhất hoặc yêu cầu mã mới.”
- Khi xác thực đúng, máy chủ tiêu thụ OTP và cấp quyền đặt lại mật khẩu dùng một lần, có hiệu lực 5 phút. Quyền này chỉ áp dụng cho tài khoản vừa xác thực và không dùng để truy cập hồ sơ.

### Bước 4. Tạo mật khẩu mới

```text
Tạo mật khẩu mới
Mật khẩu mới            [ •••••••••••• ]  Hiện
Nhập lại mật khẩu mới   [ •••••••••••• ]  Hiện

✓ Từ 6 đến 256 ký tự
✓ Mật khẩu nhập lại trùng khớp
[ Đặt lại mật khẩu ]
```

- Hiển thị **Mật khẩu mới**, **Nhập lại mật khẩu mới**, nút hiện/ẩn cho từng ô và nút **Đặt lại mật khẩu**.
- Mật khẩu dài 6–256 ký tự, áp dụng chung cho cấp tài khoản, đổi mật khẩu và đặt lại mật khẩu. Không chấp nhận chuỗi toàn khoảng trắng. Hai ô phải trùng nhau.
- **Đề xuất thêm:** vì mức 6 ký tự dễ đoán, từ chối các mật khẩu quá phổ biến như `123456` và mật khẩu trùng mã sinh viên hoặc tên đăng nhập.
- Mức 6 ký tự là quy định mới, code chưa áp dụng. Trên `main` ngày 24/12/2026, cấp tài khoản và đặt lại mật khẩu yêu cầu từ 12 ký tự, còn đổi mật khẩu yêu cầu từ 8 ký tự gồm chữ hoa, chữ thường và số. Khi triển khai cần sửa đồng bộ cả ba luồng, giao diện, test và đặc tả mục 2.2, 2.3.
- Nếu nhập lại sai, giữ nguyên bước hiện tại và báo “Mật khẩu nhập lại chưa khớp.” Nếu quyền đặt lại hết hạn, yêu cầu xác thực lại.
- Máy chủ kiểm tra quyền, băm mật khẩu, tăng `SessionVersion` và thu hồi toàn bộ mã, quyền đặt lại, yêu cầu hỗ trợ còn tồn tại của tài khoản trong cùng giao dịch. Hai lần gửi đồng thời chỉ một lần được ghi nhận.

Có thể bổ sung thanh đánh giá độ mạnh mật khẩu để hướng dẫn sinh viên khi nhập.

### Bước 5. Hoàn tất

> **Đặt lại mật khẩu thành công.** Các phiên đăng nhập trước đó đã kết thúc. Hãy đăng nhập bằng tên tài khoản được cấp và mật khẩu mới.

Chỉ hiển thị sau khi lưu thành công. Nút **Đăng nhập ngay** mở màn hình đăng nhập. Không tự đăng nhập. Gửi thư thông báo thay đổi nếu còn địa chỉ đã xác minh, không kèm mật khẩu hoặc OTP. Lỗi gửi thư thông báo sau khi lưu không làm thay đổi kết quả đặt lại.

## 6. Gửi lại OTP

1. Sinh viên chọn **Gửi lại mã** khi hết thời gian chờ.
2. Máy chủ kiểm tra giới hạn theo tài khoản và IP, kiểm tra lại địa chỉ nhận rồi tạo mã mới.
3. Khi dịch vụ thư chấp nhận lần gửi mới, hệ thống kích hoạt mã mới và thu hồi mã cũ trong cùng giao dịch. Việc dịch vụ chấp nhận gửi chưa chứng minh thư đã đến hộp thư.
4. Nếu lần gửi thất bại, giữ nguyên mã cũ còn hạn. Giao diện hướng dẫn gửi lại hoặc nhờ cán bộ hỗ trợ.

## 7. Hỗ trợ khi không dùng được email

Áp dụng khi chưa có email, email chưa xác minh, mất quyền truy cập, thư không đến hoặc dịch vụ gửi thư gián đoạn.

```text
Hỗ trợ khôi phục mật khẩu
Mã sinh viên  [ DEMO001                 ]

[ Gửi yêu cầu hỗ trợ ]
Tôi đã có mã của cán bộ
← Quay lại xác thực email
```

1. Sinh viên chọn **Nhờ cán bộ hỗ trợ**, kiểm tra mã sinh viên rồi bấm **Gửi yêu cầu hỗ trợ**. Có thể chọn **Tôi đã có mã của cán bộ** nếu đã nhận mã.
2. Hệ thống trả thông báo chung và chỉ duy trì một yêu cầu hỗ trợ đang mở cho mỗi sinh viên. Gửi lặp không tạo thông báo trùng và không hủy mã còn hiệu lực. **Việc cần làm:** hiện mỗi lần sinh viên gửi, cán bộ vẫn nhận thêm một thông báo.
3. Cán bộ vào **Sinh viên → Khôi phục mật khẩu**, đối chiếu hồ sơ và xác minh danh tính qua kênh chính thức của trường trước khi cấp mã. Có thể hủy yêu cầu hoặc cấp lại khi mã hết hạn.
4. Mã dự phòng hiện có gồm 32 ký tự, hiệu lực 15 phút, dùng một lần. Cán bộ chỉ thấy mã lúc cấp và chuyển riêng cho sinh viên. Sinh viên nhập mã sinh viên, mã dự phòng và mật khẩu mới tại **Tôi đã có mã của cán bộ**.
5. Đề xuất giữ tối đa một phương thức xác thực có hiệu lực cho mỗi tài khoản. Yêu cầu hỗ trợ đang chờ không hủy OTP. Khi cán bộ thực sự cấp mã, thu hồi OTP và quyền đặt lại qua email. Trong thời hạn mã cán bộ, yêu cầu OTP công khai không thể hủy mã đó. Đặt lại thành công qua bất kỳ kênh nào cũng kết thúc các yêu cầu còn lại.

## 8. Quy tắc bảo mật

| Quy tắc | Đề xuất DEMO |
|---|---|
| OTP email | 6 chữ số ngẫu nhiên, dùng một lần, hết hạn sau 5 phút từ lúc cấp |
| Gửi lại | Tối thiểu 60 giây giữa hai lần cấp, tối đa 5 lần cấp trong 1 giờ cho mỗi tài khoản, tính cả lần đầu |
| Nhập sai | Tối đa 5 lần mỗi OTP. Lần sai thứ 5 làm mất hiệu lực mã, không khóa đăng nhập bình thường |
| Quyền đặt lại sau xác thực | 5 phút, dùng một lần, gắn với đúng tài khoản và mục đích |
| Mã dự phòng của cán bộ | Giữ 32 ký tự, 15 phút, dùng một lần |
| Hạn theo IP | Giới hạn chính tính theo tài khoản như các dòng trên. Hạn theo IP chỉ để chặn gửi hàng loạt, đề xuất 60 yêu cầu/phút/IP trên từng API OTP mới để một lớp 40 người dùng chung Wi-Fi không bị chặn. Các API khôi phục cũ đang giới hạn 6 yêu cầu/phút/IP, cần xem lại theo cùng nguyên tắc |

**Bảo vệ mã.** Sinh OTP bằng bộ sinh số ngẫu nhiên an toàn. Đề xuất lưu giá trị kiểm chứng có khóa bí mật riêng của máy chủ, gắn với yêu cầu và tài khoản. Không lưu OTP nguyên văn. Quyền đặt lại là chuỗi ngẫu nhiên chỉ giữ tạm trong bộ nhớ giao diện, không lưu ở URL hoặc localStorage. Không ghi OTP, mật khẩu, token, địa chỉ đầy đủ hay bí mật SMTP vào log. Phản hồi yêu cầu gửi mã cần có nội dung và thời gian xử lý tương đồng giữa các tài khoản. Kết quả gửi thư đến muộn không được kích hoạt lại mã đã bị thay thế hoặc thu hồi.

Tham khảo [OWASP về khôi phục mật khẩu](https://cheatsheetseries.owasp.org/cheatsheets/Forgot_Password_Cheat_Sheet.html) và [OWASP về quản lý OTP](https://cheatsheetseries.owasp.org/cheatsheets/Multifactor_Authentication_Cheat_Sheet.html#one-time-password-otp-handling-and-storage). Các ngưỡng DEMO trong mục 8 do nhóm cân nhắc khi triển khai.

## 9. Xử lý ngoại lệ

- **Chưa nhận thư** — Hướng dẫn kiểm tra thư rác, kiểm tra mã sinh viên, chờ gửi lại hoặc nhờ cán bộ hỗ trợ. Không mặc định thư đã đến hộp thư chỉ vì API nhận yêu cầu.
- **Gửi quá sớm hoặc quá hạn mức tài khoản** — Không cấp mã mới, không hủy mã đang dùng. Giữ phản hồi công khai thống nhất. Khi vượt hạn mức IP, trả `429` kèm thời gian chờ.
- **Dịch vụ thư lỗi** — Nếu lỗi chung đã xác định, thông báo cho tất cả người dùng “Tạm thời chưa thể gửi email. Vui lòng thử lại sau hoặc nhờ cán bộ hỗ trợ.” Lỗi giao thư riêng được ghi nhận nội bộ. Không kích hoạt mã gửi thất bại và không hủy mã cũ còn hạn khi lần gửi mới thất bại.
- **Mã đã dùng, sai tài khoản hoặc hết hạn** — Từ chối, không đổi mật khẩu. OTP đã xác thực không dùng lại được kể cả khi sinh viên đóng trình duyệt.
- **Đổi mật khẩu trong hồ sơ khi có yêu cầu khôi phục** — Thu hồi mã và quyền đặt lại đang tồn tại để tránh ghi đè mật khẩu vừa đổi.
- **Mất kết nối** — Hiển thị “Không thể kết nối đến máy chủ. Vui lòng thử lại.” Không báo thành công khi chưa nhận được kết quả.

## 10. Công nghệ và cấu hình

| Thành phần | Công nghệ |
|---|---|
| Backend | ASP.NET Core 10 Web API, C# |
| Frontend | Next.js, React, TypeScript, Tailwind CSS, shadcn/ui |
| Lưu trữ | PostgreSQL, EF Core 10, Npgsql |
| Gửi email | Đề xuất MailKit qua SMTP. Có thể dùng Gmail SMTP cho DEMO nếu tài khoản hỗ trợ. |
| Giới hạn yêu cầu | ASP.NET Core Rate Limiting |
| Kiểm thử | xUnit, PostgreSQL thật, Playwright |

**Điều kiện chạy thử.** Chuẩn bị nguồn đối chiếu email trường, tên miền được phép, tài khoản gửi thư thử nghiệm, máy chủ SMTP hỗ trợ kết nối bảo mật và hộp thư DEMO nhận được thư. Chỉ cấu hình bí mật ở backend. Chưa có dịch vụ gửi thư thì giữ hỗ trợ thủ công và báo đúng trạng thái. Có thể dùng hộp thư kiểm thử cho phát triển, ghi rõ khi chưa xác minh được phát thư thật.

## 11. Hợp đồng API đề xuất

Ba API mới tách riêng khỏi API cấp mã thủ công để ứng dụng cũ tiếp tục hoạt động. Chỉ truyền dữ liệu nhạy cảm trong nội dung yêu cầu qua HTTPS.

| API | Dữ liệu chính | Kết quả |
|---|---|---|
| `POST /api/auth/password-recovery/email/request` | `studentCode` | `202` cho yêu cầu đúng định dạng, dùng chung cho gửi lần đầu và gửi lại. Không tiết lộ địa chỉ hoặc trạng thái tài khoản. |
| `POST /api/auth/password-recovery/email/verify` | `studentCode`, `otp` dạng chuỗi | `200` trả `resetToken`, `expiresAt` khi đúng. Lỗi mã dùng thông báo chung. |
| `POST /api/auth/password-recovery/email/complete` | `resetToken`, `newPassword` | `204` sau khi lưu thành công. Máy chủ xác định tài khoản từ quyền đã cấp. |
| `POST /api/auth/forgot-password` | `studentCode` | Giữ API yêu cầu cán bộ hỗ trợ, `202`. |
| `POST /api/auth/reset-password` | `studentCode`, `code`, `newPassword` | Giữ API dùng mã cán bộ, `204`. |
| `POST /api/auth/change-password` | `currentPassword`, `newPassword` | Giữ luồng sinh viên đã đăng nhập, yêu cầu JWT. |

Giữ nhóm API quản trị `GET /api/admin/password-resets`, `POST /api/admin/password-resets/{id}/issue` và `DELETE /api/admin/password-resets/{id}` cho Admin. Các lỗi nhập liệu trả `400` theo ProblemDetails. Lỗi dịch vụ chung có thể trả `503` độc lập với mã sinh viên. Không trả chi tiết SMTP hoặc lỗi nội bộ.

### Ví dụ dữ liệu DEMO

**Gửi hoặc gửi lại** qua `POST /api/auth/password-recovery/email/request`

```json
{
  "studentCode": "DEMO001"
}
```

**Xác thực** qua `POST /api/auth/password-recovery/email/verify`. Truyền OTP dạng chuỗi để giữ số 0 ở đầu.

```json
{
  "studentCode": "DEMO001",
  "otp": "048216"
}
```

Phản hồi khi xác thực thành công

```json
{
  "resetToken": "<temporary-reset-token>",
  "expiresAt": "2026-12-24T15:05:00Z"
}
```

**Đặt lại mật khẩu** qua `POST /api/auth/password-recovery/email/complete`

```json
{
  "resetToken": "<temporary-reset-token>",
  "newPassword": "<new-password>"
}
```

## 12. Thiết kế dữ liệu dự kiến

**Dữ liệu dự kiến.** Thêm thông tin xác minh email gắn với đúng địa chỉ. Phân biệt yêu cầu hỗ trợ với mã đang hoạt động. Lưu tham chiếu tài khoản, phương thức, phiên bản, giá trị kiểm chứng mã, hạn dùng, số lần sai, thời điểm được gửi lại, trạng thái thu hồi hoặc đã dùng và giá trị kiểm chứng quyền đặt lại. Giữ dữ liệu cũ và không tự xác minh hàng loạt.

| Trường dự kiến | Kiểu | Ý nghĩa |
|---|---|---|
| `Id`, `StudentId` | UUID | Yêu cầu và sinh viên tương ứng |
| `RecoveryMethod` | Enum | OTP email hoặc mã do cán bộ cấp |
| `OtpHash` | String | Giá trị kiểm chứng OTP có khóa bí mật |
| `OtpExpiresAt` | DateTimeOffset | Hạn sử dụng OTP |
| `FailedAttempts` | Integer | Số lần nhập sai mã hiện tại |
| `LastSentAt` | DateTimeOffset | Thời điểm gửi gần nhất |
| `SendCount`, `SendWindowStartedAt` | Integer, DateTimeOffset | Số lần cấp và thời điểm bắt đầu khoảng giới hạn |
| `VerifiedAt` | DateTimeOffset | Thời điểm xác thực OTP thành công |
| `ResetTokenHash` | String | Giá trị kiểm chứng quyền đặt lại mật khẩu |
| `ResetTokenExpiresAt` | DateTimeOffset | Hạn sử dụng quyền đặt lại |
| `UsedAt`, `RevokedAt` | DateTimeOffset | Thời điểm sử dụng hoặc thu hồi |

Trong hồ sơ sinh viên, giữ `SchoolEmail` và đề xuất bổ sung `SchoolEmailVerifiedAt` cùng `SchoolEmailVerifiedBy` để lưu thời điểm và cán bộ xác minh. Các trường phản ánh sự kiện chưa xảy ra có thể để trống. Đối chiếu schema hiện có trước khi tạo migration để tránh trùng dữ liệu.

## 13. Phân chia công việc triển khai

| Thành phần | Công việc dự kiến |
|---|---|
| Domain | Quản lý hạn dùng, số lần thử, phiên bản mã, trạng thái đã xác thực, đã dùng và bị thu hồi. |
| Application / Identity | Điều phối gửi, kiểm tra OTP, đặt lại và thu hồi phiên. Dùng chung nghiệp vụ cập nhật mật khẩu giữa hai kênh. Định nghĩa cổng gửi thư và dùng đồng hồ có thể kiểm thử. |
| Infrastructure | Lưu dữ liệu bằng EF Core và PostgreSQL. Gửi thư qua bộ điều hợp SMTP, có thể dùng MailKit sau khi kiểm tra tương thích. Bảo vệ cập nhật đồng thời bằng giao dịch và ràng buộc phù hợp. |
| WebAPI | Thêm ba API, giới hạn tần suất, kiểm tra quyền, chuẩn hóa lỗi và cập nhật OpenAPI. |
| Frontend | Mở rộng `password-recovery.tsx` thành từng bước, giữ giao diện cấp mã tại `password-resets.tsx`. Hỗ trợ điện thoại, bàn phím, trạng thái đang xử lý và lỗi. |
| Kiểm thử | Kiểm thử nghiệp vụ, tích hợp PostgreSQL, E2E và phát thư tới hộp thư DEMO. |

## 14. Kịch bản nghiệm thu dự kiến

| Mã | Thao tác | Kết quả mong đợi |
|---|---|---|
| OTP01 | Nhập mã sinh viên có email đã xác minh | Hộp thư đúng nhận được OTP. Không phát sinh yêu cầu cho cán bộ. |
| OTP02 | Dùng mã không tồn tại, thiếu email, email trùng hoặc chưa xác minh | Cùng phản hồi công khai, không gửi OTP đến địa chỉ không đủ điều kiện. |
| OTP03 | Gửi lại trước 60 giây, rồi gửi lại khi đủ hạn | Lần sớm không thay mã. Khi cấp mã mới thành công chỉ mã mới có hiệu lực. |
| OTP04 | Nhập mã sai 5 lần, dùng mã đúng sau đó hoặc nhập đúng thời điểm hết hạn | Từ chối mã. Đăng nhập bình thường không bị khóa. |
| OTP05 | Dùng OTP của sinh viên khác hoặc dùng lại OTP vừa xác thực | Từ chối, không cấp thêm quyền đặt lại. |
| OTP06 | Đặt mật khẩu dài 5, 6, 256, 257 ký tự hoặc xác nhận sai | Chỉ chấp nhận giá trị hợp lệ trong khoảng 6–256 với hai ô trùng khớp. |
| OTP07 | Đặt lại thành công, thử dùng JWT cũ, mật khẩu cũ và mật khẩu mới khác mật khẩu cũ | Phiên cũ mất hiệu lực, mật khẩu cũ bị từ chối và mật khẩu mới đăng nhập được. |
| OTP08 | Gửi đồng thời hai yêu cầu xác thực hoặc hoàn tất với cùng mã hoặc quyền | Mỗi bước chỉ thành công một lần. Kiểm thử bằng PostgreSQL thật. |
| OTP09 | Sửa email hoặc đổi mật khẩu trong hồ sơ khi còn OTP hoặc quyền đặt lại | Mã và quyền cũ không còn dùng được. Email mới phải xác minh lại. |
| OTP10 | Lỗi SMTP, thư đến trễ, vượt hạn mức hoặc yêu cầu gửi lặp | Không báo giao thư thành công giả, không làm sống lại mã hết hạn, vẫn có đường hỗ trợ. |
| OTP11 | Xin hỗ trợ, cấp hoặc hủy mã, thử hai phương thức cùng lúc | Giữ N02. Không có hai mã cùng hiệu lực. Sinh viên không thể gọi chức năng quản trị. |
| OTP12 | Dán mã bắt đầu bằng 0 trên điện thoại và thao tác bằng bàn phím | Giữ đủ 6 chữ số, thấy thông báo lỗi và hoàn thành được toàn bộ luồng. |
| OTP13 | Quyền đặt lại quá hạn hoặc dùng để gọi API hồ sơ | Bị từ chối. Không cấp phiên đăng nhập từ bước xác thực OTP. |

## 15. Kịch bản trình bày trên lớp

### Khôi phục bằng email trường

1. Chuẩn bị tài khoản DEMO có email đã xác minh, một hộp thư thử nghiệm và một phiên đăng nhập cũ trên trình duyệt khác.
2. Chọn Quên mật khẩu, nhập mã sinh viên và mở thư nhận được. Nhập sai một lần rồi dán đúng OTP.
3. Đặt mật khẩu mới, đăng nhập lại và kiểm tra trình duyệt cũ bị yêu cầu đăng nhập.

### Khôi phục qua cán bộ

1. Dùng tài khoản DEMO thứ hai, chọn **Nhờ cán bộ hỗ trợ** rồi gửi yêu cầu.
2. Mở danh sách yêu cầu bằng tài khoản Admin, xác minh danh tính và cấp mã dự phòng.
3. Chọn **Tôi đã có mã của cán bộ**, đặt lại mật khẩu và đăng nhập bằng mật khẩu mới.

Khi báo cáo, phân biệt rõ kết quả thử với hộp thư thật và kết quả dùng công cụ giả lập.

## 16. Tổng kết phương án

Sinh viên chủ động khôi phục mật khẩu bằng OTP qua email trường đã xác minh. Cán bộ tiếp tục cấp mã dự phòng khi cần. Luồng đổi mật khẩu trong hồ sơ vẫn yêu cầu mật khẩu hiện tại.

**Căn cứ đối chiếu** — Nhánh `feature/student-garden-dashboard`, commit `e185ed1`. Tham chiếu [đặc tả nghiệp vụ mở rộng](../DAC_TA_NGHIEP_VU_MO_RONG.md) mục 2.2, 2.3, 9, N02, [README](../README.md) phần khôi phục mật khẩu, `PasswordResetService.cs`, `IdentityService.cs` và `ApiControllers.cs`. Đây là bản soạn nghiệp vụ. Các ca trên chưa được chạy để nghiệm thu OTP email.
