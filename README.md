# Hệ thống Quản lý & Đăng ký Lao động Sinh viên Số

Bài tập lớn môn Công nghệ Web, theo [đặc tả nghiệp vụ mở rộng](DAC_TA_NGHIEP_VU_MO_RONG.md). Đặc tả v1.1 là bản demo giữa kỳ. Dữ liệu seed và tài liệu kiến thức đều là DEMO.

## Hiện trạng

Backend gồm bốn project Domain, Application, Infrastructure, WebAPI, target net10.0. Frontend dùng Next.js 16.4.6 App Router, React 19, TypeScript, Tailwind và Button theo cấu trúc shadcn/ui. PostgreSQL 17 và pgvector 0.8.1 chạy trong Docker Compose.

Đã có API và giao diện đăng nhập, quản lý sinh viên, quản lý đợt, đăng ký, điểm danh, công nhận buổi, điểm danh QR, nhập sinh viên từ Excel, khóa tài khoản, giấy xác nhận, phiếu điều chỉnh, nhắc lịch, nhật ký, báo cáo, dashboard và hội thoại AI. Migration, seed và các test nằm trong repo. Bảng bằng chứng và việc còn lại nằm trong [verification.md](docs/verification.md).

### Luồng đăng ký và công nhận của bài tập lớn

- Admin có thể đặt **Hạn đăng ký** trên form tạo hoặc sửa đợt. Để trống thì đợt nhận đăng ký đến trước khi bắt đầu. Cùng hạn này được áp dụng khi đăng ký trên web, dùng chatbot hoặc tìm gợi ý.
- Admin chọn cách nhận danh sách gồm tự đăng ký, gán theo danh sách hoặc kết hợp hai cách. Có thể giới hạn khoa, lớp và ghi tiêu chí hoàn thành. Trong đợt đang mở có cho phép gán, Admin dán mã sinh viên vào **Gán danh sách sinh viên** ở trang chi tiết. Kết quả trả theo từng mã. Suất gán và suất tự đăng ký dùng chung sức chứa. Thay đổi đối tượng chỉ áp dụng cho lượt ghi danh mới.
- Sinh viên mở **Lao động của tôi → Tự hủy** khi còn ít nhất 24 giờ. Hệ thống trả suất và giữ lịch sử của lượt đã hủy. Đăng ký lại tạo một lượt mới.
- Admin có thể **Hủy cả đợt lao động** đã công bố trước giờ bắt đầu và lưu lý do. Các lượt đang giữ suất chuyển sang **Đã hủy**. Sinh viên liên quan nhận thông báo trên **Tổng quan** và xem lý do ở **Lao động của tôi**.
- Admin mở **Điểm danh & kết quả** để check-in, check-out hoặc ghi thời điểm thực tế bị thiếu. Sau giờ kết thúc, Admin có thể công nhận đủ mức hoặc nhập mức từ 0 đến số buổi của đợt, tối đa hai chữ số thập phân. Mức chưa đủ cần có lý do. Sinh viên xem giờ tham gia, kết quả và lý do trong lịch sử.
- Theo mô tả quy trình hiện tại: form đợt có **Loại công việc** và không cho xếp lịch vào khung giờ dành cho thống kê. Mặc định là chiều thứ Bảy 13:00–17:00 (DEMO); đổi bằng `LaborSchedule__ReservedDay` (tên thứ tiếng Anh, ví dụ `Sunday`, hoặc `None` để tắt), `LaborSchedule__ReservedFrom` và `LaborSchedule__ReservedTo` (định dạng `HH:mm`). Trên **Điểm danh & kết quả**, check-in sau giờ bắt đầu quá 15 phút được đánh dấu đến muộn. Admin chọn sinh viên để **phân khu vực**, bấm **Nghiệm thu** một khu vực để check-out cả khu vực, và dùng **Xử lý khi trời mưa** để công nhận đủ buổi cho người có mặt và kết thúc sớm đợt. Khi ghi nhầm, nút **Hoàn tác ghi nhận mưa** gỡ các kết quả do mưa khỏi sổ buổi, áp dụng khi đợt chưa hoàn tất và chưa sinh viên liên quan nào có giấy còn hiệu lực. Mỗi khu vực có thể có một sinh viên **phụ trách khu vực**. Ô **Chỉ hiện sinh viên đến muộn** lọc danh sách điểm danh.
- Admin bấm tên sinh viên trong danh sách để mở trang chi tiết, xem hồ sơ, lịch sử lao động, điểm danh, đánh giá, quyết định giảm và giấy xác nhận; **Sửa** vẫn mở riêng form hồ sơ. Tại trang chi tiết, Admin ghi **giảm lao động** (số buổi phải đạt sau giảm và căn cứ minh chứng, không ghi chẩn đoán). Trang **Giấy xác nhận** liệt kê sinh viên đủ buổi để cấp giấy và ghi nhận sinh viên đã nhận giấy từ ngày hôm sau. Bấm số giấy để mở bản in có nhãn "DEMO – không có giá trị pháp lý". Giấy chưa nhận có thể **Thu hồi** kèm lý do rồi cấp lại với số lần cấp tiếp theo. **Tổng quan** của Admin báo số sinh viên đang chờ cấp giấy. Sinh viên xem tiến độ và trạng thái giấy ở **Tổng quan**.

Trước khi chạy nhánh bài tập lớn trên cơ sở dữ liệu đã dùng cho bản giữa kỳ, chạy lệnh `--migrate` ở phần dưới. Các thay đổi schema giữ dữ liệu hiện có. Sau khi migrate, dùng `--ingest` để cập nhật kho hỏi đáp DEMO lên bản 1.9.

### Đánh giá, góp ý và phản hồi (DEMO)

Với DB đã có dữ liệu, nạp `. ./scripts/local-env.ps1` rồi chạy `dotnet run --project backend/src/StudentLabor.WebAPI -- --migrate` và khởi động lại API. Migration `AddStudentFeedback` lưu góp ý và phản hồi. Migration `AddParticipationReviews` lưu đánh giá của cán bộ theo từng lượt tham gia. Không cần seed lại.

- Đăng nhập bằng `admin`, mở **Đợt lao động → Vệ sinh khu vực chung → Điểm danh & kết quả** và chọn **Đánh giá** ở dòng sinh viên `DEMO001`. Chấm 1–5 sao và thêm nhận xét nếu muốn. Mỗi lượt đã có kết quả trong đợt hoàn tất được đánh giá một lần. Sinh viên đăng nhập bằng `sinhvien1` để xem trong **Lao động của tôi**. Điểm sao không làm thay đổi số buổi.
- Mở **Góp ý & phản hồi** để gửi góp ý chung hoặc xem lại ý kiến đã gửi. Cán bộ dùng cùng mục, lọc **Chờ phản hồi** rồi chọn **Phản hồi**. Sinh viên có thể bấm **Tải lại** để xem câu trả lời.
- Chỉ cán bộ gọi `POST /api/admin/activities/{id}/registrations/{registrationId}/review` với `rating` và tùy chọn `comment`. Sinh viên xem trường `review` trong `GET /api/students/me/registrations`.
- Cán bộ xem lịch sử của một sinh viên qua `GET /api/admin/students/{id}/registrations?page=1&status=Completed` (bỏ `status` để xem mọi trạng thái). Kết quả phân trang gồm `items`, `pageNumber`, `hasMore` cùng số lượt đánh giá và điểm trung bình tổng thể.
- API sinh viên dùng `GET` và `POST /api/students/me/feedback` để xem và gửi góp ý với trường `message`. Cán bộ dùng `GET /api/admin/feedback` và `POST /api/admin/feedback/{id}/reply` với trường `reply`. Hai danh sách nhận `page` và tùy chọn `replied=true|false`.

