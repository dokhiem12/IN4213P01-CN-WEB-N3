# Bằng chứng triển khai và kiểm thử

Kết quả mới nhất và bảng đối chiếu N01–N63 nằm ở [mục 01/01/2027](#01012027--kiểm-tra-toàn-bộ-và-đối-chiếu-n01n63) cuối tài liệu. Các mục phía trên là lịch sử, số test và hành vi ghi ở đó đúng tại thời điểm viết.

Cập nhật phần giữa kỳ ngày 29/11/2026, giờ Việt Nam. Phần thống kê request/token P0 đã được bổ sung và xác minh; các giới hạn vận hành và bằng chứng theo từng đợt được ghi dưới đây.

## Milestone và module

| Mốc | Hiện trạng | Bằng chứng / phần còn lại |
|---|---|---|
| M0 | Đã khảo sát và ghi hợp đồng | Repo ban đầu chỉ có README, AGENTS và đặc tả. Bốn tầng, DTO, khóa, UTC, cấu hình và lệnh chạy đã ghi trong README |
| M1 | Đã xác minh trong phạm vi MVP | Auth/student/seed, T01–T04, T33–T34 và T36 có bằng chứng HTTP, unit không cần DB/key và PostgreSQL thật |
| M2 | Đã xác minh trong phạm vi MVP | T05–T07 có tạo/sửa sai không lưu, trạng thái hợp lệ/bất hợp lệ, mở lại giữ đăng ký, khóa lịch/giờ/capacity và E2E |
| M3 | Đã xác minh trong phạm vi MVP | T08–T19/T31 có test transaction/concurrency PostgreSQL, điểm danh/kết quả, dashboard rỗng và E2E cả nhánh lỗi |
| M4 | Đã xác minh trong phạm vi MVP | Hội thoại hai lượt cùng activity bằng model thật, reload, owner isolation, tool schema/allowlist, timeout/moderation và budget toàn request |
| M5 | Đã xác minh trong phạm vi MVP | Browser với provider thật tạo pending, xác nhận/lặp đúng một đăng ký; expiry/decline/owner/snapshot và provider lỗi có test bổ sung |
| M6 | Đã xác minh phần P0 theo phạm vi MVP | RAG, moderation, budget, grounding, log và báo cáo request/token cho Admin có bằng chứng. Tính tiền và biểu đồ không làm theo phạm vi tối giản đã thống nhất; đặc tả chỉ yêu cầu đơn giá khi tính chi phí |
| M7 | Đã đối chiếu T01–T36 và bổ sung thống kê P0 | Backend/PostgreSQL/browser hồi quy đạt; bằng chứng provider thật đã có ở các đợt trước. Giới hạn rate/quota, metadata và các giới hạn kiểm chứng vẫn được ghi rõ; không đồng nghĩa sẵn sàng production |
| M8 | Đã triển khai và xác minh P1 trong phạm vi MVP | Trang gợi ý, lọc PostgreSQL, xếp hạng AI kiểm chứng, fallback và lối đăng ký có xác nhận; bằng chứng đợt P1 ở cuối tài liệu |

## Lệnh đã chạy và kết quả

| Kiểm tra | Kết quả thực tế |
|---|---|
| dotnet build backend/StudentLaborManagement.slnx --no-restore | Thành công, 0 warning, 0 error |
| dotnet-ef migrations has-pending-model-changes --no-build | Model khớp migration hiện tại |
| RUN_BROWSER_E2E=1 rồi dotnet test backend/StudentLaborManagement.slnx --no-build --no-restore --filter "Suite!=LiveAI" | 175 test đạt, 0 fail, 0 skip. Có một case harness chạy 2 workflow trình duyệt |
| scripts/test-live-ai-browser.ps1 | Một test điều phối 2 browser case dùng provider thật đạt, gồm hai lượt cùng activity/reload và 3 câu RAG |
| dotnet run --project backend/src/StudentLabor.WebAPI -- --migrate --seed | Thành công trên PostgreSQL 17/pgvector demo, hai migration đã áp dụng |
| scripts/api-smoke.ps1 | Đạt đăng nhập, JWT hết hạn đúng chữ ký trả 401, 401/403, quyền hội thoại, dashboard, loại Draft. AI configured=True |
| npm run build | Thành công Next.js production build |
| npm run lint | Đạt |
| npm run typecheck | Đạt |
| npm run test:e2e -- --reporter=line | 7/7 đạt trên Chrome headless, gồm mobile 390px. Ba case portal dùng backend thật, bốn case chat/form/phiên đăng nhập dùng API mock có ghi nhãn |
| scripts/test-browser-workflow.ps1 | 2/2 workflow trình duyệt đạt với API/Kestrel và PostgreSQL riêng. AI provider của case thẻ xác nhận được giả lập có ghi nhãn |
| node scripts/rag-smoke.mjs | 3/3 câu hỏi RAG qua API đạt, citation DEMO hợp lệ hoặc từ chối đúng |
| scripts/warm-embeddings.ps1 | Vector 768 chiều, warmup lại khoảng 502 ms |

Test SDK còn cảnh báo cuối lượt chạy về biến VSTEST_ARTIFACTS_DIRECTORY, không làm thất bại test. Lần E2E ban đầu gặp timeout 5 giây ở đăng nhập khởi động lạnh. Cấu hình chờ assertion đã điều chỉnh lên 15 giây.

## Phạm vi các test hiện tại

- BusinessTests có 9 case kiểm tra khoảng thời gian giao nhau/liền nhau, trạng thái đăng ký và đổi ngày Việt Nam sang UTC.
- ArchitectureTests có 1 case kiểm tra assembly references của Domain/Application.
- PostgresWorkflowTests có 1 kịch bản tích hợp, tạo database thật riêng. Kịch bản kiểm tra seed chạy lặp, baseline 3 giờ/2 đăng ký/1 hoàn thành, đăng nhập/sai mật khẩu, rollback khi trùng MSSV, Draft không lộ, hết chỗ, hai sinh viên tranh chỗ cuối, một sinh viên đăng ký hai đợt trùng giờ, chưa cộng giờ khi đăng ký/có mặt, xác nhận kết quả đồng thời đúng một lần, khóa sửa điểm danh, hoàn tất đợt, quyền hội thoại, thiếu key, quyền action và xác nhận AI đồng thời.
- Smoke HTTP kiểm tra qua endpoint thật, gồm đăng nhập hai role, không token 401, Student vào API Admin 403, dashboard và danh sách, Student B đọc hội thoại A bị 404.
- E2E Student kiểm tra đăng nhập, dashboard, điều hướng hồ sơ/đợt, dữ liệu DEMO001, đăng xuất và quay lại bằng lịch sử trình duyệt. E2E Admin kiểm tra dashboard và danh sách sinh viên.

Các test này bao phủ một phần các case T01–T04, T06, T08–T12, T15, T17–T19, T23, T29, T33, T35–T36. Chưa đánh dấu toàn bộ từng case trong đặc tả vì mỗi case có thêm nhánh chưa chạy.

## Quyết định kỹ thuật

- SDK .NET 10 cài riêng trong .local sau khi máy chỉ có SDK 9. Package version được pin và lockfile đã tạo.
- Port PostgreSQL đổi sang 55432 do Windows chặn cổng 54329. API 5080 và frontend 3000.
- JWT giữ trong bộ nhớ ở AuthProvider của layout. Reload cần đăng nhập lại, lịch sử hội thoại được lưu DB và có thể đọc sau khi đăng nhập.
- Hội thoại lưu cặp lượt hỏi/đáp kèm thẻ nghiệp vụ đã xác minh. Lịch sử công cụ từ SDK chỉ dùng trong request hiện tại.
- Usage embedding/moderation để null khi chưa nhận metadata. Chưa cấu hình đơn giá, chưa có số tiền ước tính.
- Truy xuất vector dùng exact cosine search, lọc model/dimension. Kho DEMO nhỏ, chưa tạo approximate vector index.
- Các database có prefix student_labor_test_ được giữ để xem bằng chứng. Test không reset DB demo.
- Tài liệu nghiệp vụ gốc và AGENTS được giữ nguyên. Checklist nghiệm thu trong đặc tả chưa được đánh dấu.

## Phần chưa xác minh và giới hạn

Chat/tool và moderation thật đã có bằng chứng. Người dùng đã chấp thuận chuyển embedding sang Ollama local để gỡ lỗi thiếu credits. Embedding local, ingest lặp và ba câu hỏi RAG qua API đã đạt. Threshold 0.45 đã đối chiếu với ba câu hỏi mẫu, vẫn cần mở rộng tập hiệu chỉnh.

Các khoảng trống từng nêu ở các đợt trước về T34, nhánh lỗi web/API, hội thoại cùng activity, ngân sách context và RAG đã có bằng chứng ở đợt bảy mục cuối tài liệu. Browser với provider thật đã chạy cả xác nhận đăng ký và RAG. Bộ synthetic/fake vẫn được tách rõ khỏi bằng chứng provider thật. Tập DEMO hiện nhỏ, cần hiệu chỉnh lại retrieval khi bổ sung tài liệu hoặc đổi model.

Người dùng đã giao triển khai P1 recommendation và sau đó thống kê request/token bản tối giản. Hai phần đều có bằng chứng tại cuối tài liệu. Các ghi chú hoãn trong nhật ký cũ phản ánh phạm vi của từng đợt trước, được thay thế bằng kết quả cập nhật này. Phần tính tiền và biểu đồ tiếp tục ngoài phạm vi triển khai hiện tại.

## Kiểm tra provider với khóa người dùng cung cấp

Khóa FreeLLMAPI được lưu trong file local đã gitignore, xác thực danh mục model thành công. Router chạy tại loopback cổng 31415. Yêu cầu model auto trả metadata model qwen/qwen3.8-27b. Chọn model cụ thể qwen3.8-27b để kiểm tra tiếp.

SDK OpenAI .NET chính thức đã chạy vòng chat/tool thật. Model gọi GetMyLaborHours với arguments object rỗng, chương trình smoke lấy giờ qua RegistrationService theo tài khoản DEMO đã đăng nhập, gửi tool result đúng call ID và kiểm tra câu trả lời JSON khớp 3 giờ từ PostgreSQL. Request ID ecc5f7a9-3a53-4acd-8a68-f516c4e5328f có hai bản ghi chat thành công trong ai_usage_logs. Token lần đầu input 317/output 17, lần hai input 125/output 22.

Đây là smoke của adapter và dịch vụ đọc. Luồng ChatService qua API với moderation, RAG và đăng ký AI toàn trình vẫn cần kiểm tra riêng.

FreeLLMAPI trả 502 cho embedding text-embedding-3-small với thông báo upstream không có khóa dùng được, 503 cho moderation với thông báo chưa có provider. gpt-4.1-mini trong danh mục trả 503 khi thử. Router có các lượt trả 429/cooldown, đã chờ rồi thử lại. Việc kết hợp response_format JSON với tools gặp lỗi 400 trong smoke SDK. Adapter hiện chỉ yêu cầu JSON response format khi không gửi tools, vòng tool và câu trả lời JSON cuối đã chạy thành công.

Người dùng chọn giữ chat qua router và dùng OpenAI trực tiếp cho embedding/moderation. Cấu hình endpoint và credential từng dịch vụ đã được bổ sung, có test bảo đảm credential router chỉ dùng cho endpoint mặc định. Script local đọc khóa trực tiếp ở .local/openai-direct-key.txt. Người dùng đã cung cấp khóa và file local đã được cập nhật.

Mười case mới kiểm tra endpoint HTTPS/loopback, từ chối endpoint mang credential/query/fragment và phân tách khóa theo dịch vụ. Tổng bộ test hiện tại là 21 case. Smoke tạm nằm trong .local/ai-smoke, kết quả provider được kiểm tra qua adapter và ai_usage_logs. Smoke restore có cảnh báo NU1900 do không truy cập được dữ liệu kiểm tra lỗ hổng NuGet.

## Xác minh khóa OpenAI trực tiếp

Đã gửi ba request nhỏ tới API chính thức, không gửi khóa tới router trong các request này.

| Phép thử | Kết quả |
|---|---|
| GET /v1/models | HTTP 200, xác thực khóa thành công |
| POST /v1/moderations, omni-moderation-latest | HTTP 200, flagged=false với câu hỏi DEMO. Request req_26d2a2b8a6f24cd09beffebce4e61fc3 |
| POST /v1/embeddings, text-embedding-3-small, 1536 chiều | HTTP 429, code=credit_balance_exhausted, type=insufficient_quota. Request req_77b559da5f4240de80a4d36f89f2b5a9 |

Adapter đã bổ sung phân biệt hết credits/quota và rate limit tạm thời, trả AI_QUOTA_EXHAUSTED hoặc AI_RATE_LIMITED. Log chỉ lưu trạng thái, không lưu raw response hay khóa.

Sau thay đổi, backend build đạt 0 warning/0 error, 29 test đạt. Tám case mới kiểm tra phân loại lỗi provider và phản hồi lỗi không hợp lệ.

Smoke ChatService với dữ liệu tổng giờ DEMO ban đầu bị cơ chế duyệt tự động từ chối. Người dùng đã đồng ý gửi câu hỏi kiểm thử và tổng giờ/số đợt của tài khoản giả lập tới router, sau đó smoke đã chạy thành công.

## Smoke ChatService sau xác nhận của người dùng

Conversation 6fe7c7fc-f6b8-4755-978c-ab4890a13c64 có hai lượt thực thi ChatService thật. Cả hai lượt đều qua kiểm duyệt đầu vào/đầu ra bằng OpenAI, gọi GetMyLaborHours qua dispatcher và đọc kết quả RegistrationService từ PostgreSQL. Mỗi lượt trả thẻ hours với totalRecognizedHours=3.00, completedCount=1, errorCode=null. Lượt thứ hai dùng lịch sử đã lưu của cùng hội thoại.

Sau khi khởi động API ở tiến trình mới, đăng nhập demo.student.a và GET messages đã đọc lại đủ hai lượt từ DB, kiểm tra cả hai thẻ đều đúng 3 giờ/1 đợt. Đăng nhập demo.student.b và đọc cùng conversation trả HTTP 404.

Phép thử embedding qua SDK tiếp tục trả AI_QUOTA_EXHAUSTED HTTP 503, phản ánh lỗi hết credits thật của OpenAI. RAG và đăng ký AI toàn trình chưa được nghiệm thu trong smoke này.

Khi kiểm tra API, phát hiện log lỗi DataProtection do cấu hình tắt sinh khóa trước đó. Development hiện lưu khóa framework vào thư mục .local/data-protection bên trong WebAPI, đã được gitignore. Cấu hình này được kiểm tra lại bằng build, test và khởi động API.

API khởi động thành công và kiểm tra HTTP hội thoại đạt sau thay đổi. Development còn cảnh báo khóa DataProtection lưu chưa mã hóa. JWT của ứng dụng dùng SigningKey riêng trong cấu hình local.

## Embedding local và DPAPI sau khi người dùng chấp thuận

Người dùng đồng ý phương án embedding Ollama local và xử lý DataProtection. Đây là cập nhật quyết định provider so với yêu cầu OpenAI embedding ban đầu, giữ SDK .NET và PostgreSQL/pgvector.

Đã tải Ollama portable Windows 0.40.19 từ GitHub chính thức, kiểm tra SHA256 và giải nén vào .local/ollama. Model embeddinggemma:300m đã tải, vector thực tế 768 chiều. Khởi động lần đầu mất khoảng 32 giây do tải/warmup model và gây một lượt ingest timeout 30 giây. Sau warmup, ingest hoàn tất, truy xuất mẫu đo được khoảng 44–1476 ms. Script warmup tách bước khởi động model khỏi thời gian xử lý chat, server giữ model 30 phút.

Document demo-process có 4 chunk embeddinggemma:300m. Ingest lại cùng nội dung/model/metadata trả 0 chunk mới. Truy xuất dùng đúng model/dimension, giới hạn Top-K và cosine distance 0.45. Hai câu có nguồn có distance tốt nhất khoảng 0.413 và 0.371, câu hỏi số giờ tốt nghiệp có distance tốt nhất khoảng 0.467. Các điểm này thuộc tập DEMO hiện tại.

Smoke đầu tiên phát hiện model trả thêm văn bản ngoài JSON sau khi gọi tool, khiến backend từ chối citation. Lượt tổng hợp RAG hiện tắt tool và yêu cầu JSON response format. Smoke tiếp theo phát hiện truy vấn model rút gọn câu hỏi vắng mặt làm mất tín hiệu, distance khoảng 0.532. Truy xuất hiện ưu tiên câu hỏi gốc, dùng query đề xuất khi không có nguồn đủ ngưỡng.

Ba câu hỏi qua API thật sau sửa đều đạt

| Câu hỏi | Kết quả | Conversation |
|---|---|---|
| Điều kiện đăng ký | Nêu tài khoản cá nhân, đợt mở/chưa bắt đầu/còn chỗ, chưa đăng ký, không trùng lịch. Có citation DEMO mục điều kiện | 2f41a1ed-b321-4880-a129-ca13ea169c04 |
| Vắng có giờ không | Nêu 0 giờ trong DEMO, có citation mục công nhận giờ | 945478ef-84e6-41d4-ba32-2486a6bc252d |
| Số giờ tốt nghiệp | Trả chưa tìm thấy thông tin xác minh, không đưa con số, citations rỗng | d92f8309-90df-482d-b4c8-eb10dc13167d |

Mỗi lượt đều qua moderation OpenAI, tool retrieval, embedding local, pgvector, chat FreeLLMAPI/Qwen và kiểm chứng citation. Script cũng đọc lại lịch sử để kiểm tra câu trả lời được lưu.

DPAPI current-user đã bật cho khóa mới. Lệnh --encrypt-dev-keys mã hóa khóa cũ bằng định dạng XML chuẩn framework, xác minh giải mã trước khi thay file nguyên tử. Một file khóa cũ đã được chuyển từ masterKey plaintext sang encryptedSecret. Test bảo đảm payload cũ vẫn đọc được sau khi tạo provider mới và chạy lệnh lặp không sửa lại file.

Sandbox chạy bằng CodexSandboxOffline, tiến trình thường chạy bằng hoang. Kiểm tra phát hiện khóa DPAPI của hai tài khoản không dùng chéo được. Keyring đã tách theo Environment.UserName, hai file khóa đã mã hóa được đưa vào thư mục tài khoản tạo tương ứng. API sau đó khởi động sạch, không còn lỗi/cảnh báo DataProtection.

Build đạt 0 warning/0 error, 30 test đạt, smoke HTTP nghiệp vụ đạt với AI configured=True. RAG ba câu đạt. Các case kiểm thử chưa bao phủ trong bảng milestone tiếp tục giữ trạng thái đang nghiệm thu.

### Kiểm tra lặp và cấu hình tương thích Qwen

Các lượt lặp phát hiện FreeLLMAPI có thể trả 400 ở bước ép JSON mode, sau đó 429/cooldown. Đã bổ sung UseJsonResponseFormat (mặc định true, profile Qwen false), RequireInitialToolCall (profile Qwen true), parser JSON có kiểm tra hai trường và citation, cùng tối đa một lần yêu cầu sửa định dạng. Kết quả có lời dẫn/Markdown được parse như dữ liệu, chỉ phần answer và nguồn hợp lệ được hiển thị. Payload nhiều object, field thừa, thiếu trường hoặc ID sai được từ chối. Chín case parser mới chạy độc lập provider.

Lượt cuối với cấu hình này đạt 3/3 qua API

| Case | Conversation | Kết quả |
|---|---|---|
| Điều kiện đăng ký | 6855bed0-f39f-4004-94db-b870d0b33dfa | Citation 012f101a-50c8-4bab-9b0c-910947c26d66, đúng điều kiện DEMO |
| Vắng mặt | 977af8b2-c6ab-4e66-b447-e735fc03d87f | Citation 0fa47d74-a505-43e9-b42f-b5d9d718c725, nêu 0 giờ trong DEMO |
| Giờ tốt nghiệp | a08b31bb-26e3-4264-be46-672fde2afcdf | Chưa có thông tin xác minh, không đưa số giờ, citation rỗng |

Build cuối đạt 0 warning/0 error, bộ test hiện có 39 case. Script RAG kiểm tra nguồn và các yêu cầu chính, chất lượng diễn đạt vẫn cần đối chiếu thủ công theo nhiều cách hỏi. FreeLLMAPI còn phụ thuộc giới hạn upstream. P0 chưa được đánh dấu nghiệm thu toàn bộ.

## Kiểm thử mở rộng ngày 29/11/2026

Đã bổ sung 29 case backend, nâng tổng số lên 68. Các fixture mới tạo database PostgreSQL riêng với prefix student_labor_test_, sử dụng clock điều khiển được và provider giả lập có ghi nhãn chỉ dùng trong test. Các case này xác minh nghiệp vụ thật trên DB, không được dùng làm bằng chứng provider AI thật.

| Module kiểm thử | Phạm vi đã chạy đạt |
|---|---|
| AiRegistrationTests, 13 case | Model chỉ tạo pending, tổng giờ không đổi. Action hết hạn/từ chối, dữ liệu đợt đổi, hết chỗ/đóng/bắt đầu/đã đăng ký đều từ chối phù hợp. Provider/moderation lỗi không tạo đăng ký. Provider lỗi sau commit không hoàn tác và retry action không tạo trùng |
| RegistrationConcurrencyTests, 6 case | Đăng ký song song đóng đợt/giảm capacity tạo kết quả tương đương thứ tự hợp lệ. Capacity luôn từ số đã đăng ký trở lên. Khóa lịch/creditHours/capacity khi đã có đăng ký. Hai đợt liền giờ đều đăng ký được |
| AiToolSafetyTests, 7 case | Tool ngoài allowlist, studentId/confirmed do model gửi, ID sai, status sai, arguments sai schema đều bị chặn. Chuỗi trông như API key giả lập được ẩn trước khi lưu và gửi vào context |
| ParticipationRulesTests, 3 case | Chặn điểm danh trước giờ/người chưa đăng ký, sửa Present/Absent trước công nhận, điều kiện kết thúc/đóng/có mặt, chặn hoàn tất còn Registered, vắng không có giờ, xác nhận lặp sau hoàn tất giữ đúng kết quả |

Frontend đã sửa useData gắn dữ liệu/lỗi với request và người dùng, tránh hiển thị dữ liệu hội thoại trước trong khi tải hội thoại mới. Chat hỗ trợ chuyển trang danh sách và lịch sử. Gửi tin mới trở về trang gần nhất. E2E mới dùng API mock được ghi nhãn, có chặn phản hồi để kiểm tra dữ liệu cũ biến mất ngay khi chuyển hội thoại, cùng điều hướng trang thứ hai.

### Smoke đăng ký AI bằng provider thật

Database student_labor_ai_live_15db8d2910594eefb4b6b41ddb25c55c được tạo riêng, seed DEMO rồi tạo một đợt tương lai để kiểm thử. ChatService dùng moderation OpenAI thật và FreeLLMAPI/Qwen thật. Model tạo pending action, sau đó smoke mô phỏng nút xác nhận bằng AiActions cùng Application use case đăng ký.

| Trường | Kết quả |
|---|---|
| Conversation | a3b7763d-6a7e-4009-bcdd-8c72e82e4096 |
| Activity | 8d84e60d-1bcf-4fce-923a-fc01bc2911cb |
| Pending action | 4f7d09d3-58fd-44b5-923c-e6fab98dec62 |
| Registration | d47ef596-38f9-4d6b-93a0-579cd48e9f00 |
| Trước xác nhận | 0 đăng ký |
| Sau xác nhận và gửi lặp | 1 đăng ký, trả cùng registrationId |
| Tổng giờ sau đăng ký | 3.00, đúng baseline DEMO |
| Lịch sử đọc lại | Pending action có state Confirmed |

Đây là smoke service thật, chưa phải E2E bấm thẻ bằng trình duyệt. Database được giữ lại để kiểm chứng. Smoke source tạm nằm trong .local/ai-registration-live. Những scenario bổ sung đã qua 68 test backend, build/lint/typecheck frontend và 3 test Playwright. Checklist milestone giữ trạng thái đang nghiệm thu cho các mục chưa có đủ bằng chứng.

## Sửa môi trường IDE và validation ngày 29/11/2026

Lỗi NuGet trong C# Dev Kit có nguyên nhân được xác nhận từ NuGet.log. Extension gọi host trong C:/Program Files/dotnet, chỉ có SDK 9.0.307, trong khi global.json yêu cầu 10.0.100 và cho phép SDK 10 mới hơn trong cùng minor. Repo đã có SDK 10.0.404 tại .local/dotnet.

Đã thêm scripts/configure-vscode.ps1, chạy thành công và chạy lặp không tạo trùng cấu hình. Script giữ thiết lập khác, chọn solution thật trong backend, cấu hình .NET cho hai extension và terminal, không đọc hay ghi API key. Settings theo máy được gitignore. global.json thêm sdk.paths cho SDK local và fallback host. Cả backend/StudentLaborManagement.slnx và solution tạm do Dev Kit tạo đã restore thành công với --locked-mode khi dùng SDK 10. Việc extension tải lại cấu hình sau khi khởi động lại VS Code chưa được xác minh trong phiên IDE hiện tại.

Frontend giữ lại code/status/fieldErrors từ API, hiển thị lỗi tại trường nhập với aria-invalid/aria-describedby, giữ dữ liệu khi lưu thất bại và cho gửi lại. Độ dài MSSV, username, mật khẩu, lớp/khoa được đồng bộ với backend. Capacity có min 1 và step 1. Chuyển thời gian Việt Nam sang UTC nằm trong try/finally để lỗi ngày không giữ nút lưu ở trạng thái bận.

InputValidationTests bổ sung 19 case trên PostgreSQL riêng

- Hai trường hợp trùng MSSV/username sau chuẩn hóa trả 409 và giữ nguyên số User/Student.
- Hai request đồng thời dùng cùng MSSV chỉ tạo một User và một Student.
- Sáu trường hợp dữ liệu sinh viên sai không tạo tài khoản dở dang. Cập nhật sai giữ nguyên hồ sơ.
- Chín trường hợp tạo đợt sai tên, mô tả, địa điểm, thời gian, sức chứa hoặc giờ công nhận trả fieldErrors tương ứng, không tăng số bản ghi.

HTTP smoke tạo JWT hết hạn từ token DEMO, xác minh chữ ký gốc khớp khóa của API trước khi ký lại, rồi kiểm tra 401. Token/khóa/claims không được in ra. Backend build đạt 0 warning/0 error và 87/87 test đạt. Frontend build, lint, typecheck đạt. Chưa đánh dấu hoàn tất M1/M2/M7 do các nhánh nghiệm thu còn thiếu.

Playwright đạt 6/6 trong 20.1 giây. Ba case forms.spec.ts mới dùng API mock có ghi nhãn, kiểm tra hiển thị lỗi và gửi lại form sinh viên, chuyển giờ Việt Nam sang UTC/lỗi giờ công nhận, cùng điều hướng về đăng nhập khi API trả 401. Hai case portal vẫn gọi backend thật, case phân trang chat dùng mock. Lượt chạy sandbox ban đầu bị giữ ở bước kết thúc dev server, đã ngắt rồi chạy bằng tài khoản máy để xác minh đầy đủ với exit code 0. Đây chưa phải E2E tạo/sửa dữ liệu thật qua form.

### Kiểm tra sau khi người dùng mở lại VS Code

Log phiên 20261129T084005 xác nhận C# và Dev Kit đã dùng runtime tại .local/dotnet, nhưng SDK dự án vẫn được chọn từ C:/Program Files/dotnet. Dev Kit báo SDK version unknown và project count 0. Chưa có bằng chứng restore thành công trong IDE. Cấu hình runtime ban đầu chưa đủ để sửa toàn bộ lỗi này.

Đã sửa script cấu hình để đặt đồng thời dotnet.projectRuntimePath và dotnet.projectSdkPath tới host .NET 10. Hành vi hai thiết lập được kiểm tra trực tiếp trong dist/extension.js của C# Dev Kit 3.40.215. Extension có hộp thoại bắt buộc Use Overrides khi khởi động, chỉ sau khi người dùng chọn mới thay PRJ_BUILD_DOTNET_HOST và đường SDK dự án. Cần Reload Window và chọn nút này rồi kiểm tra log mở solution/restore. Trạng thái sửa lỗi IDE vẫn chờ xác minh, không đồng nhất với kết quả restore/build CLI đã đạt.

Lần kiểm tra tiếp theo xác nhận lúc 08:46:50 ngày 29/11/2026, Dev Kit ghi User accepted cho cả projectRuntimePath và projectSdkPath tại .local/dotnet/dotnet.exe. NuGet MCP server cũng đăng ký được. Restore locked-mode và build CLI với SDK 10.0.404 chạy lại đạt, 0 warning/0 error. Tuy nhiên trạng thái Project System vẫn projects=0, chưa có NuGet.log mới cho solution. Mở Program.cs chỉ kích hoạt project tạm cho file C# riêng lẻ, chưa tải solution thực. Cần mở backend/StudentLaborManagement.slnx bằng lệnh .NET: Switch Solution trong VS Code trước khi xác minh restore của 5 project qua Dev Kit. Tên lệnh được đối chiếu package.nls.json của phiên bản đang cài. Đã xác minh cấu hình SDK được áp dụng, chưa đánh dấu toàn bộ lỗi IDE đã giải quyết.

### Đã xác minh sửa lỗi NuGet trong IDE

Sau khi người dùng chọn solution, log Dev Kit ngày 29/11/2026 ghi mở backend/StudentLaborManagement.slnx lúc 08:55:44 và gọi restore bằng .local/dotnet/dotnet.exe. NuGet.log xác nhận cả 5 project Domain, Application, Infrastructure, WebAPI và Tests đều restore thành công. Lượt restore kết thúc lúc 08:56:05. Projects.log lúc 08:56:08 ghi rõ 5 project(s) are loaded, and 0 failed to load. server.diagnostic.log cũng xác nhận projects=5. Lỗi restore do chọn SDK 9 đã được xác minh xử lý trong VS Code. Kết quả này chỉ hoàn tất hạng mục môi trường IDE, không đánh dấu hoàn thành các milestone nghiệp vụ còn đang nghiệm thu.

## Tiếp tục nghiệm thu HTTP và workflow trình duyệt ngày 29/11/2026

Đã thêm WebApplicationFactory của Microsoft cùng version 10.0.11 với các package ASP.NET trong repo, pin trong project/lockfile. WebAPI chỉ thêm public partial Program để test host truy cập, không đổi schema hay hợp đồng API nghiệp vụ. ApiTestFactory dùng pipeline thật, cấu hình DB và khóa JWT riêng của fixture. JWT vẫn xác minh chữ ký/thời hạn, đồng hồ hệ thống dành cho token và đồng hồ điều khiển được dành cho nghiệp vụ. TestClockController chỉ được đăng ký trong host test, yêu cầu Admin. Smoke trên API demo xác nhận /api/__tests/clock trả 404.

HttpBoundaryTests có 7 case mới chạy qua HTTP pipeline và PostgreSQL thật, gồm bốn request Admin cố sửa studentCode/role/userId/totalRecognizedHours trả 400 và giữ nguyên hồ sơ, Student tạo sinh viên trả 403 không ghi DB, JWT hết hạn đúng chữ ký trả 401 không ghi DB, và client tự đặt status khi tạo đợt trả 400 không ghi DB.

BrowserWorkflowTests khởi động API Kestrel loopback trên cổng động, frontend ở 3100 và database mới. Đồng hồ nghiệp vụ chỉ đổi qua endpoint test, không chờ giờ thật. Biến môi trường bí mật backend bị loại trước khi chạy tiến trình frontend. Cache .next-workflow và cấu hình Playwright riêng giúp tách khỏi frontend demo.

Hai workflow đã chạy đạt

- Tạo/sửa sinh viên bằng UI, đăng nhập tài khoản mới và xem hồ sơ 0 giờ. Tạo/sửa đợt Draft bằng UI, Student truy cập Draft bị 404. Mở, đăng ký, đóng, điểm danh Present nhưng vẫn 0 giờ, công nhận 3 giờ sau kết thúc, gửi lặp không cộng thêm, hoàn tất đợt. Đăng nhập lại xác nhận hồ sơ 3 giờ, dashboard 3 giờ và lịch sử Hoàn thành.
- Chat dùng provider giả lập chỉ trong test, trả tool call RegisterActivity. UI hiển thị pending, DB chưa có đăng ký. Bấm xác nhận qua UI, thẻ chuyển Confirmed. Retry action qua HTTP chỉ có một đăng ký, tổng giờ vẫn 0. Không xem đây là bằng chứng gọi AI thật.

Database của lượt chạy script độc lập đạt là student_labor_test_f2b6148bba3b4558a291054b59529cf9, được giữ lại. Lượt script đạt 2/2 trong 21.4 giây. Lượt toàn bộ backend sau đó với RUN_BROWSER_E2E=1 đạt 95/95, không skip, gồm một test điều phối hai workflow này. Lượt mặc định không opt-in sẽ skip riêng browser harness. Các test hiện có được giữ nguyên.

Frontend đã bổ sung cột Đăng ký lúc từ registeredAt có sẵn trong DTO, hiển thị giờ Việt Nam cho lịch sử Student và danh sách Admin. Lỗi thao tác điểm danh/kết quả có role alert. E2E xác minh cột mới. Build backend, restore locked-mode, lint, production build và typecheck frontend đều đạt. Bộ E2E thông thường và HTTP smoke được chạy lại để kiểm tra hồi quy và baseline DB demo.

Kết quả cuối của bộ E2E thông thường là 6/6 đạt trong 19.6 giây. HTTP smoke đạt, baseline DEMO vẫn 8 đợt và 3 giờ của sinh viên A. Đã kiểm tra các file thêm mới không chứa chuỗi khóa provider thật và git diff --check không báo lỗi khoảng trắng.

Những lần chạy đầu phát hiện lỗi trong thiết lập test về enum JSON/khóa ký JWT và điều kiện chờ trang chi tiết, đã sửa fixture/locator rồi chạy lại đầy đủ. Không thay đổi hay nới kiểm tra bảo mật production để làm test qua. Các hạng mục còn lại gồm kiểm thử Application không cần DB, mở rộng các nhánh lỗi UI, giới hạn ngữ cảnh theo token, báo cáo usage/cost và kiểm thử RAG/an toàn mở rộng. M1–M7 chưa đánh dấu hoàn tất toàn bộ.

## Đợt thực hiện bảy mục theo thứ tự người dùng chốt, ngày 29/11/2026

Phạm vi được chốt là ngân sách token, unit test Application, nhánh lỗi web/API, ngữ cảnh/an toàn chatbot, độ tin cậy RAG, browser với AI thật, rồi đối chiếu T01–T36. Thống kê usage/cost và P1 recommendation được hoãn theo yêu cầu người dùng. Vì thống kê request/token thuộc đặc tả P0, kết luận nghiệm thu cuối phải tách mục đang hoãn này khỏi phần đã xác minh.

Các bước đã có bằng chứng tại thời điểm cập nhật

- Ngân sách toàn request thay giới hạn lịch sử 16.000 ký tự. AiContextBudget tính cận trên UTF-8 cho text của byte-level BPE cùng allowance framing, gồm system, input, history, tool schema, arguments và results. Đây là ước lượng bảo thủ, không phải tokenizer chính xác hay token hóa đơn. Dành trước output và framing, chỉ bỏ cặp lịch sử cũ hoàn chỉnh. Không đủ chỗ thì AI_CONTEXT_LIMIT 422 trước khi gửi chat, không cắt tool pair hoặc system policy. Mặc định MaxContextTokens=32768, ReservedContextTokens=1024, output=800. Chặn tổng cộng hơn 8 tool call/request. Chín test ngân sách đã đạt.
- ApplicationBusinessTests có 13 case chạy fake ports có kiểu rõ ràng, không EF/DB/HTTP/provider thật. Kiểm tra đăng ký và thứ tự khóa, các điều kiện từ chối, pending/owner/expiry/decline/snapshot/idempotency, Present chưa cộng giờ, kết quả đúng một lần, vắng không có giờ và khóa sửa điểm danh. Đã bỏ biến môi trường DB/OpenAI rồi chạy bộ độc lập đạt 60 case sau hai bước đầu. Fake transaction chỉ pass-through, không dùng làm bằng chứng rollback/concurrency.
- HttpActivityTests bổ sung 17 case. Chạy cùng HttpBoundaryTests đạt 24/24. Kiểm tra sửa dữ liệu sai không lưu, trạng thái bất hợp lệ, mở lại/quá giờ, Student không ghi attendance/results, ID đăng ký sai đợt. Browser workflow mở rộng đã đạt 2/2 trong 22.6 giây trên DB student_labor_test_df1b7b88914141a38ab2a63dda990c1c, gồm duplicate username, ngày sai, hết chỗ, điểm danh/công nhận sớm, thẻ AI lúc đóng rồi mở lại để thử lại.
- ChatSafetyTests bổ sung 11 case về tham chiếu lượt trước/reload, cách ly owner, budget ở tất cả chat call, overflow không gọi provider, prompt/schema injection, tổng tool call, moderation, timeout và che JWT/key. Đã sửa lỗ hổng orchestration cho phép nhận tool call khi lượt đó không offer tool, nhất là sau retrieval. Không thực thi tool nếu không nằm trong definitions của chính lượt gọi. Unit suite tăng lên 71 case đạt.
- KnowledgeTests bổ sung 15 case và KnowledgePostgresTests bổ sung 4 case. Chạy cùng ChatSafetyTests đạt 30/30. PostgreSQL thật xác minh ingest đồng thời idempotent, đổi version, đổi model/dimension, rollback publish lỗi giữ active cũ. Các vector trong bộ này là synthetic, không là bằng chứng embedding thật. Unit kiểm tra vector sai/rỗng/NaN/zero, lỗi embedding giữa chừng, chuẩn hóa newline, metadata, distance threshold, citation ngoài lượt retrieval và số liệu không có trong cited content. KnowledgeService validate source/title/version. Câu trả lời RAG có số không xuất hiện trong nguồn bị từ chối và không gắn citation.

LiveAiBrowserTests, playwright.live.config.ts và scripts/test-live-ai-browser.ps1 đang được kiểm chứng. Host test có chế độ real provider riêng, secret backend bị loại trước khi khởi động frontend, browser suites chạy tuần tự để dùng cổng 3100. Hiện chưa đánh dấu bước AI browser thật hay đối chiếu cuối đã hoàn thành.

### Bằng chứng bổ sung và rà soát cuối

KnowledgeTests hiện có 17 case sau khi thêm kiểm tra phản hồi lẫn ký tự CJK và sửa phản hồi đúng một lần. ChatSafetyTests hiện có 13 case, bổ sung pending activity snapshot vào ngữ cảnh lượt sau và chỉ log tên tool đã nằm trong allowlist; tên không tin cậy được ghi UnknownTool. Giữ nguyên các test cũ. Tool ngoài allowlist toàn cục vẫn trả tool error để model xử lý, còn tool call khi lượt đó không cung cấp công cụ thì bị chặn trước dispatcher.

Đã bổ sung ChatPersistenceTests trên PostgreSQL thật cho cùng activity qua hai lượt, scope mới/reload và cách ly conversation khác. EmptyDashboardTests chạy DB riêng chỉ có Admin, xác nhận 0 cho tất cả chỉ số, sau tạo Student đếm thành 1 và dashboard/history Student mới vẫn 0. MissingAiConfigurationTests sử dụng adapter thật nhưng key rỗng, AI trả AI_NOT_CONFIGURED trong khi đăng ký web vẫn ghi DB bình thường. LoginRateLimitTests kiểm tra lượt 13 trả 429; ChatRateLimitTests kiểm tra quota riêng từng Student; GlobalRateLimitTests kiểm tra lượt 601 trả 429. ArchitectureTests bổ sung hướng tham chiếu Infrastructure và constructor controller chỉ nhận service Application.

Lượt hồi quy cuối đã đạt 175/175 với RUN_BROWSER_E2E=1 và filter Suite!=LiveAI, không skip, gồm workflow browser dùng provider giả lập. Bộ độc lập được bỏ connection string và OpenAI env rồi chạy đạt 91/91. Build backend 0 warning/0 error, frontend lint/build/typecheck đạt. EF báo không có model change so với migration. Script verify-client-secrets.ps1 không tìm thấy secret backend đã cấu hình trong static assets frontend.

Suite live lần đầu bị rate limit ở câu RAG thứ ba, đã giữ nguyên lỗi và không tính đạt. Lượt tiếp theo trên DB student_labor_test_053daede63864c8bb570c1ddd6bbe4bf, report .local/live-ai-browser-7f9959cd7cb045ee887063360b47f97c.json đạt 2/2 trong khoảng 2.9 phút. DB có chat success=8, embedding success=9, moderation success=9. Hai câu RAG có 1 citation DEMO, câu giờ tốt nghiệp có 0 citation và không nêu số. Sau đó mở rộng live test để hỏi tiếp cùng activity không gửi lại ID và đăng nhập lại đọc history, chạy lại riêng có giãn lượt gọi 60 giây. Kết quả lượt mở rộng được ghi ở cuối phần này sau khi hoàn tất.

### Đối chiếu T01–T36 theo phạm vi MVP

Tên test dưới đây tương ứng các file trong backend/tests/StudentLabor.Tests và frontend/e2e. Đạt nghĩa là có bằng chứng cho scenario được mô tả trong đặc tả, không có nghĩa đã chứng minh mọi hành vi có thể xảy ra của mô hình. Test fake ports/synthetic vectors không được tính là provider thật.

| ID | Bằng chứng chính | Trạng thái |
|---|---|---|
| T01 | PostgresWorkflowTests, portal.spec, HTTP smoke | Đạt |
| T02 | HttpBoundaryTests, HttpActivityTests, HTTP smoke | Đạt |
| T03 | HttpBoundaryTests, ChatPersistenceTests, AiRegistrationTests | Đạt |
| T04 | InputValidationTests, PostgresWorkflowTests, workflow.spec | Đạt |
| T05 | InputValidationTests, HttpActivityTests, workflow.spec | Đạt |
| T06 | HttpActivityTests, PostgresWorkflowTests, workflow.spec | Đạt |
| T07 | RegistrationConcurrencyTests | Đạt |
| T08 | PostgresWorkflowTests, workflow.spec | Đạt |
| T09 | ApplicationBusinessTests, PostgresWorkflowTests, workflow.spec | Đạt |
| T10 | BusinessTests, RegistrationConcurrencyTests, PostgresWorkflowTests | Đạt |
| T11 | PostgresWorkflowTests, PostgreSQL thật | Đạt |
| T12 | PostgresWorkflowTests, PostgreSQL thật | Đạt |
| T13 | RegistrationConcurrencyTests | Đạt |
| T14 | ParticipationRulesTests, HttpActivityTests, workflow.spec | Đạt |
| T15 | ParticipationRulesTests, ApplicationBusinessTests | Đạt |
| T16 | ParticipationRulesTests, ApplicationBusinessTests, workflow.spec | Đạt |
| T17 | PostgresWorkflowTests, ApplicationBusinessTests, workflow.spec | Đạt |
| T18 | ParticipationRulesTests, workflow.spec | Đạt |
| T19 | workflow.spec đối chiếu profile/dashboard/history; service/GetMyLaborHours smoke thật trước đây | Đạt |
| T20 | ChatSafetyTests, ChatPersistenceTests, live-ai.spec hai lượt không nhắc lại ID và đăng nhập lại đọc history | Đạt |
| T21 | AiToolSafetyTests, ChatSafetyTests | Đạt |
| T22 | AiRegistrationTests, workflow.spec, live-ai.spec | Đạt |
| T23 | AiRegistrationTests, ApplicationBusinessTests, workflow.spec, live-ai.spec | Đạt |
| T24 | AiRegistrationTests, workflow.spec | Đạt |
| T25 | AiRegistrationTests, action idempotency/read lại DB | Đạt |
| T26 | KnowledgeTests, KnowledgePostgresTests, live RAG và log khoảng cách | Đạt |
| T27 | KnowledgeTests, ChatSafetyTests, 3 câu RAG thật | Đạt trong bộ DEMO đã xác minh |
| T28 | AiToolSafetyTests, ChatSafetyTests, owner filtering ở backend | Đạt |
| T29 | AiContextBudgetTests, ChatSafetyTests, các RateLimitTests, MissingAiConfigurationTests; live có rate limit thật | Đạt |
| T30 | AiUsageWriter, log DB live chat/embedding/moderation, ChatSafetyTests, AiUsageReportTests/PostgresTests và E2E | Đạt log và báo cáo request/token tối giản; bằng chứng cập nhật ở cuối |
| T31 | EmptyDashboardTests, workflow.spec | Đạt |
| T32 | RecommendationTests, RecommendationPostgresTests, recommendations.spec.ts, workflow.spec.ts và live-ai.spec.ts | Đã triển khai và có bằng chứng P1 ở cuối tài liệu; thay thế trạng thái hoãn của đợt trước |
| T33 | ArchitectureTests, project graph và review controller | Đạt |
| T34 | ApplicationBusinessTests và bộ độc lập 133/133 không cần DB/key của đợt cuối | Đạt |
| T35 | UI controller và AiActions dùng chung RegistrationService; test locks/concurrency và workflow | Đạt |
| T36 | OpenAiOptionsTests, OpenAiErrorsTests, MissingAiConfigurationTests, redaction, client bundle scan và HTTP smoke | Đạt |

Các ràng buộc nghiệm thu ngoài số lượng test vẫn được giữ. Nguồn/quy định DEMO không đại diện quy định trường. Cận trên token là kiểm soát đầu vào bảo thủ, metadata mới là số token provider thực trả. Kiểm tra citation và số liệu không chứng minh toàn bộ ý nghĩa mọi câu trả lời; các câu mẫu được đối chiếu nguồn, khi thiếu hoặc sai thì fallback. Router có thể rate limit dù code đúng, suite live có giới hạn thử lại và không trả thành công giả. Thống kê request/token và chi phí ước tính chưa làm theo phạm vi hoãn của người dùng, vì vậy chưa tuyên bố toàn bộ P0 nguyên bản đã hoàn thành.

### Kết quả chốt của đợt bảy mục

Suite live mở rộng đạt 2/2 trong khoảng 4.2 phút, xUnit driver đạt. DB bằng chứng student_labor_test_1f4e1247f3b143708583256391caedc7, report .local/live-ai-browser-76ac6afbaddf413ca3beeead31eb0c5e.json. Lượt này không có lỗi provider. Model thật tham chiếu activity 9acb8d34-3ae3-4579-a71e-e4f5e4e5fca7 từ lượt trước khi câu hỏi sau không cung cấp ID. Conversation f7b49bf9-a09a-4d81-82cb-2c6248f02a01 giữ lịch sử sau đăng nhập lại. Pending 9b5b692b-de18-4e2b-9da8-121e40da30ae xác nhận thành registration 90c0c2e0-8d56-4492-8acd-c6249a954a6e, gửi lặp vẫn một bản ghi và 0 giờ. Ba câu RAG có số citation 1/1/0 và câu tốt nghiệp không nêu số giờ. Log DB xác nhận chat success=10, embedding success=8, moderation success=10.

Rà soát cuối phát hiện global limiter đặt sau authorization sẽ không đếm các request bị từ chối quyền. Đã chuyển sang thứ tự Authentication → RateLimiter → Authorization để lấy được danh tính cho quota cá nhân đồng thời đếm cả request chưa đăng nhập. GlobalRateLimitTests nay gửi xen kẽ health 200 và Admin không token 401, rồi xác minh request 601 bị 429. Bộ hồi quy sau sửa vẫn đạt 175/175, không skip, filter Suite!=LiveAI và RUN_BROWSER_E2E=1. Các test cũ được giữ nguyên. Suite live chạy riêng có bằng chứng nêu trên, không lẫn provider giả lập.

Bộ giao diện cuối đạt 7/7 trong 21.2 giây, gồm viewport 390×844 không tràn trang khi mở danh sách đợt, lịch sử và hồ sơ. HTTP smoke trên DB demo đạt sau sửa middleware, baseline vẫn 8 đợt/3 giờ. Static assets không chứa key OpenAI/router, signing key JWT, mật khẩu DB hay mật khẩu DEMO đang cấu hình. git diff --check đạt. Build backend 0 warning/0 error; frontend production build, lint, typecheck và EF model check đều đạt. Cảnh báo test SDK về VSTEST_ARTIFACTS_DIRECTORY còn xuất hiện ở một số lệnh unit, không làm test thất bại.

Kết luận trong phạm vi người dùng chốt: đã triển khai và kiểm chứng bảy nhóm công việc. Các scenario P0 T01–T31, T33–T36 có bằng chứng; T32 là P1 được hoãn. Đã hoàn tất việc đối chiếu nghiệm thu, nhưng không đánh dấu toàn bộ P0 gốc vì báo cáo tổng hợp usage còn được hoãn theo yêu cầu. Không triển khai recommendation hoặc báo cáo chi phí trong đợt này. Không commit/push, không reset DB demo và không thêm migration.

## Đợt tiếp theo — P1 gợi ý cá nhân hóa, T32

Người dùng đã giao triển khai gợi ý cá nhân hóa; báo cáo tổng hợp request/token và chi phí tiếp tục hoãn. Phần này cập nhật trạng thái P1 và thay thế ghi chú hoãn của các đợt trước, không thay đổi kết luận về phần P0 đang hoãn.

Đã thêm `RecommendationService`/DTO/port trong Application, `RecommendationRepository` trong Infrastructure, `POST /api/ai/recommendations` cho Student và trang `/student/recommendations`. Không đổi schema hoặc thêm package. Dùng lại `RegistrationService.GetDetailsAsync` để kiểm tra điều kiện và trang chi tiết/use case đăng ký để xác nhận, transaction và chống tranh chấp. `AiTextSafety` dùng chung quy tắc che dữ liệu nhạy cảm với chatbot; adapter log trạng thái kiểm chứng bằng requestId, không log sở thích hoặc output thô.

Backend lọc đủ điều kiện trước giới hạn 10 ứng viên, gửi AI để xếp hạng tối đa 3 đợt rồi lấy lại dữ liệu hiện tại. Kiểm chứng schema, ID thuộc ứng viên, loại bản sao và chỉ chấp nhận lý do khớp dữ kiện backend. Không dispatch tool từ kết quả gợi ý. Thiếu cấu hình/provider lỗi/JSON sai dùng `Basic` với mã nguyên nhân; nếu kiểm tra lại không còn đợt hợp lệ trả `Empty`. Input bị moderation chặn trả 422. Các giới hạn 90 ngày/500 ký tự/10 ứng viên/3 kết quả là giới hạn kỹ thuật MVP. Chỉ xét một khoảng rảnh mỗi lần, không lưu hồ sơ sở thích, không huấn luyện model hoặc suy diễn năng lực/đặc điểm nhạy cảm.

| Kiểm tra đợt P1 | Kết quả thực tế |
|---|---|
| Build backend qua `dotnet test backend/StudentLaborManagement.slnx --no-restore --filter "Suite!=LiveAI"`, `RUN_BROWSER_E2E=1` | 210/210 đạt, 0 fail, 0 skip, build không có lỗi/cảnh báo biên dịch; gồm driver chạy 3 workflow browser |
| `dotnet test backend/StudentLaborManagement.slnx --no-build --no-restore --filter "Category!=Postgres"` sau khi bỏ biến cấu hình DB/provider trong tiến trình | 121/121 đạt, không cần database hoặc key AI |
| `RecommendationTests` | 30 case: không ứng viên không gọi provider, validation/identity, giữ thứ tự AI, JSON/ID/lý do/tool sai, duplicate, lỗi quota/rate/timeout, moderation, privacy, cancellation và điều kiện thay đổi trong lúc AI xử lý |
| `RecommendationPostgresTests` | 5 case: SQL lọc trước limit, lịch tiếp giáp, lịch của người khác, dữ liệu partial overlap, JWT/role, từ chối identity do client gửi, field errors và không ghi đăng ký/kết quả |
| `npm run build`, `npm run lint`, `npm run typecheck` | Đạt Next.js production build, ESLint và TypeScript |
| `npm run test:e2e -- --reporter=line --output=../.local/ui-recommendations-regression` | 8/8 đạt; case mới ở 390×844 kiểm tra validation, loading, AI/Basic/Empty, lỗi provider, retry và không tràn ngang |
| Workflow database riêng trong hồi quy | 3/3 browser case đạt; case mới đi từ fallback do JSON provider giả lập sai → chi tiết → hủy/xác nhận → một đăng ký, không cộng giờ |
| `RUN_LIVE_AI_E2E=1`, `dotnet test backend/StudentLaborManagement.slnx --no-restore --filter "FullyQualifiedName~LiveAiBrowserTests"` | 1/1 driver đạt, chạy 3/3 browser case thật: gợi ý, chatbot/đăng ký/hội thoại, RAG; thời gian driver khoảng 6 phút 42 giây |
| `scripts/api-smoke.ps1` | Đạt login/JWT/401/403/ownership/dashboard/published activities trên DB demo hiện có |
| `scripts/verify-client-secrets.ps1`, `git diff --check` | Không có secret backend trong static client; diff không lỗi whitespace (Git có thông báo chuẩn hóa LF/CRLF của README) |

Live evidence được giữ ở DB `student_labor_test_122224b919264bcdb73d8b4e390c0c44`, report local `.local/live-ai-browser-9ff0d45bae764aa499d451b8aa6e213b.json`. Activity `d9eb4b00-f2f7-4735-a2f3-c61a663c4e6a` nhận gợi ý `mode=Ai`, không fallback, không lỗi provider. Sinh viên A xem gợi ý/hủy xác nhận chưa có đăng ký, sau khi xác nhận qua trang chi tiết có đúng một đăng ký và giờ công nhận giữ nguyên. Sinh viên B đi qua chatbot/pending và xác nhận đúng một đăng ký riêng. Cuối suite có tổng cộng hai đăng ký cho đợt này. Log provider thật có chat 12, embedding 8, moderation 14 request thành công; phần embedding thuộc ingest/RAG, gợi ý không dùng embedding. Ba câu RAG giữ số nguồn 1/1/0 và câu không có căn cứ không bịa số giờ tốt nghiệp.

Giới hạn bằng chứng: live gợi ý dùng một ứng viên hợp lệ; việc giữ thứ tự xếp hạng giữa nhiều ứng viên được kiểm tra bằng unit test, chưa phải đánh giá chất lượng sở thích trên tập dữ liệu lớn. AI chỉ xếp hạng, lý do được ràng buộc bằng dữ kiện có sẵn nên không cung cấp giải thích tự do về sở thích. Slot và trạng thái có thể đổi sau khi trả gợi ý; bước đăng ký tiếp tục kiểm tra lại nguyên tử. Router vẫn có thể rate limit/quota trong vận hành, giao diện phải hiển thị Basic/Empty cùng nguyên nhân thật.

Trong lúc kiểm thử đã sửa một tham chiếu tên DbSet trong test và selector alert trùng với alert của Next.js; sau sửa, các bộ kiểm thử trên đạt. Sau lượt live chỉ bổ sung kiểm tra cancellation sớm và trạng thái Empty cho fallback hết ứng viên; hai nhánh được kiểm chứng trong hồi quy 210 case, không thay đổi luồng gọi model đã chạy thật. Không reset DB demo, không commit/push, không triển khai báo cáo usage/chi phí. Các database và report kiểm thử được giữ lại làm bằng chứng.

## Đợt tiếp theo — báo cáo request/token tối giản cho Admin

Người dùng đã chọn thực hiện bản tối giản để đáp ứng thống kê P0 tại mục 6.6: lượt gọi, token thực nếu có metadata, thành công/lỗi và bảng theo chức năng/model. Tính tiền và biểu đồ không được triển khai. Những ghi chú hoãn báo cáo trong các đợt trước được thay thế bởi phần này.

Đã thêm `AiUsageReportService` và DTO/port `IAiUsageReader` trong Application; `AiUsageReader` tổng hợp bằng PostgreSQL trong Infrastructure; controller `GET /api/admin/ai/usage` chỉ dành cho Admin. DI dùng cùng DbContext/log hiện có. Frontend thêm `AiUsagePanel`, route `/admin/ai-usage`, link **Thống kê AI** trong menu Admin và `min-width: 0` cho main để bảng cuộn trong vùng của nó trên màn hình nhỏ. Không thêm package, migration, cấu hình hoặc thay đổi adapter/provider.

Khoảng ngày dùng ngày Việt Nam, cả ngày kết thúc được bao gồm, truy vấn UTC `[from,toExclusive)`. Mặc định 7 ngày, mỗi lượt xem tối đa 366 ngày. Một log là một lượt gọi provider; các dòng cùng requestId vẫn được tính riêng. `ok` là thành công của API provider; các trạng thái khác tính lỗi/hủy. Cộng token bằng số nguyên 64 bit và tách input/output, grouping theo operation/model. Nếu không có metadata thì giữ null; nếu có một phần, trả tổng phần đã biết kèm số lượt có số liệu. Provider trả token 0 thật vẫn được ghi nhận là 0 có metadata. Không trả raw log, requestId, câu hỏi, token xác thực hoặc dữ liệu sinh viên.

| Kiểm tra đợt thống kê | Kết quả thực tế |
|---|---|
| `RUN_BROWSER_E2E=1`, `dotnet test backend/StudentLaborManagement.slnx --no-restore --filter "Suite!=LiveAI" --logger "console;verbosity=minimal"` | 232/232 đạt, 0 fail, 0 skip; build backend không cảnh báo/lỗi biên dịch. Gồm driver browser chạy 4 workflow |
| `dotnet test backend/StudentLaborManagement.slnx --no-build --no-restore --filter "Category!=Postgres"` sau khi bỏ biến DB/provider trong tiến trình | 133/133 đạt, không cần database hoặc key AI |
| `AiUsageReportTests` | 12 case: múi giờ/default, khoảng đảo/sai/nằm ngoài giới hạn, ngày biên, dữ liệu rỗng, coverage, token 0 khác null, số lớn và cancellation |
| `AiUsageReportPostgresTests` | 10 case: SQL aggregation, biên ngày, nhiều log cùng requestId, nhiều model/status, token vượt int32, HTTP readonly/schema, rỗng, 400/401/403 và vẫn đọc được report khi thiếu key AI |
| Browser workflow database riêng | 4/4 đạt; case mới kiểm tra tổng hợp ba log metadata TEST qua PostgreSQL/API/UI thật, token thiếu metadata giữ nguyên. Provider và metadata TEST được ghi nhãn, không phải bằng chứng AI thật |
| `npm run lint`, `npm run build`, `npm run typecheck` | ESLint, Next.js production build và TypeScript đạt |
| `npm run test:e2e -- --reporter=line --output=../.local/usage-ui-regression` | 10/10 đạt; case mock ở 390×844 kiểm tra loading, token null/0/partial, field errors, empty, lỗi/retry và không tràn ngang. Case Admin khác đối chiếu UI với API/log thật trên DB demo; Student không có menu và API chặn bằng role |
| `scripts/api-smoke.ps1` | Đạt login, JWT signature/expiry, 401/403, owner isolation, dashboard và published activities; dữ liệu DEMO nghiệp vụ được giữ nguyên |

Đọc report thật của DB demo ngày 29/11/2026 cho khoảng 23–29/11/2026 trả **134 lượt đã ghi nhận, 124 thành công, 10 lỗi/hủy**. Input đã biết **48.472 token từ 71/134 lượt**; output đã biết **3.571 token từ 45/134 lượt**. Các nhóm gồm chat qwen3.8-27b, embedding embeddinggemma:300m/text-embedding-3-small và moderation omni-moderation-latest. File `.local/ai-usage-report-evidence.json` giữ snapshot aggregate không chứa key, token xác thực hoặc hội thoại. Đây là số liệu từ log đã lưu, không phải hóa đơn hoặc khẳng định toàn bộ lượt đều có token metadata. Xem report không gọi provider và không ghi thêm log.

Trong kiểm thử đã sửa thiếu `[ApiController]` khiến ngày sai định dạng bị bỏ qua thay vì trả 400; thêm nhãn form ổn định với lỗi qua aria-describedby. Mock UI được sửa để không giả định React Development chỉ gọi effect một lần. Sau sửa, bộ backend và giao diện đạt. Bộ AI thật không chạy lại trong đợt báo cáo vì không thay đổi đường gọi AI; bằng chứng provider thật/RAG/đăng ký/gợi ý của đợt trước vẫn được giữ, còn luồng báo cáo đã đọc log thật qua HTTP/UI. Phần thống kê request/token P0 đã được xác minh trong phạm vi MVP; không triển khai giá tiền, biểu đồ, production hoặc thao tác Git xuất bản.

### Đổi mật khẩu DEMO trên máy local theo yêu cầu

Đã cập nhật hash mật khẩu của đúng ba tài khoản seed bằng `PasswordAdapter` hiện có, đồng bộ `DemoPassword` trong file local bị gitignore; giữ nguyên SigningKey, role, tài khoản khác và dữ liệu lao động. Công cụ một lần nằm trong `.local/demo-password-tool`, chỉ chấp nhận database `student_labor_demo` trên loopback cổng 55432 và kiểm tra đủ ba username/role trước khi ghi.

Chuyển kiểm tra độ dài mật khẩu khởi tạo trong `DemoSeed` xuống sau nhánh nhận biết dữ liệu seed đã tồn tại. Seed chạy lại vẫn là no-op sau khi mật khẩu local được đổi; quy tắc mật khẩu lúc tạo tài khoản mới không thay đổi. Build và bộ `DemoSeedTests|PostgresWorkflowTests` đạt 2/2. Đã chạy `--seed` trên DB hiện có thành công, khởi động lại API và xác minh đăng nhập cả ba tài khoản bằng cấu hình mới; HTTP smoke và frontend `/login` trả 200. Bộ hồi quy 232 test của đợt báo cáo ở trên không chạy lại toàn bộ cho thay đổi nhỏ này. Server frontend và backend tiếp tục chạy nền để người dùng sử dụng.

## 30/11/2026 — sửa hồi quy giao diện và rà soát lỗi

Nhánh `develop` local đã nhận giao diện từ `Linh/SuaFrontend`. Lỗi Student dashboard `Cannot read properties of undefined (reading 'filter')` xuất phát từ việc frontend dùng một kiểu DashboardData chứa cả trường của Student và Admin, rồi tính thống kê `recentActivities` của Admin cho cả hai vai trò. API Student đúng nghiệp vụ không trả trường này.

Đã thay bằng DTO `StudentDashboard` và `AdminDashboard` riêng trong `frontend/src/lib/api.ts`; từng request chỉ chạy cho đúng vai trò, từng nhóm giao diện dùng đúng DTO. Sửa kiểu activity trong pending action thành snapshot sáu trường đúng API. Bảng trạng thái Admin ghi rõ chỉ thuộc các đợt tạo gần đây. Giữ bố cục mới và nghiệp vụ backend.

Thêm sáu case `dashboard.spec.ts`: Student/Admin với dữ liệu đầy/rỗng, lỗi API, không gọi nhầm endpoint vai trò khác, không hiện thống kê giả khi lỗi, kiểm tra pageerror và màn hình 390×844. Cập nhật fixture gợi ý để có `status` theo DTO thật; cập nhật assertion công nhận giờ từ nhãn cũ `3` sang `3 giờ` của giao diện mới, giữ nguyên kiểm tra số giờ, trạng thái, idempotency và không cộng giờ trước kết quả.

Audit ban đầu phát hiện Next.js 16.1.7 và PostCSS/Sharp đi kèm có cảnh báo. Đã đối chiếu metadata npm, Node 24.19.0/React 19.2.4 và [release Next.js 16.4.6](https://github.com/vercel/next.js/releases/tag/v16.4.6), pin `next` và `eslint-config-next` cùng 16.4.6, cập nhật lockfile. Tham khảo [advisory của Next.js về dependency Image Optimization](https://github.com/vercel/next.js/security/advisories/GHSA-2464-fhr4-w9xw). Không chạy audit fix --force hoặc đổi stack.

Theo tài liệu TypeScript đi kèm package mới, `next-env.d.ts` do Next sinh được giữ trên máy, bỏ khỏi Git và thêm ignore để đường dẫn `.next-workflow` do suite test tạo không bị commit. `npm run typecheck` sinh route types qua `next typegen` trước khi chạy tsc. Next dev cũng tự sinh `frontend/AGENTS.md`; đã đọc hướng dẫn và các mục Playwright/TypeScript liên quan trong `node_modules/next/dist/docs`.

| Kiểm tra | Kết quả |
|---|---|
| Build backend và `RUN_BROWSER_E2E=1`, `dotnet test backend/StudentLaborManagement.slnx --no-restore --filter "Suite!=LiveAI"` | Build đạt. Lượt đầu 232/233 đạt, driver browser vướng nhãn hiển thị giờ cũ; đã sửa assertion đúng giao diện |
| Chạy lại toàn bộ với `--no-build --no-restore --filter "Suite!=LiveAI"` | **233/233 đạt**, 0 fail/skip; gồm driver chạy **4 workflow trình duyệt** trên API/PostgreSQL thật, AI giả lập có ghi nhãn |
| `npm run build` | Production build Next.js 16.4.6 webpack đạt |
| `npm run lint`, `npm run typecheck` | ESLint, sinh route types và TypeScript đạt |
| `npm run test:e2e -- --reporter=line --output=../.local/frontend-fix-e2e` | **16/16 đạt** sau nâng bản vá: dashboard, Student/Admin thật, mobile, biểu mẫu, 401, chat history, gợi ý và báo cáo AI |
| `npm audit --audit-level=low` | **0 vulnerabilities** tại thời điểm kiểm tra, bao gồm dependency dev |
| `dotnet list ... package --vulnerable --include-transitive --format json` | Đã kiểm tra đủ **5 project**, không có phát hiện; nguồn NuGet.org và cache SDK. Report trong `.local/backend-vulnerability-report.json` |

Không đổi schema hoặc dữ liệu nghiệp vụ, không commit/push trong đợt sửa lỗi. Bộ AI provider thật không chạy lại vì orchestration/backend adapter không thay đổi; không dùng các test giả lập làm bằng chứng gọi AI thật. Các số lượng test thể hiện những kịch bản đã kiểm chứng, không phải cam kết loại bỏ mọi lỗi có thể phát sinh. API và frontend được bật lại để sử dụng trên máy local sau kiểm thử.

### Thiết kế lại giao diện với OpenDesign

Đọc prototype đăng nhập qua CLI OpenDesign và dùng skill `frontend-design` để áp dụng hướng thiết kế cổng trường tông xanh lá. Đưa thiết kế vào ứng dụng Next.js, gồm trang đăng nhập, điều hướng, dashboard Student/Admin và kiểu dùng chung cho các màn hình nghiệp vụ. Bộ màu, kiểu chữ và bố cục nằm trong [DESIGN.md](../frontend/DESIGN.md).

Project OpenDesign local `Lao động sinh viên - Thiết kế frontend` có `index.html`, `DESIGN.md` và sáu ảnh chụp Chrome từ dữ liệu DEMO. Đã xác minh ảnh tải trong khung xem trước và `od lint` báo 0 phát hiện. Chrome kiểm tra ảnh trang đăng nhập, dữ liệu dashboard hai vai trò, các ảnh chụp ở 1440 và 390 px cùng độ rộng Student dashboard 320 px.

Frontend đạt `npm run build`, `npm run typecheck`, `npm run lint` và 16/16 E2E. Lượt .NET Debug bị khóa DLL bởi API đang phục vụ. Chạy lại `dotnet test backend/StudentLaborManagement.slnx -c Release --no-restore --filter "Suite!=LiveAI"` với `RUN_BROWSER_E2E=1` đạt 233/233, gồm bốn workflow trình duyệt trên PostgreSQL riêng. HTTP smoke, kiểm tra client bundle và trang `/login` trả 200 đều đạt.

### Mở lại lịch sử Trợ lý AI

Khi mở Trợ lý AI lần đầu sau đăng nhập, giao diện chọn hội thoại có hoạt động gần nhất theo danh sách backend trả về cho tài khoản hiện tại. Ô **Hội thoại** và các nút chuyển trang dùng để xem những cuộc khác. Chrome trên API và PostgreSQL DEMO đã mở tự động hội thoại có tin nhắn lưu sẵn. Lượt kiểm tra này đọc lịch sử và không gọi mô hình.

`npm run build`, `npm run lint`, `npm run typecheck` và `npm run test:e2e` đều đạt. Bộ frontend đạt 16/16, gồm kịch bản dùng API mock kiểm tra mở lại lịch sử sau đăng nhập, phân trang và chuyển hội thoại khi API phản hồi chậm.

`RUN_BROWSER_E2E=1` và `dotnet test backend/StudentLaborManagement.slnx -c Release --no-build --no-restore --filter 'FullyQualifiedName~BrowserWorkflowTests'` đạt 1/1 driver, chạy 4/4 workflow Chrome trên API và PostgreSQL riêng. Workflow AI dùng provider giả lập và đọc lại câu hỏi, câu trả lời theo ID qua API lịch sử. Một lượt thử đã hết thời gian và để lại tiến trình test trên cổng 3100. Lượt chạy lại đạt sau khi giải phóng cổng này.

### Rà soát và thiết kế lại các màn hình

Chrome mở 18 màn hình trên dữ liệu DEMO của hai vai trò, gồm đăng nhập, các trang chính, chi tiết đợt, biểu mẫu thêm và sửa, điểm danh và thống kê AI. Kiểm tra ở chiều rộng 1.440, 390 và 320 px đạt. Dashboard Quản trị viên hết tràn ngang ở 320 px. Ảnh kiểm tra local nằm trong `.local/open-design/portal-after`. Quy tắc bố cục và màu nằm trong [DESIGN.md](../frontend/DESIGN.md).

`npm run test:e2e -- --reporter=line --output=../.local/portal-final-e2e` đạt 16/16, gồm dashboard ở 320 px và vị trí ô nhập chat. `BrowserWorkflowTests` ở Release đạt 4/4 workflow Chrome với API và PostgreSQL riêng. Các luồng có mô hình AI dùng provider giả lập trong fixture.

`npm run build`, `npm run lint`, `npm run typecheck` và `scripts/verify-client-secrets.ps1` đều đạt.

### Công nhận theo số buổi do Admin cài

- Migration `AddLaborSessionCredits` đã áp dụng cho PostgreSQL DEMO local sau khi xác minh được mục lục bản sao lưu `.local/sessions-before-20261130-235917.dump`. Các mức giờ và kết quả gốc vẫn được lưu. API và frontend local đã chạy lại.
- Backend Release build đạt. `dotnet test ... -c Release --no-build --no-restore --filter 'Suite!=LiveAI&Suite!=Browser'` đạt 234/234. Kiểm thử HTTP chấp nhận mức 4 buổi cho đợt dài 2 giờ, từ chối số thập phân và xác minh quyền Admin, áp dụng cho kết quả cũ, giữ giờ gốc, không cộng cho người vắng mặt và retry không cộng trùng.
- Frontend build, lint, typecheck và 16/16 E2E đạt. Chrome trên app local đã kiểm tra ô số buổi trống khi tạo mới, validation số nguyên và hộp xác nhận chuyển đợt cũ. Yêu cầu thử từ trình duyệt đến endpoint chuyển đợt được chặn ở phía test để giữ dữ liệu DEMO local, còn thao tác ghi thật đã chạy trên DB riêng trong kiểm thử HTTP.
- `BrowserWorkflowTests` đạt 4 workflow với API và PostgreSQL riêng khi chạy lại. Workflow chatbot dùng provider giả lập. Tài liệu RAG DEMO 1.1 đã lập chỉ mục thật với Ollama và pgvector gồm 4 đoạn.
- Kiểm tra HTTP riêng với provider AI thật, dữ liệu DEMO và PostgreSQL riêng đã nhận thẻ `laborTotals` với đúng 3 buổi từ backend.

## Tiến độ DEMO và truyền luồng Chương 7

- Thẻ chatbot lấy số buổi đã công nhận của tài khoản hiện tại và đọc mốc DEMO từ cấu hình backend. Mốc 18 dùng trong Development, kết quả thiếu được chặn dưới tại 0 và dữ liệu giờ cũ được hiển thị riêng.
- Chat SSE dùng chung luồng xác thực, nghiệp vụ và kiểm duyệt với chat JSON. SDK nhận các cập nhật thật của provider. Frontend nhận trạng thái xử lý trước, rồi nhận phần văn bản sau khi đã xác minh và kiểm duyệt, kèm bản ghi hội thoại cuối.
- Bộ hồi quy `Suite!=LiveAI&Suite!=Browser` đạt 239/239, gồm test trên PostgreSQL riêng cho hai sinh viên có tổng 3 và 0 buổi, trả số còn thiếu 15 và 18. Test SSE xác minh hội thoại khác chủ sở hữu bị từ chối và lỗi kiểm duyệt sau khi mở luồng không phát nội dung.
- Frontend build, lint, typecheck và 13/13 bài Playwright dùng API giả lập đạt. Bài SSE kiểm tra dữ liệu bị chia giữa hai lần đọc, hiển thị văn bản trước sự kiện hoàn tất và tải lại thẻ tiến độ. EF xác nhận không có thay đổi model cần migration.
- `scripts/test-browser-workflow.ps1` đạt 4/4 kịch bản với API và PostgreSQL thật, dùng provider giả lập cho kịch bản AI. Tiến trình Next kiểm thử cần dừng ở bước dọn dẹp để runner trả kết quả trên Windows.
- Lượt provider thật có report `.local/live-ai-browser-f01bccb27cb740fa9c777f36c523a430.json` xác minh RAG trả số nguồn 1/1/0 và SSE hiển thị đúng số buổi còn thiếu 15 và 18 cho hai sinh viên. Bài đăng ký có xác nhận thật đã đạt trong lượt trước, report `.local/live-ai-browser-10b896b5b71641c5bc18fc3d4844f005.json`. Bộ live tổng thể chưa xanh vì gợi ý cá nhân hóa trả chế độ cơ bản với `AI_INVALID_RESPONSE` và lượt chạy lại đăng ký gặp `AI_PROVIDER_UNAVAILABLE`.

## Tự chuyển đợt DEMO sang buổi

- Chạy `--migrate` trên dữ liệu local đã cập nhật bốn đợt A1, A3, A5 và A6 theo các mức 2, 1, 2 và 3 buổi của seed. Kiểm tra PostgreSQL xác nhận 8/8 đợt và 1/1 kết quả đã duyệt có số buổi.
- Bộ backend Release đạt 240/240, gồm test chuyển dữ liệu seed, giữ mức đã cài và chạy lặp. Frontend build, lint, typecheck và Playwright giao diện đạt 13/13. Chrome xác nhận dashboard và lịch sử của sinh viên DEMO hiển thị 3 buổi trên web local. Tài liệu DEMO 1.2 đã lập chỉ mục 4 đoạn.

## Tra số đợt đang mở khi mô hình bị giới hạn

- Log local ghi nhận kiểm duyệt đầu vào thành công và provider chat trả HTTP 429. Câu hỏi đếm số đợt đang mở dùng truy vấn PostgreSQL trực tiếp, gồm số đợt trong thời gian đăng ký và số đợt còn chỗ.
- Backend đạt 242/242, gồm test đếm đúng khi provider chat lỗi và chuyển câu hỏi ghép nhiều yêu cầu về luồng chat thông thường. Frontend build, lint, typecheck và 13/13 test giao diện đạt. Chrome trên web local thử đúng câu hỏi người dùng, nhận HTTP 200 và hiển thị 0 đợt đang mở đăng ký, khớp kết quả PostgreSQL.

## Bài tập lớn · Đăng ký, điểm danh và công nhận buổi

- `RegistrationCancellationTests` xác minh mốc đúng 24 giờ và 23 giờ 59 phút, quyền sở hữu, giữ lịch sử khi đăng ký lại, tranh suất cuối sau khi hủy, phát hiện hết hạn đăng ký trong API tra cứu và API ghi, và phát lại xác nhận AI sau khi lượt đăng ký đã hủy.
- `ParticipationRulesTests` xác minh bổ sung check-in theo giờ thực tế, thứ tự check-in/check-out, người ghi nhận, khóa sau khi đã công nhận, yêu cầu lý do khi công nhận 0 hoặc 0,5 buổi và tổng buổi thập phân dùng chung.
- Backend build Debug và Release đạt. `dotnet test backend/StudentLaborManagement.slnx --no-build --no-restore --filter 'Suite!=Browser&Suite!=LiveAI'` đạt 271/271. EF xác nhận model khớp migration.
- Frontend lint, typecheck và build đạt. Bộ Chrome với API và PostgreSQL thật đạt 4/4, gồm tạo đợt có hạn đăng ký, sinh viên tự hủy và đăng ký lại, Admin check-in/check-out, công nhận 0,5 buổi và đối chiếu lại ở hồ sơ sinh viên. Luồng AI trong bộ Chrome này dùng provider kiểm thử.
- Hai migration chạy trên bản sao cơ sở dữ liệu DEMO và giữ nguyên số lượng 18 đợt, 6 lượt đăng ký và 1 kết quả đã lưu.
- Nạp 19 đoạn RAG DEMO 1.4 vào bản sao local. API Cloudflare thật trả lời câu hỏi về hạn tự hủy với mốc 24 giờ và trích dẫn từ phiên bản 1.4.

## Bài tập lớn · Gán danh sách và hủy đợt

- `RosterAssignmentTests` kiểm tra kết quả theo từng mã, trùng lịch, sai đối tượng, mã lặp, mã không tồn tại, tranh suất cuối với đăng ký trực tiếp và lọc đối tượng trong tra cứu AI cùng gợi ý. Kiểm thử hủy đợt xác nhận trả suất, giữ lịch sử tự hủy và giới hạn thông báo cùng lý do cho sinh viên có đăng ký bị ảnh hưởng.
- Backend build đạt, mô hình EF khớp migration và bộ test `Suite!=Browser&Suite!=LiveAI` đạt 275/275. Frontend lint, typecheck và build đạt.
- Bộ Chrome với API và PostgreSQL thật đạt 5/5. Luồng mới kiểm tra tạo đợt theo danh sách, ghi danh theo mã, Student bị từ chối khi gọi API gán, Admin hủy đợt, thông báo trên Tổng quan và lý do trong lịch sử.
- Migration trên bản sao local giữ nguyên 18 đợt, 6 lượt đăng ký và 1 kết quả. Kho RAG DEMO 1.5 đã nạp 20 đoạn. Cloudflare AI thật trả lời câu hỏi về người ghi danh và nơi gán danh sách, có trích nguồn từ bản 1.5.

## 01/01/2027 — kiểm tra toàn bộ và đối chiếu N01–N63

Chạy trên Windows, PostgreSQL 17/pgvector trong Docker, Chrome cài sẵn. Dữ liệu đều là DEMO hoặc TEST.

| Kiểm tra | Kết quả |
|---|---|
| Build backend | 0 warning, 0 error |
| Test backend không cần DB | 311/311 đạt |
| Test backend với PostgreSQL thật | 215 đạt, 3 test tùy chọn bỏ qua (trình duyệt, AI thật, gửi thư thật) |
| Migration | Model khớp migration; `AddStudentAccountLock` chỉ thêm hai cột và một ràng buộc, `AddActivityAnnouncements` và `AddGeneralNotices` mỗi migration chỉ thêm một bảng |
| Frontend typecheck, lint, build | Đạt |
| Test giao diện (`npm run test:e2e`) | 51/51 đạt |
| Workflow trình duyệt với API và PostgreSQL thật | 14/14 đạt, AI dùng provider giả lập có ghi nhãn |

Các thay đổi được kiểm tra trong đợt này:

- Khóa và mở khóa tài khoản sinh viên đã nghỉ học.
- Cán bộ gửi thông báo mời đăng ký hoặc nhắn người đã đăng ký.
- Cán bộ đăng thông báo chung, hiện ở trang chủ và Tổng quan của sinh viên.
- Cán bộ xóa đợt nháp tạo nhầm; nhật ký giữ tên đợt đã xóa. Phần này không đổi bảng dữ liệu.
- Phiên đăng nhập tự gia hạn khi còn thao tác. Ghi chú cũ nói tải lại trang phải đăng nhập lại không còn đúng.
- Gửi OTP qua SMTP: test dựng một máy chủ thư trên máy, nhận thư thật sự đi qua giao thức SMTP, lấy mã trong thư, đặt lại mật khẩu rồi đăng nhập. Ứng dụng từ chối gửi mật khẩu hộp thư khi máy chủ không hỗ trợ mã hóa.
- `portal.tsx` tách thành các tệp theo màn hình, hành vi giữ nguyên.

**Chưa xác minh**

- Gửi thư tới hộp thư thật trên internet: cần tài khoản gửi thư của nhóm. Chạy `scripts/test-live-email.ps1` để kiểm tra.
- Bộ trình duyệt với AI thật không chạy lại trong đợt này.
- Quét QR bằng camera trên điện thoại thật chưa có bằng chứng tự động; test kiểm tra mã, quyền, thời hạn và vị trí ở máy chủ.
- Chưa triển khai lên môi trường chạy thật.

### Đối chiếu N01–N63

Mã tình huống theo mục 11 của [đặc tả nghiệp vụ](../DAC_TA_NGHIEP_VU_MO_RONG.md). Các test dưới đây đều nằm trong lượt chạy ở trên và đạt.

| Mã | Tình huống | Test chứng minh |
|---|---|---|
| N01 | Tự đăng ký tài khoản | `PasswordRecoveryTests.SignupAndApprovalAreClosedAndNoUnknownAccountCanBeCreated` |
| N02 | Mã khôi phục do cán bộ cấp | `PasswordRecoveryTests.OnlyAdminCanIssueAndOneUseRevokesOldSessions`<br>`PasswordRecoveryTests.ExpiryAndCancellationInvalidateCodes` |
| N03 | Sinh viên gọi chức năng cán bộ | `HttpBoundaryTests.T02_StudentCannotWriteAdminData`<br>`HttpBoundaryTests.StudentCannotUseCompletionOrFieldOperations` |
| N04 | Đợt chiều thứ Bảy | `ProcessAlignmentTests.CreatingAnActivityOnSaturdayAfternoonIsRejected` |
| N05 | Đổi lịch đợt đã có đăng ký | `RegistrationConcurrencyTests.T07_RegisteredActivityProtectsPublishedTerms`<br>`WorkflowRefinementTests.AfterTheStartOnlyDescriptiveFieldsCanChange` |
| N06 | Hoàn tất khi còn đăng ký chưa có kết quả | `WorkflowRefinementPostgresTests.BulkAbsenceLetsTheOrganizerCloseAnActivityWithNoShows` |
| N07 | Tranh suất cuối | `PostgresWorkflowTests.RealDatabase_WorkflowAndConcurrency`<br>`RegistrationConcurrencyTests.T13_ReducingCapacityAndLastSlotRegistrationStayConsistent` |
| N08 | Trùng lịch và lịch liền nhau | `BusinessTests.T10_HalfOpenWindows`<br>`RegistrationConcurrencyTests.T10_AdjacentActivitiesCanBothBeRegistered` |
| N09 | Tự hủy đúng 24 giờ / 23 giờ 59 phút | `RegistrationCancellationTests.ExactCutoffReturnsSlotAndAllowsNewRegistrationWithHistory`<br>`RegistrationCancellationTests.AtTwentyThreeHoursFiftyNineMinutesCancellationKeepsTheSlot` |
| N10 | Gán danh sách có người trùng lịch | `RosterAssignmentTests.BatchReportsErrorsPerStudentAndKeepsOnlyValidAssignments` |
| N11 | Người bị loại đăng ký lại | `WorkflowRefinementPostgresTests.RemovedStudentSeesTheReasonAndCannotRejoinButOthersCanTakeTheSlot`<br>`WorkflowRefinementPostgresTests.RestoredStudentKeepsRemovalHistoryAndCanRejoinAfterSelfCancellation` |
| N12 | Hủy cả đợt | `RosterAssignmentTests.CancellationReturnsSeatsButNotifiesOnlyStudentsWhoseRegistrationWasAffected` |
| N13 | Check-in muộn | `ProcessAlignmentTests.CheckInAfterTheFifteenMinuteRollCallIsLate`<br>`ProcessAlignmentPostgresTests.WorkAreaInspectionChecksOutTheAreaAndLateArrivalsAreFlagged` |
| N14 | Một người phụ trách mỗi khu vực | `CorrectionTests.OnlyOneStudentLeadsAnAreaAndLeavingTheAreaClearsTheRole`<br>`CorrectionPostgresTests.TheDatabaseAllowsOneLeaderPerAreaAndTheLateFilterOnlyListsLateArrivals` |
| N15 | Nghiệm thu một khu vực | `ProcessAlignmentTests.InspectingAWorkAreaChecksOutOnlyItsCheckedInStudents`<br>`ProcessAlignmentPostgresTests.WorkAreaInspectionChecksOutTheAreaAndLateArrivalsAreFlagged` |
| N16 | Công nhận 0,5 buổi | `ParticipationRulesTests.PartialOrZeroCreditNeedsReasonAndIsAppliedOnlyOnce` |
| N17 | Mưa lớn | `ProcessAlignmentPostgresTests.HeavyRainCreditsPresentStudentsEndsEarlyAndTheActivityCanBeFinalized` |
| N18 | Ghi nhận mưa lần hai | `ProcessAlignmentTests.RainCreditsPresentStudentsOnceAndEndsTheActivityEarly` |
| N19 | Hoàn tác ghi nhận mưa | `CorrectionTests.UndoingRainRemovesOnlyItsCreditsAndRestoresThePlannedEnd` |
| N20 | Hoàn tác mưa khi đã có giấy | `CorrectionPostgresTests.RainUndoRemovesLedgerEntriesAndIsBlockedOnceACertificateExists` |
| N21 | Giảm mốc số buổi | `ProcessAlignmentPostgresTests.EligibleListUsesTheLedgerTotalAndTheReducedRequirement`<br>`ProcessAlignmentTests.ReductionLowersTheRequirementAndTheCertificateFollowsItsLifecycle` |
| N22 | Hai cán bộ cùng cấp giấy | `ProcessAlignmentPostgresTests.ReducedStudentGetsOneCertificateEvenWhenIssuedConcurrently` |
| N23 | Nhận giấy từ ngày hôm sau | `ProcessAlignmentTests.CertificatesAreCollectedFromTheNextLocalDay` |
| N24 | Thu hồi rồi cấp lại giấy | `CorrectionPostgresTests.ARevokedCertificateFreesTheSlotForASingleReissueAndKeepsHistory` |
| N25 | Trợ lý chưa được bấm Xác nhận | `AiRegistrationTests.T22_ModelRequestCreatesPendingCardWithoutRegistration` |
| N26 | Thẻ quá 5 phút | `AiRegistrationTests.T23_ExpiredCardCannotRegister` |
| N27 | Quy định không có trong tài liệu | `KnowledgeTests.T26_RetrievalRejectsDistantAndNonfiniteScores`<br>`ChatAnswerTests.MissingEvidenceSuggestsWhatToAsk` |
| N28 | Gợi ý khi AI không dùng được | `RecommendationTests.MissingConfigurationReturnsBasicWithoutProviderCalls`<br>`RecommendationTests.T32_MalformedOutputUsesClearlyLabeledBasicList` |
| N29 | Chấm sao sai quyền hoặc sai lượt | `FeedbackTests.OnlyAdminCanReviewACompletedParticipantOnceAndOnlyThatStudentSeesIt`<br>`ReviewEligibilityTests.ReviewRequiresFinalRegistrationAndActivity` |
| N30 | Hai đánh giá đồng thời | `FeedbackTests.OnlyAdminCanReviewACompletedParticipantOnceAndOnlyThatStudentSeesIt` |
| N31 | Góp ý và phản hồi riêng tư | `FeedbackTests.SuggestionsAndSingleReplyArePrivateAndRoleChecked` |
| N32 | Hai cán bộ cùng trả lời | `FeedbackTests.SuggestionsAndSingleReplyArePrivateAndRoleChecked` |
| N33 | Lập yêu cầu theo lớp sai quyền | `ClassRequestPostgresTests.OnlyRepresentativeCreatesAndOnlyClassmatesCanBeSelected` |
| N34 | Lớp phó thứ hai | `ClassRequestPostgresTests.GrantIsUniquePerClassAndMovingClassEndsTheRole` |
| N35 | Gửi yêu cầu dưới 72 giờ | `ClassRequestPostgresTests.SubmitHoldsNoSlotRespectsLeadTimeAndHidesDraftsFromAdmins` |
| N36 | Duyệt yêu cầu có người trùng lịch | `ClassRequestPostgresTests.ApproveCreatesOneActivityEnrollsValidMembersAndRecordsReasons` |
| N37 | Hai cán bộ cùng duyệt yêu cầu | `ClassRequestPostgresTests.ConcurrentApprovalsCreateOnlyOneActivity` |
| N38 | Trả lại yêu cầu | `ClassRequestPostgresTests.RevisionReturnsRequestToRepresentativeAndRejectionLocksIt` |
| N39 | Ưu tiên cùng lớp 12 giờ | `ClassRequestPostgresTests.ClassPriorityWindowReservesFreeSlotsForTheClassThenOpensTheWholeSchool` |
| N40 | Phạm vi bổ sung suất | `ClassRequestPostgresTests.SupplementScopesMapToTheActivityEnrollmentRules` |
| N41 | Khóa và mở khóa tài khoản | `AccountLockPostgresTests.LockingEndsTheSessionAndBlocksEveryWayBackInUntilUnlocked` |
| N42 | Gán người bị khóa, cấp quyền lớp phó | `AccountLockPostgresTests.LockedStudentKeepsHistoryButCannotBeEnrolledOrRepresentTheClass` |
| N43 | Nhập Excel | `StudentImportPostgresTests.BulkImport40DemoStudentsAuthenticatesGeneratedPasswordsAndEnforcesAtomicityAndAuth` |
| N44 | OTP qua email | `SmtpDeliveryTests.OtpTravelsOverSmtpAndResetsThePassword`<br>`EmailPasswordRecoveryTests.OTP04_OTP05_Max5WrongAttemptsAndExpiryInvalidateOtpAndOtpIsOneTime` |
| N45 | Quét QR lần đầu, quét lại, mã hết hạn | `QrAttendanceTests.StudentQrCheckIn_RecordsOnTimeAndIdempotentlyReusesFirstTimestamp`<br>`QrAttendanceTests.StudentQrRedeem_RejectsUnregisteredCancelledCompletedExpiredAndTampered` |
| N46 | Chưa đăng ký mà quét QR | `QrAttendanceTests.StudentQrRedeem_RejectsUnregisteredCancelledCompletedExpiredAndTampered` |
| N47 | Điều kiện giới tính | `GenderEligibilityTests.SelfRegistrationEnforcesGenderEligibilityAndMissingProfileRule`<br>`GenderEligibilityTests.AiConfirmReChecksGenderEligibilityOnServer` |
| N48 | Nhắc lịch một lần | `ReminderAuditCorrectionPostgresTests.ActiveRegistrationsAreRemindedOnceTwoDaysBeforeTheStart` |
| N49 | Nhật ký theo từng cán bộ | `ReminderAuditCorrectionPostgresTests.EachAdminIsAuditedAndRepeatedOrRejectedRequestsAddNothing` |
| N50 | Duyệt phiếu điều chỉnh | `ReminderAuditCorrectionTests.AHalfSessionSlipIsAppliedOnceByAnotherAdmin`<br>`ReminderAuditCorrectionPostgresTests.ASlipNotifiesTheOtherAdminAndConcurrentApprovalsApplyItOnce` |
| N51 | Báo cáo và quyền xem | `LaborReportPostgresTests.PaginationAndExportRespectFiltersAndSorting`<br>`LaborReportPostgresTests.StudentCannotAccessAdminReport` |
| N52 | Lời mời chỉ tới người đăng ký được | `AnnouncementPostgresTests.InvitationReachesOnlyStudentsWhoCouldRegisterNow`<br>`AnnouncementPostgresTests.ClassPriorityWindowLimitsInvitationsToThatClass` |
| N53 | Chỉ người còn thiếu buổi | `AnnouncementPostgresTests.MissingSessionFilterUsesTheLedgerAndTheReducedRequirement` |
| N54 | Nhắn người đã đăng ký | `AnnouncementPostgresTests.ParticipantsAreNotifiedAfterRegistrationClosesButInvitationsAreRefused` |
| N55 | Giới hạn số lần gửi | `AnnouncementPostgresTests.LimitsHoldForSimultaneousRequestsAndAcrossTheDay` |
| N56 | Quyền gửi và nhật ký | `AnnouncementPostgresTests.OnlyAdminsCanSendAndOnlySuccessfulSendsAreAudited` |
| N57 | Thông báo chung tự ẩn khi hết hạn | `NoticePostgresTests.NoticeIsShownUntilTheEndOfItsLastDayInVietnam` |
| N58 | Thứ tự tin ghim và tin mới | `NoticePostgresTests.PinnedNoticesComeFirstThenTheNewest` |
| N59 | Khách đọc, chỉ cán bộ đăng | `NoticePostgresTests.GuestsReadWithoutAuthorWhileOnlyAdminsWriteAndEachChangeIsAudited` |
| N60 | Kiểm tra dữ liệu và tin đã gỡ | `NoticePostgresTests.InputIsValidatedAndRemovedNoticesCannotBeChanged` |
| N61 | Xóa đợt nháp, quyền và nhật ký | `HttpActivityTests.OnlyAdminCanDeleteDraftAndAuditIsWrittenExactlyOnce` |
| N62 | Giữ đợt đã công bố hoặc có dữ liệu | `HttpActivityTests.DeletionPreservesPublishedActivities`<br>`HttpActivityTests.EvenCancelledRegistrationHistoryBlocksDraftDeletion` |
| N63 | Mở và xóa cùng lúc | `HttpActivityTests.ConcurrentOpeningAndDraftDeletionCannotBothSucceed` |

N02, N03, N12–N16, N19, N25, N28, N39, N41, N52, N53, N55, N59 và N61 còn được đi qua trên giao diện trong `frontend/e2e/workflow.spec.ts`.
