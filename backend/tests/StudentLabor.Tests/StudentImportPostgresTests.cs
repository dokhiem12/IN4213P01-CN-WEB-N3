using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using StudentLabor.Application.Features.Catalog;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Infrastructure.Persistence;
using Xunit;

namespace StudentLabor.Tests;

[Trait("Category", "Postgres")]
public sealed class StudentImportPostgresTests(ApiTestFixture fixture) : IClassFixture<ApiTestFixture>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static byte[] BuildXlsx(IEnumerable<string?[]> rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("DanhSachSinhVien");
        string[] headers =
        [
            "MaSinhVien", "HoTen", "Khoa", "Lop",
            "NganhHoc", "KhoaHoc", "GioiTinh", "EmailTruong", "SoDienThoai"
        ];
        for (var col = 0; col < headers.Length; col++)
            ws.Cell(1, col + 1).Value = headers[col];

        var r = 2;
        foreach (var row in rows)
        {
            for (var col = 0; col < row.Length; col++)
            {
                var cell = ws.Cell(r, col + 1);
                cell.Style.NumberFormat.Format = "@";
                cell.Value = row[col] ?? "";
            }
            r++;
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private async Task<HttpResponseMessage> UploadXlsxAsync(string path, byte[] bytes, string user = "admin", string fileName = "students.xlsx")
    {
        var session = await fixture.LoginAsync(user);
        using var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(fileContent, "file", fileName);

        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
        request.Headers.Authorization = new("Bearer", session.AccessToken);
        return await fixture.Client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> SendJsonAsync(HttpMethod method, string path, string user = "admin", object? body = null)
    {
        var session = await fixture.LoginAsync(user);
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new("Bearer", session.AccessToken);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await fixture.Client.SendAsync(request);
    }

    [Fact]
    public async Task BulkImport40DemoStudentsAuthenticatesGeneratedPasswordsAndEnforcesAtomicityAndAuth()
    {
        // 1. Student role receives 403 Forbidden on all 3 import endpoints.
        var studentSession = await fixture.LoginAsync("sinhvien1");
        using (var tplReq = new HttpRequestMessage(HttpMethod.Get, "/api/admin/students/import/template"))
        {
            tplReq.Headers.Authorization = new("Bearer", studentSession.AccessToken);
            Assert.Equal(HttpStatusCode.Forbidden, (await fixture.Client.SendAsync(tplReq)).StatusCode);
        }
        var dummyXlsx = BuildXlsx([["IMP403", "Blocked", "CNTT (DEMO)", "DEMO01", "", "", "", "", ""]]);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadXlsxAsync("/api/admin/students/import/preview", dummyXlsx, "sinhvien1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadXlsxAsync("/api/admin/students/import/confirm", dummyXlsx, "sinhvien1")).StatusCode);

        // 2. Ensure catalog entry exists for bulk import.
        var fRes = await SendJsonAsync(HttpMethod.Post, "/api/admin/catalog/faculties", body: new CreateFacultyInput("Khoa Nhập Excel (DEMO)"));
        fRes.EnsureSuccessStatusCode();
        var faculty = (await fRes.Content.ReadFromJsonAsync<AcademicFacultyDto>(JsonOptions))!;
        (await SendJsonAsync(HttpMethod.Post, "/api/admin/catalog/classes", body: new CreateClassInput(faculty.Id, "DHIMP23A"))).EnsureSuccessStatusCode();

        // 3. File with 1 invalid row inserts 0 records.
        var invalidBatch = BuildXlsx([
            ["00990001", "Hợp lệ nhưng cùng tệp lỗi", "Khoa Nhập Excel (DEMO)", "DHIMP23A", "CNTT", "K23", "Nam", "", ""],
            ["00990002", "Sai lớp", "Khoa Nhập Excel (DEMO)", "KHONG_TON_TAI", "CNTT", "K23", "Nữ", "", ""]
        ]);
        var badPreviewRes = await UploadXlsxAsync("/api/admin/students/import/preview", invalidBatch);
        badPreviewRes.EnsureSuccessStatusCode();
        var badPreview = (await badPreviewRes.Content.ReadFromJsonAsync<StudentImportPreviewDto>(JsonOptions))!;
        Assert.False(badPreview.CanConfirm);
        Assert.Equal(1, badPreview.ErrorRows);

        var badConfirmRes = await UploadXlsxAsync("/api/admin/students/import/confirm", invalidBatch);
        Assert.Equal(HttpStatusCode.BadRequest, badConfirmRes.StatusCode);
        var insertedFromBad = await fixture.Database.Use<LaborDbContext, int>(db =>
            db.Students.CountAsync(s => s.StudentCode == "00990001" || s.StudentCode == "00990002"));
        Assert.Equal(0, insertedFromBad);

        // 4. Import 40 valid DEMO students and verify generated passwords authenticate via /api/auth/login.
        var fortyRows = Enumerable.Range(1, 40)
            .Select(i => new string?[]
            {
                $"002400{i:D4}",
                $"Sinh viên Excel {i} (DEMO)",
                "Khoa Nhập Excel (DEMO)",
                "DHIMP23A",
                "Công nghệ thông tin",
                "K24",
                i % 2 == 0 ? "Nữ" : "Nam",
                $"excel.demo.{i}@example.edu.vn",
                $"090900{i:D4}"
            })
            .ToArray();
        var fortyXlsx = BuildXlsx(fortyRows);
        var confirmRes = await UploadXlsxAsync("/api/admin/students/import/confirm", fortyXlsx);
        confirmRes.EnsureSuccessStatusCode();
        var confirmed = (await confirmRes.Content.ReadFromJsonAsync<StudentImportConfirmDto>(JsonOptions))!;
        Assert.Equal(40, confirmed.CreatedCount);
        Assert.Equal(40, confirmed.Credentials.Count);

        var firstCred = confirmed.Credentials[0];
        Assert.Equal("excel.demo.1@example.edu.vn", firstCred.Username);
        var loginRes = await fixture.Client.PostAsJsonAsync("/api/auth/login", new LoginInput(firstCred.Username, firstCred.InitialPassword));
        loginRes.EnsureSuccessStatusCode();

        // 5. Conflict created between preview and confirm fails atomically with 0 new rows inserted.
        var raceBatch = BuildXlsx([
            ["00249901", "Race SV 1 (DEMO)", "Khoa Nhập Excel (DEMO)", "DHIMP23A", "", "", "", "", ""],
            ["00249902", "Race SV 2 (DEMO)", "Khoa Nhập Excel (DEMO)", "DHIMP23A", "", "", "", "", ""]
        ]);
        var racePreviewRes = await UploadXlsxAsync("/api/admin/students/import/preview", raceBatch);
        racePreviewRes.EnsureSuccessStatusCode();
        var racePreview = (await racePreviewRes.Content.ReadFromJsonAsync<StudentImportPreviewDto>(JsonOptions))!;
        Assert.True(racePreview.CanConfirm);

        // Another admin creates 00249902 before confirm runs.
        (await SendJsonAsync(HttpMethod.Post, "/api/admin/students", body: new StudentInput(
            "00249902", "Existing Race SV 2", "DHIMP23A", "Khoa Nhập Excel (DEMO)", "00249902", "test-only-password")))
            .EnsureSuccessStatusCode();

        var raceConfirmRes = await UploadXlsxAsync("/api/admin/students/import/confirm", raceBatch);
        Assert.True(raceConfirmRes.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict);
        var raceInserted = await fixture.Database.Use<LaborDbContext, int>(db =>
            db.Students.CountAsync(s => s.StudentCode == "00249901"));
        Assert.Equal(0, raceInserted);

        // 6. Non-import endpoint still enforces 32 KB body limit while import accepts > 32 KB.
        var adminSession = await fixture.LoginAsync("admin");
        var hugeJson = "{\"name\":\"" + new string('A', 40_000) + "\"}";
        using (var bigReq = new HttpRequestMessage(HttpMethod.Post, "/api/admin/catalog/faculties")
        {
            Content = new StringContent(hugeJson, Encoding.UTF8, "application/json")
        })
        {
            bigReq.Headers.Authorization = new("Bearer", adminSession.AccessToken);
            var bigRes = await fixture.Client.SendAsync(bigReq);
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, bigRes.StatusCode);
        }

        // Build an xlsx > 32 KB (unique non-compressible text across 450 rows) and verify preview accepts it (> 32 KB).
        var largeRows = Enumerable.Range(1, 450)
            .Select(i => new string?[]
            {
                $"002500{i:D4}",
                $"SV {i} {Guid.NewGuid():N} {Guid.NewGuid():N}",
                "Khoa Nhập Excel (DEMO)",
                "DHIMP23A",
                $"Ngành {Guid.NewGuid():N} {Guid.NewGuid():N}",
                "K25",
                "Nam",
                $"large.{i}.{Guid.NewGuid():N}@example.edu.vn",
                $"091200{i:D4}"
            })
            .ToArray();
        var largeXlsx = BuildXlsx(largeRows);
        Assert.True(largeXlsx.Length > 32_768, $"Expected test xlsx > 32KB, got {largeXlsx.Length} bytes");
        var largePreviewRes = await UploadXlsxAsync("/api/admin/students/import/preview", largeXlsx);
        largePreviewRes.EnsureSuccessStatusCode();
    }
}