### Đăng ký theo lớp do lớp phó lập

Với DB đã có dữ liệu, nạp `. ./scripts/local-env.ps1` rồi chạy `dotnet run --project backend/src/StudentLabor.WebAPI -- --migrate` và khởi động lại API. Migration `AddClassRegistrationRequests` thêm cột quyền lớp phó cho sinh viên và các bảng yêu cầu, thành viên, lịch sử xử lý. Migration `AddClassSupplementScope` thêm cách bổ sung suất trống và khoảng ưu tiên lớp. Hai migration chỉ thêm bảng và cột mới, không cần seed lại.

- Cán bộ mở **Sinh viên → chi tiết sinh viên** và chọn **Cấp quyền lớp phó**. Mỗi lớp chỉ có một lớp phó; đổi lớp thì quyền tự mất.
- Lớp phó đăng nhập, mở **Đăng ký theo lớp**, chọn bạn cùng lớp đã đồng ý, đề xuất ngày và buổi rồi **Lưu và gửi cán bộ**. Gửi yêu cầu chưa giữ suất.
- Cán bộ mở **Yêu cầu theo lớp**, xem yêu cầu **Chờ duyệt** rồi **Duyệt và tạo đợt**, **Yêu cầu chỉnh sửa** hoặc **Từ chối** (hai thao tác sau cần lý do). Khi duyệt, hệ thống tạo và mở đợt rồi gán danh sách bằng cùng quy tắc với gán danh sách thông thường. Cán bộ chọn cách bổ sung suất trống: tắt, cùng lớp, cùng khoa, toàn trường, hoặc ưu tiên cùng lớp rồi mở toàn trường.
- Mốc DEMO nằm trong `ClassRequests` của `appsettings.json`: `SubmitLeadHours` (mặc định 72 giờ trước buổi mong muốn), `ApproveLeadHours` (đợt bắt đầu sau lúc duyệt ít nhất 48 giờ) và `PriorityHours` (ưu tiên lớp 12 giờ kể từ lúc duyệt), giá trị 0–720. Đổi qua biến môi trường `ClassRequests__SubmitLeadHours`, `ClassRequests__ApproveLeadHours` và `ClassRequests__PriorityHours`.
- API sinh viên: `GET /api/class-requests/status`, `GET /api/class-requests/classmates?search=&page=`, `GET|POST /api/class-requests`, `GET|PUT /api/class-requests/{id}`, `POST /api/class-requests/{id}/submit`. API cán bộ: `GET /api/admin/class-requests?status=&page=`, `GET /api/admin/class-requests/{id}`, `POST .../{id}/approve` với `activity` (thân giống tạo đợt) và `supplement` (`None`, `SameClass`, `SameFaculty`, `WholeSchool`, `ClassPriorityThenSchool`), `POST .../{id}/request-revision` và `POST .../{id}/reject` với `reason`, `PUT /api/admin/students/{id}/class-representative` với `isClassRepresentative`.

### Khóa tài khoản sinh viên đã nghỉ học (DEMO)

Cán bộ mở **Sinh viên → chi tiết sinh viên → Thông tin cá nhân**, ghi lý do rồi khóa. Sinh viên bị đăng xuất ngay và không đăng nhập lại được; lịch sử, số buổi và giấy được giữ nguyên. Đăng ký của đợt sắp tới không tự hủy. Mở khóa ở cùng chỗ.

API: `POST /api/admin/students/{id}/lock` với `reason`, và `DELETE` cùng đường dẫn để mở khóa. Với DB cũ, chạy `--migrate` để thêm hai cột của migration `AddStudentAccountLock`; dữ liệu cũ giữ nguyên.

### Xóa đợt lao động nháp

Cán bộ vào **Đợt lao động → Xem chi tiết → Xóa đợt nháp**, kiểm tra tên đợt và xác nhận. Thao tác xóa vĩnh viễn. Đợt đã công bố áp dụng quy trình hủy đợt nếu còn đủ điều kiện.

`DELETE /api/admin/activities/{id}` trả về 204 khi thành công, 404 nếu đợt không tồn tại và 409 nếu đợt không còn là nháp hoặc đã có lịch sử đăng ký, yêu cầu lớp, thông báo hay góp ý liên quan. Hệ thống khóa đợt khi kiểm tra và ghi nhật ký kèm tên đợt trong cùng giao dịch. Chức năng này không cần migration.

### Gửi thông báo về đợt lao động (DEMO)

Cán bộ mở chi tiết đợt và bấm **Gửi thông báo**. Chọn **Mời đăng ký** (có thể lọc theo khoa, lớp, người còn thiếu buổi) hoặc **Nhắn người đã đăng ký**, thêm lời nhắn, bấm **Xem trước** rồi gửi. Khi mở đăng ký, đánh dấu **Báo cho sinh viên phù hợp khi mở đăng ký** để mời ngay. Sinh viên nhận ở chuông thông báo.

Mỗi đợt gửi tối đa 3 lần, cách nhau ít nhất 6 giờ; đổi bằng `Announcements__MaxPerActivity` (1–20) và `Announcements__MinHoursBetween` (0–168). API: `GET` và `POST /api/admin/activities/{id}/announcements`, xem trước bằng `POST .../announcements/preview` với `kind` (`Invitation`, `Participants`), `faculty`, `className`, `onlyMissingSessions`, `note`. Với DB cũ, chạy `--migrate` để thêm bảng của migration `AddActivityAnnouncements`.

### Thông báo chung (DEMO)

Cán bộ mở **Thông báo chung**, viết tiêu đề, nội dung, ngày hết hạn và chọn ghim nếu cần. Tin hiện ở trang chủ (khách cũng đọc được) và **Tổng quan** của sinh viên, tự ẩn khi hết hạn.

API: `GET /api/notices?page=` không cần đăng nhập. Cán bộ dùng `GET` và `POST /api/admin/notices`, `PUT` và `DELETE /api/admin/notices/{id}` với `title`, `content`, `expiresOn` (`yyyy-MM-dd`), `isPinned`. Với DB cũ, chạy `--migrate` để thêm bảng của migration `AddGeneralNotices`; thiếu bước này trang chủ báo chưa tải được thông báo.

## Khởi động local trên Windows

Yêu cầu SDK .NET 10, Node.js 22 trở lên, npm và Docker Desktop. Môi trường đã kiểm tra dùng SDK 10.0.404 được cài riêng trong `.local/dotnet`, Node 24.19.0, npm 11.17.0. Script ưu tiên SDK local khi có. Các máy khác cài SDK .NET 10 trước khi chạy.

Chạy PowerShell tại thư mục gốc repo. ExecutionPolicy dưới đây chỉ áp dụng trong tiến trình hiện tại.

```powershell
Set-ExecutionPolicy -Scope Process Bypass
. ./scripts/local-env.ps1
docker compose up -d --wait
dotnet restore backend/StudentLaborManagement.slnx --locked-mode
dotnet run --project backend/src/StudentLabor.WebAPI -- --migrate --seed
dotnet run --project backend/src/StudentLabor.WebAPI --no-build
```

API chạy tại `http://localhost:5080`, health tại `/health`, tài liệu OpenAPI tại `/openapi/v1.json`, Scalar tại `/scalar`. OpenAPI/Scalar chỉ bật trong Development. PostgreSQL demo được bind loopback cổng 55432.

Trong terminal thứ hai

```powershell
cd frontend
npm ci
npm run dev
```

Mở [trang chủ](http://localhost:3000/) để xem hướng dẫn và hỏi đáp khi chưa đăng nhập. Khách chọn một tiện ích sẽ mở khung đăng nhập tại chỗ. Sau khi xác thực, sinh viên vào tiện ích đã chọn, Admin vào tổng quan quản trị. Khách không cần tài khoản riêng.

### Tài khoản trường cấp và quên mật khẩu (DEMO)

Chỉ cán bộ cấp tài khoản trong **Sinh viên → Thêm sinh viên**. Chọn tên hoặc **Sửa** để xem thông tin tài khoản, cập nhật ngành học, khóa học, email trường và số điện thoại. Dữ liệu bổ sung có thể để trống. Khi thử nghiệm chỉ dùng dữ liệu giả lập DEMO.

1. Tại [Đăng nhập](http://localhost:3000/login), sinh viên chọn **Quên mật khẩu?** rồi gửi mã sinh viên qua `POST /api/auth/forgot-password`. API trả 202 dù mã sinh viên có tồn tại hay không. Gửi lại không làm mất hiệu lực mã đang dùng.
2. Cán bộ mở **Sinh viên → Khôi phục mật khẩu** (`GET /api/admin/password-resets`), xác minh danh tính qua kênh chính thức của trường rồi chọn **Cấp mã** (`POST /api/admin/password-resets/{id}/issue`). Chuyển mã riêng cho đúng sinh viên. Mã này chỉ hiển thị một lần và không được gửi tự động. Cán bộ có thể hủy yêu cầu và mã qua `DELETE /api/admin/password-resets/{id}`.
3. Sinh viên chọn **Tôi đã có mã**, nhập mã sinh viên, mã khôi phục và mật khẩu mới 6–256 ký tự. `POST /api/auth/reset-password` nhận mã trong 15 phút từ khi cấp, chỉ cho dùng một lần và vô hiệu hóa phiên cũ sau khi đổi thành công. Mỗi IP được gửi tối đa 6 yêu cầu/phút cho từng API công khai này. Khi mã hết hạn, cán bộ tải lại danh sách để cấp lại.

Với DB cũ, nạp `. ./scripts/local-env.ps1` và chạy `dotnet run --project backend/src/StudentLabor.WebAPI -- --migrate` trước khi khởi động lại API. Migration `SchoolAccountsAndPasswordRecovery` giữ hồ sơ cũ và bảng yêu cầu đăng ký cũ để đối chiếu. Các API đăng ký và duyệt đăng ký đã đóng. Không cần seed lại.

Tại [trang đăng nhập](http://localhost:3000/login), tài khoản seed gồm `admin`, `sinhvien1`, `demo.student.b`, `demo.student.c`. `demo.student.c` (DEMO003) đã được giảm mốc còn 5 buổi, có một đợt kết thúc sớm do mưa lớn và đang chờ cấp giấy xác nhận. Seed chỉ chạy trên cơ sở dữ liệu trống, nên cơ sở dữ liệu đã seed trước đây sẽ không có tài khoản này. Mật khẩu được sinh cục bộ trong `.local/demo-secrets.json`, trường `DemoPassword`. Chỉ mở file này trên máy local để lấy mật khẩu. Các file trong `.local` đã được gitignore.

Sau khi lấy thay đổi `package.json`/lockfile, chạy lại `npm ci` trong `frontend`. Next.js và `eslint-config-next` được pin cùng bản 16.4.6; bản vá đã được kiểm tra với Node 24.19.0 và React 19.2.4. `npm run typecheck` chạy `next typegen` trước TypeScript để tự sinh kiểu route. `next-env.d.ts` là file Next tự sinh, không đưa vào Git hoặc chỉnh tay; cache/types của các suite trình duyệt vẫn tách tại `.next-workflow`. Tài liệu dành cho agent được Next tự tạo trong `frontend/AGENTS.md`.

Seed chạy trong Development, chỉ khởi tạo dữ liệu demo trên DB trống. Với DB đã cấp tài khoản cũ, chạy `dotnet run --project backend/src/StudentLabor.WebAPI -- --seed` trong Development sau khi nạp môi trường local. Lệnh đổi tên đăng nhập `demo.admin` thành `admin` và `demo.student.a` thành `sinhvien1` trong một giao dịch, giữ nguyên ID, mật khẩu, quyền và lịch sử. Lệnh dừng nếu tên mới bị trùng hoặc không nhận diện được cặp gốc. Chạy lại sau khi đổi tên sẽ giữ nguyên dữ liệu. `DemoPassword` trong file local cần khớp mật khẩu tài khoản DEMO trong DB; chỉ sửa file không tự đổi mật khẩu trong DB. Yêu cầu mật khẩu seed dài 6–256 ký tự được kiểm tra khi khởi tạo DB trống, và khi phải tạo thêm `admin2` cho DB cũ (người duyệt phiếu điều chỉnh). Máy đã có dữ liệu cũ cần chạy lại `--seed` để có `admin2`; `admin2` dùng `Demo:Password` hiện tại, nếu mật khẩu này không đủ dài thì lệnh báo lỗi và không đổi gì. Các ngày hoạt động dựa trên ngày Việt Nam lúc seed lần đầu. Đổi ngày demo cần một DB demo trống riêng. Script không có thao tác reset DB.

### Gửi OTP qua email

Mặc định gửi email đang tắt, khi đó sinh viên dùng mã do cán bộ cấp. Để thử gửi thư thật, chuẩn bị một hộp thư phụ và **mật khẩu ứng dụng** của nó (với Gmail: bật xác minh hai bước rồi tạo tại `https://myaccount.google.com/apppasswords`), sau đó chạy tại gốc repo

```powershell
Set-ExecutionPolicy -Scope Process Bypass
./scripts/test-live-email.ps1
```

Lần đầu script hỏi địa chỉ và mật khẩu ứng dụng, lưu vào `.local/smtp.json` (đã mã hóa theo tài khoản Windows và gitignore), rồi gửi một thư OTP thật về chính hộp thư đó. Thêm `-To dia-chi@example.com` để gửi tới nơi khác, `-Reconfigure` để nhập lại tài khoản.

Từ đó `scripts/local-env.ps1` tự bật gửi email khi chạy web. Sinh viên chỉ nhận OTP khi cán bộ đã xác minh email trường trong hồ sơ và tên miền nằm trong `PasswordRecovery__AllowedEmailDomains__0`. Script local cho phép tên miền của hộp thư gửi và `student.dthu.edu.vn`; đổi danh sách này trong script nếu dùng tên miền khác.

### VS Code báo lỗi restore NuGet

Nếu C# Dev Kit báo `A compatible .NET SDK was not found` và chỉ liệt kê SDK 9, chạy tại gốc repo

```powershell
Set-ExecutionPolicy -Scope Process Bypass
./scripts/configure-vscode.ps1
```

Script kiểm tra SDK 10, ưu tiên `.local/dotnet`, cấu hình đường dẫn .NET cho hai extension C#/C# Dev Kit, chọn `backend/StudentLaborManagement.slnx` và cập nhật môi trường terminal. Các thiết lập khác được giữ lại. Nếu settings dùng JSONC mà PowerShell không đọc được, script dừng trước khi ghi. File `.vscode/settings.json` chứa đường dẫn của máy và được gitignore. Không sửa file solution tạm trong workspaceStorage.

Dev Kit chọn runtime chạy extension và SDK của dự án qua hai cơ chế riêng. Cấu hình `existingDotnetPath` chỉ đổi runtime, nên script còn đặt cả `dotnet.projectRuntimePath` và `dotnet.projectSdkPath` tới host đã kiểm tra. Hai thiết lập override này được xác nhận trong mã extension C# Dev Kit 3.40.215 đang cài. Sau khi chạy script, chọn `Developer: Reload Window` trong Command Palette, rồi chọn **Use Overrides** trong hộp thoại C# Dev Kit. Extension yêu cầu xác nhận khi khởi động với hai đường dẫn override. Nếu bỏ qua, nó quay lại cơ chế tự tìm SDK và có thể chọn SDK 9. Trên máy đã có SDK 10 trong đường dẫn hệ thống, có thể bỏ hai thiết lập override để dùng cơ chế tự tìm của extension.

Nếu Solution Explorer chưa tải project, dùng `Ctrl + Shift + P` → `.NET: Switch Solution` và chọn `backend/StudentLaborManagement.slnx`. Solution có 5 project, gồm 4 project backend và 1 project test. Luồng này đã được xác minh restore thành công trong Dev Kit trên máy local.

`global.json` bổ sung đường tìm SDK local và fallback `$host$` theo [cấu hình SDK của Microsoft](https://learn.microsoft.com/en-us/dotnet/core/tools/global-json#paths). Tính năng này cần host .NET 10, nên terminal ngoài VS Code vẫn cần nạp `scripts/local-env.ps1` hoặc có SDK 10 trên PATH. Cấu hình extension tham khảo [C# Dev Kit FAQ](https://code.visualstudio.com/docs/csharp/cs-dev-kit-faq#how-do-i-manually-install-net).

## Cấu hình và bảo mật

Backend đọc biến môi trường hoặc user-secrets. `.env.example` liệt kê các khóa cấu hình. Backend không tự đọc file `.env`. Script `local-env.ps1` tạo cấu hình phục vụ local gồm mật khẩu DB, khóa JWT và mật khẩu tài khoản DEMO. Khi dùng môi trường riêng, cung cấp `ConnectionStrings__DefaultConnection` và `Jwt__SigningKey` có ít nhất 32 byte UTF-8.

Phiên đăng nhập nằm trong cookie `HttpOnly` nên tải lại trang (F5) không phải đăng nhập lại. Phiên có hạn 30 phút (`Jwt__Minutes`) và tự gia hạn khi người dùng còn thao tác. Không thao tác đến khi hết hạn thì bị đăng xuất, kể cả khi vẫn mở trang, vì việc chuông thông báo tự kiểm tra định kỳ không tính là thao tác. Sau tối đa 8 giờ kể từ lúc nhập mật khẩu (`Jwt__MaxSessionHours`), người dùng phải đăng nhập lại. Đăng xuất xóa cookie; JWT đã phát hành còn hiệu lực đến khi hết hạn. Đổi hoặc đặt lại mật khẩu vô hiệu hóa ngay các phiên cũ. API nhận cookie (kèm mã CSRF cho thao tác ghi) hoặc Bearer header, CORS giới hạn origin, xác thực role và quyền sở hữu tại backend.

Ở Development trên Windows, khóa DataProtection được mã hóa bằng DPAPI theo tài khoản Windows hiện tại. Keyring được lưu trong thư mục .local/data-protection/<tên-tài-khoản> của WebAPI, đã được gitignore. Tách theo tài khoản giúp tiến trình sandbox và tiến trình chạy bằng tài khoản người dùng đọc đúng keyring của mình. Các file khóa cũ của môi trường này đã được mã hóa và chuyển vào thư mục tài khoản đã tạo chúng.

Với keyring Development cũ còn chứa masterKey plaintext, dừng API rồi chạy `dotnet run --project backend/src/StudentLabor.WebAPI -- --encrypt-dev-keys` dưới tài khoản sở hữu keyring. Lệnh mã hóa bằng DPAPI, kiểm chứng giải mã trước khi thay file nguyên tử và có thể chạy lại. Test kiểm tra payload được bảo vệ trước chuyển đổi vẫn đọc được khi mở lại provider.

Thời gian API là UTC/ISO 8601, giao diện hiển thị giờ Việt Nam. Bộ lọc `from/to` nhận ngày `yyyy-MM-dd`, ngày kết thúc được bao gồm. Khoảng lịch dùng `[start,end)`. Các endpoint danh sách phân trang 20 bản ghi, dùng `page` từ 1 và `hasMore`.

Đăng ký khóa hàng Student rồi LaborActivity trong transaction. Thay đổi capacity/trạng thái, điểm danh và kết quả cùng khóa hàng LaborActivity. Unique constraint bảo vệ đăng ký cùng đợt và kết quả một lần. Khóa action AI được lấy trước khi đi vào cùng use case đăng ký.

## Migration

Migration tạo schema ban đầu, bảng `ai_usage_logs` và các cột công nhận theo buổi. Lệnh `--migrate` áp dụng migration tường minh, ứng dụng không migrate tự động khi chạy web.

Khi tạo đợt, Admin nhập **Số buổi công nhận** là số nguyên dương. Giờ bắt đầu và kết thúc dùng để xếp lịch. Khi chạy `--migrate`, hệ thống tự cập nhật các đợt seed DEMO nhận diện được theo mức buổi của từng đợt, đồng thời bổ sung số buổi cho kết quả đã duyệt theo mức đã có. Các mức đã cài và số giờ gốc được giữ để đối chiếu. Nếu một đợt khác chưa có mức buổi, Admin có thể cài tại trang chi tiết.

Tạo migration khi cần thay đổi schema, với dotnet-ef 10.0.11 đã cài

```powershell
. ./scripts/local-env.ps1
dotnet tool install dotnet-ef --tool-path .local/tools --version 10.0.11
./.local/tools/dotnet-ef.exe migrations add TenMigration --project backend/src/StudentLabor.Infrastructure --startup-project backend/src/StudentLabor.WebAPI --output-dir Persistence/Migrations
```

## OpenAI và RAG

Cấu hình riêng `OpenAI__ApiKey`, `OpenAI__ChatModel`, `OpenAI__EmbeddingModel`, `OpenAI__ModerationModel`. Chat model cần hỗ trợ tool calling và JSON response format. `OpenAI__EmbeddingDimensions` mặc định 1536 và phải phù hợp model. Model thực tế cần được xác minh với tài khoản của nhóm. Khi chưa cấu hình đầy đủ, AI trả `AI_NOT_CONFIGURED`, các chức năng nghiệp vụ vẫn hoạt động.

`OpenAI__Endpoint` mặc định là `https://api.openai.com/v1`. Có thể trỏ SDK chính thức tới router tương thích, ví dụ `http://127.0.0.1:31415/v1`. HTTP chỉ được chấp nhận cho loopback. Endpoint cần hỗ trợ riêng chat completions, embeddings và moderations. Khóa router xác thực với router, khả năng gọi từng dịch vụ còn phụ thuộc provider upstream được cấu hình.

Script local đọc tùy chọn `.local/ai-provider.json` với object `OpenAI`, đưa các trường vào biến môi trường backend. File này đã được gitignore. Kiểm tra FreeLLMAPI hiện tại xác nhận chat và tool call với model `qwen3.8-27b`. Router trả lỗi 502 cho embedding do thiếu upstream key dùng được, lỗi 503 cho moderation do chưa có provider, và có thể trả 429 khi cooldown. Cần cấu hình upstream hỗ trợ hai dịch vụ này để chatbot đi qua bước kiểm duyệt và RAG.

Theo phương án người dùng chấp thuận, chat dùng FreeLLMAPI, embedding dùng Ollama local và moderation dùng OpenAI trực tiếp. Có thể ghi đè riêng `OpenAI__EmbeddingEndpoint`, `OpenAI__EmbeddingApiKey`, `OpenAI__ModerationEndpoint`, `OpenAI__ModerationApiKey`. Khi chỉ định endpoint riêng, ứng dụng yêu cầu khóa của dịch vụ đó. Script local đọc khóa OpenAI trực tiếp từ `.local/openai-direct-key.txt` và chỉ áp dụng cho dịch vụ chưa có khóa riêng. Embedding local dùng giá trị `ollama` theo giao thức tương thích. Khởi động lại API sau khi thay cấu hình.

### Gemini cho bản DEMO

Lưu key của dự án Google AI Studio vào `.local/gemini-api-key.txt` hoặc đặt `GEMINI_API_KEY` trong môi trường backend. Chọn project Free Tier và sử dụng dữ liệu DEMO. Bật Ollama local theo mục bên dưới và chọn Gemini khi khởi động API từ PowerShell.

~~~powershell
Set-ExecutionPolicy -Scope Process Bypass
$env:STUDENT_LABOR_AI_PROVIDER = 'gemini'
. ./scripts/local-env.ps1
dotnet run --project backend/src/StudentLabor.WebAPI
~~~

Cùng một key xác thực Chat Completions của Gemini 3.1 Flash-Lite qua OpenAI SDK và Decisions API của Gemini Decision 1 để phân loại đầu vào trước khi gọi công cụ và kiểm tra đầu ra. Phần embedding vẫn dùng `embeddinggemma:300m` 768 chiều qua Ollama. Để quay lại cấu hình mặc định, chạy lệnh khởi động tại mục đầu README trong một terminal mới.

### Cloudflare Workers AI Free cho bản DEMO

Khi chưa đặt `STUDENT_LABOR_AI_PROVIDER` mà `.local` có đủ hai file Cloudflare bên dưới, `local-env.ps1` tự dùng Cloudflare. Muốn dùng cấu hình trong `.local/ai-provider.json`, đặt `$env:STUDENT_LABOR_AI_PROVIDER = 'openai'` trước khi chạy script.

Trong Cloudflare Dashboard, mở [Workers AI](https://developers.cloudflare.com/workers-ai/get-started/rest-api/), chọn **Use REST API** và tạo token giới hạn trong tài khoản Workers AI. Lưu token vào `.local/cloudflare-workers-ai-token.txt` và Account ID vào `.local/cloudflare-account-id.txt`. Có thể dùng biến môi trường backend `CLOUDFLARE_API_TOKEN` và `CLOUDFLARE_ACCOUNT_ID`. Gói [Workers Free](https://developers.cloudflare.com/workers-ai/platform/pricing/) có hạn mức 10.000 Neurons/ngày.

Mỗi thành viên có thể tạo token riêng. Nếu nhóm dùng chung một token DEMO, chủ tài khoản chia sẻ qua kênh riêng và thành viên lưu vào `.local` trên máy của mình. Sau khi chạy migrate/seed theo phần khởi động local và bật Ollama theo mục bên dưới, chạy từ thư mục gốc để nạp kho kiến thức và mở API bằng profile Cloudflare.

~~~powershell
Set-ExecutionPolicy -Scope Process Bypass
$env:STUDENT_LABOR_AI_PROVIDER = 'cloudflare'
. ./scripts/local-env.ps1
$env:KnowledgeFile = Join-Path (Get-Location) 'docs/knowledge-demo.md'
dotnet run --project backend/src/StudentLabor.WebAPI -- --ingest
dotnet run --project backend/src/StudentLabor.WebAPI --no-build
~~~

Profile này dùng một token cho chat Gemma 4 và kiểm duyệt Llama Guard 3. Bật PostgreSQL và Ollama local như hướng dẫn bên dưới. Phần RAG tiếp tục sử dụng vector `embeddinggemma:300m` 768 chiều. Khi thiếu thông tin Cloudflare, trợ lý báo chưa được cấu hình và các chức năng nghiệp vụ vẫn dùng bình thường.

Llama Guard 3 chưa liệt kê tiếng Việt trong các ngôn ngữ hỗ trợ chính thức. Backend gọi M2M100 bằng cùng token để dịch sang tiếng Anh, kiểm duyệt bản dịch trước rồi kiểm duyệt riêng bản gốc khi hai bản khác nhau. Bản dịch chỉ phục vụ kiểm duyệt và không được gửi cho công cụ nghiệp vụ. Profile tắt chế độ suy luận của Gemma 4 để giảm độ trễ khi gọi công cụ. [Phạm vi ngôn ngữ của Llama Guard 3](https://huggingface.co/meta-llama/Llama-Guard-3-8B)

### Embedding local

Ollama Windows portable 0.40.19 đã được tải từ bản phát hành chính thức, xác minh SHA256 và giải nén tại `.local/ollama`. Model `embeddinggemma:300m` đã tải vào `.local/ollama-models`. Vector được kiểm tra thực tế có 768 chiều. Lựa chọn provider embedding này cập nhật quyết định OpenAI trực tiếp trong đặc tả theo đồng ý của người dùng, vẫn dùng SDK OpenAI .NET và pgvector.

Trên máy mới, lấy archive Windows amd64 cùng checksum từ [bản phát hành Ollama 0.40.19](https://github.com/ollama/ollama/releases/tag/v0.40.19), kiểm tra checksum rồi giải nén để có `.local/ollama/ollama.exe`. Sau đó chạy tại gốc repo

~~~powershell
Set-ExecutionPolicy -Scope Process Bypass
./scripts/start-embeddings.ps1
./.local/ollama/ollama.exe pull embeddinggemma:300m
./scripts/warm-embeddings.ps1
. ./scripts/local-env.ps1
~~~

Khởi động model lần đầu trên máy kiểm thử mất khoảng 32 giây. Script warmup dành tối đa 120 giây cho bước này, sau đó các truy vấn mẫu đo được khoảng 44–1476 ms. Warmup giữ model sẵn sàng 30 phút, có thể chạy lại trước buổi demo. Server bind loopback 11434 và chạy nền, log nằm trong .local.

Cấu hình embedding tương ứng trong object OpenAI của `.local/ai-provider.json`

~~~json
{
  "EmbeddingEndpoint": "http://127.0.0.1:11434/v1",
  "EmbeddingApiKey": "ollama",
  "EmbeddingModel": "embeddinggemma:300m",
  "EmbeddingDimensions": 768
}
~~~

Sau khi warmup, dùng lệnh ingest bên dưới. Model/dimension được lưu cùng document, truy xuất lọc đúng không gian vector. Truy xuất bằng cả câu hỏi gốc và truy vấn do model viết lại, gộp kết quả và giữ tối đa 8 đoạn gần nhất.

Profile Qwen hiện đặt `UseJsonResponseFormat=false` do router đôi lúc trả 400 khi ép JSON mode, và `RequireInitialToolCall=true` để lượt tra cứu đầu đi qua công cụ. Backend vẫn parse/validate payload có đúng answer và citationChunkIds, kiểm tra ID nguồn thật, kiểm duyệt đầu ra. Parser hỗ trợ JSON được model bọc Markdown hoặc kèm lời dẫn, từ chối payload có nhiều object/field thừa/ID sai định dạng. Có tối đa một lượt yêu cầu sửa định dạng sau retrieval. FreeLLMAPI có thể trả 429/cooldown, API báo trạng thái thật để thử lại sau.

Các tùy chọn `AiPolicy` có thể cấu hình qua biến môi trường, gồm `TopK` (6), `MaxCosineDistance` (0.6), `PendingMinutes` (5), `RequestTimeoutSeconds` (30), `MaxToolRounds` (4), `MaxInputCharacters` (4000). Ngưỡng 0.6 được chọn bằng 32 câu hỏi ngắn có đáp án và 12 câu lạc đề trên tài liệu 1.8 với `embeddinggemma:300m`: mức 0.45 chỉ giữ được đoạn đúng của 9/32 câu, mức 0.6 giữ 30/32 câu và cùng để lọt 1/12 câu lạc đề. Đổi model embedding thì cần đo lại. `OpenAI__MaxOutputTokens` mặc định 800. Chat giới hạn 12 request/phút/user, toàn API 600 request/phút.

`AiPolicy__MaxContextTokens` mặc định 32768 và `AiPolicy__ReservedContextTokens` mặc định 1024. Ứng dụng dành trước output và framing rồi kiểm tra toàn bộ system/input/history/schema/tool arguments/results trước mỗi lần gọi chat, kể cả lần sửa phản hồi RAG. Text dùng số byte UTF-8 làm cận trên bảo thủ cho token byte-level BPE, không dùng phép chia ký tự cho 4. Cách đếm phù hợp họ [Qwen byte-level BPE](https://github.com/QwenLM/Qwen3/blob/main/docs/source/getting_started/concepts.md), nhưng không phải tokenizer chính xác của alias router và không phải usage tính phí. Token thực tế vẫn lấy metadata provider. Ngưỡng context là ngân sách ứng dụng, cần đặt phù hợp provider đã xác minh, không phải tuyên bố cửa sổ tối đa của model.

### Tiến độ DEMO và chế độ truyền luồng

Trong **Trợ lý AI**, chọn **Số buổi còn thiếu**. Backend lấy số buổi đã công nhận của sinh viên đăng nhập và tính số còn thiếu từ mốc DEMO `Demo:RequiredSessions`. Môi trường Development dùng 18 buổi, có thể đổi qua `Demo__RequiredSessions`. Khi chưa cấu hình, thẻ chỉ hiện tổng đã công nhận và trạng thái thiếu mốc. Mốc này cũng dùng cho mức giảm lao động (phải nhỏ hơn mốc chuẩn) và điều kiện cấp giấy xác nhận hoàn thành ở trang **Giấy xác nhận** của Admin; khi chưa cấu hình, các thao tác đó báo `COMPLETION_POLICY_MISSING`.

Nút **Số đợt đang mở** tra cứu trực tiếp PostgreSQL sau khi kiểm duyệt câu hỏi. Kết quả phân biệt đợt đang mở đăng ký và đợt còn chỗ. Lượt tra cứu này chỉ đọc dữ liệu và không gọi mô hình chat.

Bật **Truyền luồng** trước khi gửi để gọi `POST /api/ai/conversations/{id}/messages/stream` bằng JWT Student. Endpoint dùng cùng quy tắc quyền sở hữu, giới hạn lượt gọi và xác nhận đăng ký như endpoint JSON. SDK nhận luồng thật từ provider. SSE gửi trạng thái xử lý trong khi provider đang trả dữ liệu, sau đó gửi từng phần của câu trả lời đã kiểm duyệt và bản ghi cuối gồm thẻ, nguồn và yêu cầu xác nhận nếu có. Khi so sánh hai chế độ, đo riêng thời điểm nhận dữ liệu đầu tiên và thời điểm văn bản xuất hiện vì backend kiểm tra toàn bộ phản hồi trước khi hiển thị. Nút **Dừng** hủy việc nhận luồng.

Khi cần rút gọn, chỉ loại cặp hội thoại cũ hoàn chỉnh, giữ system policy, câu hỏi hiện tại và tool-call/result cùng nhau. Nếu vẫn vượt ngân sách, trả `AI_CONTEXT_LIMIT` 422 và đề nghị thu hẹp câu hỏi/tạo hội thoại mới. Có tối đa 8 tool call tổng cộng trong một request. Sau retrieval chính sách, lượt sinh câu trả lời không được phép thực thi tool. RAG kiểm tra ID citation thuộc lượt truy xuất, số liệu có trong cited content và phản hồi bằng tiếng Việt. Có tối đa một lượt sửa; nếu vẫn không hợp lệ thì từ chối trả lời có nguồn. Khi không có nguồn phù hợp, không gọi thêm model chỉ để sinh câu từ chối.

Ingest [tài liệu DEMO](docs/knowledge-demo.md) sau khi chọn provider đang dùng. Bản 1.5 bổ sung gán danh sách, giới hạn đối tượng và hủy cả đợt trước giờ bắt đầu. Bản 1.6 bổ sung loại và khôi phục sinh viên trước giờ bắt đầu, hủy điểm danh nhập nhầm, ghi vắng và công nhận hàng loạt. Bản 1.7 bám theo mô tả quy trình hiện tại: đơn vị phụ trách, đi theo lớp hoặc đi lẻ, chiều thứ Bảy không tổ chức lao động, phân khu vực và nghiệm thu, xử lý khi mưa, giảm lao động và giấy xác nhận hoàn thành. Bản 1.8 bổ sung các chức năng đã triển khai: quét QR, giới tính và mức độ công việc, yêu cầu theo lớp, khôi phục và đổi mật khẩu, phiếu điều chỉnh, nhắc lịch, góp ý, gợi ý đợt, ý nghĩa trạng thái và vị trí các trang. Bản 1.9 viết rõ hơn hạn duyệt yêu cầu theo lớp. Mục **Mở rộng DEMO** tóm tắt các đề xuất chưa có trong quy trình hiện tại (mục 10 của [đặc tả mở rộng](DAC_TA_NGHIEP_VU_MO_RONG.md)).

```powershell
. ./scripts/local-env.ps1
$env:KnowledgeFile = Join-Path (Get-Location) 'docs/knowledge-demo.md'
dotnet run --project backend/src/StudentLabor.WebAPI -- --ingest
```

Ingest chuẩn hóa nội dung, chia đoạn theo đề mục, gọi embedding và xuất bản nguyên tử theo source. Cùng nội dung/model/metadata được bỏ qua khi ingest lại. Truy xuất chỉ chọn tài liệu active đúng model và kích thước vector. Nếu model bỏ qua công cụ, backend thử truy xuất trực tiếp một lần và chỉ gọi model tổng hợp khi có nguồn phù hợp. Citation được kiểm tra theo chunk thực đã truy xuất. Khi đổi model/dimension, ingest lại tài liệu trước khi dùng chỉ mục mới.

Log kỹ thuật chứa request ID, model, thao tác, trạng thái, thời gian và token khi SDK cung cấp. Bảng `ai_usage_logs` lưu các lần gọi provider. Adapter embedding đọc input token từ usage của phản hồi SDK, token thiếu metadata giữ null. Chưa có báo cáo chi phí hoặc đơn giá được xác minh.

Khi provider trả lỗi hết credits/quota, API báo `AI_QUOTA_EXHAUSTED`. Giới hạn lượt gọi tạm thời báo `AI_RATE_LIMITED`. Tại API chat, cả hai trả HTTP 503 và giữ nguyên dữ liệu đăng ký; API gợi ý có thể trả HTTP 200 với danh sách lọc cơ bản và `fallbackCode` tương ứng như mô tả bên dưới. Khóa mới có thể xác thực và dùng moderation thành công trong khi embedding vẫn bị từ chối do thiếu credits.

## Gợi ý cá nhân hóa P1

Đăng nhập Student → **Gợi ý phù hợp** (`/student/recommendations`) → chọn “Rảnh từ”, “Rảnh đến” theo giờ Việt Nam → nhập sở thích công việc nếu muốn → **Tìm gợi ý**. Mỗi lần tìm tối đa 90 ngày, sở thích tối đa 500 ký tự. Đây là giới hạn kỹ thuật của MVP, không phải quy định nhà trường.

`POST /api/ai/recommendations` yêu cầu JWT Student, dùng chung hạn mức với chat. Body gồm `availableFrom`, `availableTo` (ISO 8601 có offset/Z) và `preference` tùy chọn. Không nhận `studentId` hoặc `userId`; backend lấy sinh viên từ principal đã xác thực.

Backend lọc bằng PostgreSQL trước khi lấy tối đa 10 ứng viên theo lịch sớm: Open, chưa bắt đầu, còn chỗ, nằm trọn trong khoảng rảnh, chưa đăng ký và không trùng lịch của chính sinh viên. Kiểm tra lại bằng `RegistrationService.GetDetailsAsync` trước khi gọi AI và sau khi AI trả lời. Không có ứng viên thì không gọi provider nào. Khoảng lịch tiếp giáp được chấp nhận theo `[start,end)`.

AI chỉ xếp hạng tối đa 3 ứng viên theo sở thích và trả JSON; không có tool hoặc quyền ghi. Lý do phải khớp nguyên văn dữ kiện do backend cung cấp, vì vậy phần lý do chỉ mô tả thời gian phù hợp và giờ dự kiến, không tự suy diễn mức độ yêu thích hoặc năng lực sinh viên. JSON sai, ID lạ, bản sao, lý do tự bịa hoặc lời gọi tool bị loại; nếu không còn kết quả hợp lệ, trả danh sách lọc cơ bản. Dữ liệu hiển thị được đọc lại từ DB, không lấy tên/lịch/số chỗ do mô hình sinh.

Response có `mode` (`Ai`, `Basic`, `Empty`), `fallbackCode`, `message`, `recommendations` (mỗi mục có `activity`, `reason`) và `observedAt`. Thiếu cấu hình, quota, rate limit, timeout hoặc lỗi kiểm duyệt/provider trả chế độ `Basic` với mã lỗi thật; UI ghi rõ đây không phải xếp hạng AI. Đầu vào bị moderation chặn trả `AI_CONTENT_BLOCKED` HTTP 422, không gọi chat. Hủy request không bị chuyển thành thành công dự phòng.

Chỉ gửi khoảng rảnh, sở thích đã che thông tin nhạy cảm và trường công khai cần thiết của ứng viên; không gửi hồ sơ, MSSV, userId hoặc lịch sử riêng của sinh viên. Dùng model chat/moderation hiện có, ngân sách ngữ cảnh và timeout hiện có; chức năng này không gọi embedding. Log trạng thái kiểm chứng không chứa nội dung sở thích hay output thô.

Từ thẻ gợi ý, **Xem chi tiết và đăng ký** mở trang chi tiết hiện có. Sinh viên phải xác nhận hộp thoại trước khi backend gọi chung use case đăng ký với transaction/khóa. Gợi ý không giữ chỗ, không tạo pending action hay đăng ký và không cộng giờ; điều kiện được kiểm tra lại khi thực sự đăng ký.

## Thống kê sử dụng AI cho Admin

Đăng nhập Admin → **Thống kê AI** (`/admin/ai-usage`). Trang có tổng lượt gọi đã ghi nhận, số lượt thành công/lỗi hoặc hủy, token đầu vào/đầu ra đã biết và bảng theo chức năng + model. Mặc định 7 ngày gần nhất; có bộ lọc từ ngày/đến ngày và nút **Xem thống kê** để tải lại. Ngày theo giờ Việt Nam, bao gồm cả ngày kết thúc; mỗi lần xem tối đa 366 ngày (giới hạn kỹ thuật MVP).

`GET /api/admin/ai/usage?from=yyyy-MM-dd&to=yyyy-MM-dd` yêu cầu JWT Admin; Student nhận 403 và chưa đăng nhập nhận 401. Không truyền ngày thì mặc định 7 ngày gần nhất; khi chỉ truyền `to`, khoảng mặc định kết thúc tại ngày đó. Response gồm `from`, `to`, `observedAt`, `totals`, `groups`. Mỗi nhóm có `operation`, `model`, `metrics`; metrics gồm `requestCount`, `successfulRequests`, `failedRequests`, `inputTokens`, `outputTokens`, `inputReportedRequests`, `outputReportedRequests`.

Một dòng log tương ứng một lượt gọi provider, không phải một tin nhắn sinh viên. Một request ứng dụng có thể gọi chat/embedding/moderation nhiều lần nên các dòng cùng `RequestId` vẫn được đếm riêng. `Status=ok` là gọi provider thành công (kể cả moderation trả flagged); mọi trạng thái khác được tính vào lỗi/hủy. Báo cáo không thể dùng trạng thái này để kết luận đăng ký thành công.

Token chỉ cộng metadata thực đã lưu, dùng số nguyên 64 bit. Nếu hoàn toàn thiếu metadata, tổng tương ứng là `null`, UI ghi **Chưa có số liệu**. Nếu chỉ một phần lượt có metadata, UI hiển thị tổng phần đã biết và **Có số liệu: n/tổng lượt**. Giá trị 0 do provider thực trả vẫn được giữ là 0 và có lượt báo cáo; không biến phần chưa biết thành 0. Token embedding nằm trong đầu vào, không cộng thêm một trường totalTokens gây trùng.

Application xác định khoảng UTC từ ngày Việt Nam, Infrastructure tổng hợp trong PostgreSQL rồi Application cộng các nhóm. Report chỉ đọc `ai_usage_logs`, không gọi provider và không yêu cầu khóa AI; không trả log thô, requestId, nội dung hội thoại hoặc dữ liệu cá nhân. Việc xem thống kê không tạo thêm usage log. Dữ liệu là các log đã lưu, không phải hóa đơn provider. Chưa làm tính tiền, đơn giá hay biểu đồ theo phạm vi tối giản đã thống nhất. Không cần migration hoặc cấu hình mới.

## Kiểm thử

```powershell
Set-ExecutionPolicy -Scope Process Bypass
. ./scripts/local-env.ps1
dotnet build backend/StudentLaborManagement.slnx --no-restore
dotnet test backend/StudentLaborManagement.slnx --no-restore
./scripts/api-smoke.ps1
node scripts/rag-smoke.mjs
cd frontend
npm run build
npm run lint
npm run typecheck
npm run test:e2e
```

Test PostgreSQL cần DB demo chạy và quyền CREATE DATABASE. Mỗi fixture tạo DB riêng có prefix `student_labor_test_`, lưu lại để kiểm tra dữ liệu. Unit test độc lập DB có thể chạy bằng `dotnet test backend/StudentLaborManagement.slnx --filter "Category!=Postgres"`. Provider giả lập chỉ đăng ký trong fixture test cho các case xác định lỗi, sử dụng clock điều khiển được. Các test này chạy độc lập cấu hình provider thật.

Trợ lý AI lưu hội thoại và tin nhắn theo tài khoản. Khi mở Trợ lý AI lần đầu sau khi đăng nhập, giao diện tự mở hội thoại có hoạt động gần nhất. Dùng ô **Hội thoại** và các nút chuyển trang để xem những cuộc khác. E2E với API mock kiểm tra mở lại lịch sử sau khi đăng nhập và chuyển hội thoại khi phản hồi đến chậm. Năm E2E trong `portal.spec.ts` dùng backend thật.

Smoke HTTP cần API chạy và baseline seed chưa bị thao tác demo thay đổi. E2E portal cần API ở cổng 5080, các E2E khác dùng API mock nên chỉ cần frontend. Tất cả cần Chrome cài sẵn và `.local/demo-secrets.json` khớp mật khẩu seed, hoặc biến `DEMO_PASSWORD`. Playwright tự khởi động frontend dev server nếu cần.

Test gửi email chạy với máy chủ SMTP nhỏ dựng ngay trong test, không gửi thư ra ngoài. Thư thật chỉ được gửi khi chạy `scripts/test-live-email.ps1`.

### E2E trên database riêng

Cài frontend dependencies bằng `npm ci` trong `frontend`, bật PostgreSQL rồi chạy tại gốc repo

```powershell
Set-ExecutionPolicy -Scope Process Bypass
. ./scripts/local-env.ps1
dotnet restore backend/StudentLaborManagement.slnx --locked-mode
./scripts/test-browser-workflow.ps1
```

Harness dùng `WebApplicationFactory` với Kestrel, API/middleware/DTO thật và PostgreSQL riêng có prefix `student_labor_test_`. API bind loopback trên cổng động, frontend chạy cổng 3100 với cache `.next-workflow` riêng. Cổng 3100 cần trống. Không cần khởi động API demo 5080. Database được giữ lại làm bằng chứng, không reset DB demo.

Workflow kiểm tra tạo/sửa sinh viên và đợt qua form, ẩn Draft, mở/đăng ký/đóng, điểm danh, công nhận đúng một lần, hoàn tất và đối chiếu hồ sơ/dashboard/lịch sử. Endpoint đổi đồng hồ chỉ được đăng ký trong assembly test và yêu cầu JWT Admin; API production không có endpoint này. JWT vẫn dùng kiểm tra chữ ký và thời hạn thật. Đồng hồ nghiệp vụ được điều khiển để không cần chờ đợt kết thúc.

Kịch bản thẻ AI đi qua chatbot/tool/backend thật nhưng phản hồi provider được giả lập có ghi nhãn trong test. Nó kiểm tra chưa có đăng ký trước xác nhận, xác nhận qua UI, retry không tạo trùng và không cộng giờ. Không dùng kết quả này làm bằng chứng provider AI thật. Môi trường tiến trình frontend được loại khóa OpenAI, JWT, connection string và mật khẩu DB của người dùng.

Lượt `dotnet test` thông thường bỏ qua browser harness, vẫn chạy các test PostgreSQL/HTTP khác. Script trên bật `RUN_BROWSER_E2E=1` cho đúng lượt chạy và khôi phục giá trị cũ khi kết thúc. Nếu cần chạy toàn bộ backend kèm browser harness, đặt biến này trước lệnh `dotnet test`. Mười bốn workflow trình duyệt (khoảng 4–5 phút) dùng cấu hình `playwright.workflow.config.ts`, không nằm trong `npm run test:e2e` thông thường. Kịch bản gợi ý kiểm tra JSON của provider giả lập bị loại, hiển thị nhãn danh sách lọc cơ bản, mở chi tiết, hủy/xác nhận đăng ký và giữ nguyên số giờ. Kịch bản thống kê dùng metadata TEST tạo trong database riêng, kiểm tra cộng số liệu qua API/UI thật và giữ nguyên token thiếu metadata; không dùng dữ liệu TEST này làm bằng chứng AI thật.

### Browser với provider AI thật

```powershell
Set-ExecutionPolicy -Scope Process Bypass
./scripts/start-embeddings.ps1
./scripts/test-live-ai-browser.ps1
```

Script warmup embedding local, tạo DB riêng và dùng chat/moderation/embedding thật theo cấu hình local hiện tại. Frontend chỉ nhận thông tin API và tài khoản DEMO được sinh cho test. Ba kịch bản kiểm tra gợi ý thật → hủy/xác nhận đăng ký qua trang chi tiết; đăng ký chatbot có pending, câu hỏi tiếp tham chiếu cùng đợt, bấm xác nhận/lặp và đăng nhập lại đọc lịch sử; RAG với ba câu hỏi mẫu có nguồn/không có căn cứ. Lượt gợi ý và mỗi câu hỏi được giãn tối thiểu 60 giây; lỗi rate limit/timeout tạm thời chỉ được thử lại một lần sau thời gian chờ. Lỗi quota không được thử lại. Đây là lượt có gọi provider thật, chạy riêng khi cần bằng chứng, không nằm trong bộ test mặc định.

Bằng chứng không chứa token xác thực hoặc API key được ghi vào `.local/live-ai-browser-<runId>.json`. Lượt hồi quy không gọi provider thật có thể chạy bằng `RUN_BROWSER_E2E=1` và `dotnet test backend/StudentLaborManagement.slnx --no-restore --filter "Suite!=LiveAI"`. Chỉ bật `RUN_LIVE_AI_E2E=1` khi cần suite live. Các browser suite chạy tuần tự để tránh dùng trùng cổng 3100.

Unit Application với fake ports nằm trong `backend/tests/StudentLabor.Tests/Unit`, chạy bằng `dotnet test backend/StudentLaborManagement.slnx --no-restore --filter "Category!=Postgres"`, không cần connection string hay key AI. Sau frontend production build, `scripts/verify-client-secrets.ps1` kiểm tra các secret backend hiện có không xuất hiện trong static assets của client.

## Phối hợp nhóm

Domain độc lập, Application chỉ tham chiếu Domain. Infrastructure cài các port của Application, WebAPI tham chiếu Infrastructure tại composition root. Controller chỉ lấy principal, nhận DTO và gọi use case. API giữ các đường dẫn của mục 4 đặc tả. Hội thoại được lưu theo cặp lượt hỏi/đáp với ngữ cảnh kết quả đã xác minh, không phát lại tool call chưa ghép kết quả.

Ở frontend, `frontend/src/features/portal.tsx` chỉ giữ khung trang, menu và điều hướng. Mỗi màn hình nằm trong tệp riêng cùng thư mục, ví dụ `activities.tsx`, `activity-detail.tsx`, `registrations.tsx`, `students.tsx`, `record-editor.tsx`, `chat-panel.tsx`. Phần dùng chung nằm ở `portal-shared.tsx`.

Mỗi thành viên làm feature branch theo module TV1–TV5, review dependency, transaction, quyền và dữ liệu nhạy cảm trước khi ghép vào nhánh tích hợp của nhóm. Thao tác commit, push và deploy thực hiện theo quyết định của nhóm.
