using ClosedXML.Excel;
using StudentLabor.Application;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Catalog;
using StudentLabor.Application.Features.Identity;
using StudentLabor.Domain;
using StudentLabor.Infrastructure.Excel;
using Xunit;

namespace StudentLabor.Tests.Unit;

public sealed class StudentImportTests
{
    private static byte[] BuildWorkbook(
        string[] headers,
        IEnumerable<string?[]> rows,
        string sheetName = "DanhSachSinhVien")
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetName);
        for (var col = 0; col < headers.Length; col++)
        {
            ws.Cell(1, col + 1).Value = headers[col];
        }

        var rowIdx = 2;
        foreach (var row in rows)
        {
            for (var col = 0; col < row.Length; col++)
            {
                var cell = ws.Cell(rowIdx, col + 1);
                cell.Style.NumberFormat.Format = "@";
                cell.Value = row[col] ?? "";
            }
            rowIdx++;
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static (StudentImportService Service, FakeImportRepo Repo, ApplicationScenario Scenario) CreateSetup(
        StudentImportSettings? settings = null)
    {
        var scenario = new ApplicationScenario();
        var repo = new FakeImportRepo(scenario.Store);
        var codec = new ClosedXmlStudentExcelCodec();
        var service = new StudentImportService(
            codec,
            repo,
            scenario.Catalog,
            new FakePasswordAdapter(),
            new PassThroughTransaction(),
            scenario.Clock,
            settings);
        return (service, repo, scenario);
    }

    [Fact]
    public async Task GenerateTemplateProducesValidXlsxAndPreservesLeadingZerosWhenParsed()
    {
        var (service, _, scenario) = CreateSetup();
        var cntt = await scenario.Catalog.CreateFacultyAsync(new("Công nghệ thông tin"), default);
        await scenario.Catalog.CreateClassAsync(new(cntt.Id, "DHCNTT23A"), default);

        var bytes = await service.GenerateTemplateAsync(default);
        Assert.NotEmpty(bytes);

        var codec = new ClosedXmlStudentExcelCodec();
        using var ms = new MemoryStream(bytes);
        var rows = codec.Parse(ms, StudentImportService.MaxRows);
        Assert.Equal(2, rows.Count);
        Assert.Equal(2, rows[0].RowNumber);
        Assert.Equal("SVDEMO01", rows[0].StudentCode);
        Assert.Equal("0901234567", rows[0].Phone);

        // Leading zeros in StudentCode and Phone are preserved as text.
        var leadingZeroXlsx = BuildWorkbook(
            ["MaSinhVien", "HoTen", "Khoa", "Lop", "SoDienThoai"],
            [["0023410001", "Nguyễn Văn A", "Công nghệ thông tin", "DHCNTT23A", "0901234567"]]);
        using var lzStream = new MemoryStream(leadingZeroXlsx);
        var lzRows = codec.Parse(lzStream, StudentImportService.MaxRows);
        Assert.Equal("0023410001", lzRows[0].StudentCode);
        Assert.Equal("0901234567", lzRows[0].Phone);
    }

    [Fact]
    public async Task PreviewValidatesRequiredFieldsCatalogPairDuplicatesAndOptionalFieldsWithoutWriting()
    {
        var (service, repo, scenario) = CreateSetup();
        var cntt = await scenario.Catalog.CreateFacultyAsync(new("Công nghệ thông tin"), default);
        var kinhTe = await scenario.Catalog.CreateFacultyAsync(new("Kinh tế"), default);
        await scenario.Catalog.CreateClassAsync(new(cntt.Id, "DHCNTT23A"), default);
        await scenario.Catalog.CreateClassAsync(new(kinhTe.Id, "DHKT23A"), default);

        var headers = new[]
        {
            "MaSinhVien", "HoTen", "Khoa", "Lop",
            "NganhHoc", "KhoaHoc", "GioiTinh", "EmailTruong", "SoDienThoai"
        };
        var xlsx = BuildWorkbook(headers, [
            // Row 2: valid (case-insensitive catalog canonicalized)
            ["0023410101", "Nguyễn Văn Một", "công nghệ thông tin", "dhcntt23a", "CNTT", "K23", "Nam", "mot@demo.edu.vn", "0901111111"],
            // Row 3: missing required FullName + mismatched Faculty/Class
            ["0023410102", "", "Công nghệ thông tin", "DHKT23A", "", "", "Nữ", "", ""],
            // Row 4: duplicate StudentCode within file (matches Row 2)
            ["0023410101", "Trùng Mã", "Công nghệ thông tin", "DHCNTT23A", "", "", "", "", ""],
            // Row 5: duplicate existing StudentCode in DB (scenario.Store.Student.StudentCode = "SV001")
            [scenario.Store.Student.StudentCode, "Trùng DB", "Công nghệ thông tin", "DHCNTT23A", "", "", "", "", ""],
            // Row 6: invalid gender, email, phone
            ["0023410106", "Sai Tùy Chọn", "Công nghệ thông tin", "DHCNTT23A", "", "", "Khác", "not-an-email", "abc"],
        ]);

        using var ms = new MemoryStream(xlsx);
        var preview = await service.PreviewAsync(ms, default);

        Assert.Equal(5, preview.TotalRows);
        Assert.Equal(0, preview.ValidRows); // Row 2 also has duplicate-in-file error with Row 4
        Assert.Equal(5, preview.ErrorRows);
        Assert.False(preview.CanConfirm);
        Assert.Empty(repo.InsertedBatches);

        Assert.Contains(preview.Errors, e => e.RowNumber == 2 && e.Field == "MaSinhVien");
        Assert.Contains(preview.Errors, e => e.RowNumber == 3 && e.Field == "HoTen");
        Assert.Contains(preview.Errors, e => e.RowNumber == 3 && e.Field == "Lop");
        Assert.Contains(preview.Errors, e => e.RowNumber == 4 && e.Field == "MaSinhVien");
        Assert.Contains(preview.Errors, e => e.RowNumber == 5 && e.Field == "MaSinhVien");
        Assert.Contains(preview.Errors, e => e.RowNumber == 6 && e.Field == "GioiTinh");
        Assert.Contains(preview.Errors, e => e.RowNumber == 6 && e.Field == "EmailTruong");
        Assert.Contains(preview.Errors, e => e.RowNumber == 6 && e.Field == "SoDienThoai");
    }

    [Fact]
    public async Task ConfirmInsertsValidRowsAtomicallyWithUniqueRandomPasswordsAndRejectsWhenAnyRowFails()
    {
        var (service, repo, scenario) = CreateSetup();
        var cntt = await scenario.Catalog.CreateFacultyAsync(new("Công nghệ thông tin"), default);
        await scenario.Catalog.CreateClassAsync(new(cntt.Id, "DHCNTT23A"), default);

        var headers = new[] { "MaSinhVien", "HoTen", "Khoa", "Lop", "GioiTinh", "EmailTruong" };
        var validXlsx = BuildWorkbook(headers, [
            ["0023410201", "Sinh viên Một (DEMO)", "công nghệ thông tin", "dhcntt23a", "Nam", "sv1@demo.edu.vn"],
            ["0023410202", "Sinh viên Hai (DEMO)", "Công nghệ thông tin", "DHCNTT23A", "Nữ", "sv2@demo.edu.vn"],
        ]);

        using var previewStream = new MemoryStream(validXlsx);
        var preview = await service.PreviewAsync(previewStream, default);
        Assert.True(preview.CanConfirm);
        Assert.Equal(2, preview.ValidRows);
        Assert.Equal(0, preview.ErrorRows);

        using var confirmStream = new MemoryStream(validXlsx);
        var confirmed = await service.ConfirmAsync(confirmStream, default);

        Assert.Equal(2, confirmed.CreatedCount);
        Assert.Equal(2, confirmed.Credentials.Count);
        Assert.Single(repo.InsertedBatches);
        Assert.Equal(2, repo.InsertedBatches[0].Count);

        // Canonical names, email-formatted lowercase username, unique 14-char passwords
        Assert.Equal("0023410201", confirmed.Credentials[0].StudentCode);
        Assert.Equal("sv1@demo.edu.vn", confirmed.Credentials[0].Username);
        Assert.Equal("Công nghệ thông tin", confirmed.Credentials[0].Faculty);
        Assert.Equal("DHCNTT23A", confirmed.Credentials[0].ClassName);
        Assert.Equal(14, confirmed.Credentials[0].InitialPassword.Length);
        Assert.NotEqual(confirmed.Credentials[0].InitialPassword, confirmed.Credentials[1].InitialPassword);

        // Re-confirming the same file fails because codes now exist in store; 0 additional inserts
        using var retryStream = new MemoryStream(validXlsx);
        var ex = await Assert.ThrowsAsync<AppException>(() => service.ConfirmAsync(retryStream, default));
        Assert.Equal("IMPORT_VALIDATION_FAILED", ex.Code);
        Assert.Single(repo.InsertedBatches);
    }

    [Fact]
    public async Task ParseRejectsMissingHeadersCorruptedFileAndOver500Rows()
    {
        var (service, _, _) = CreateSetup();

        // Corrupted file
        using (var badStream = new MemoryStream("not-an-xlsx-file"u8.ToArray()))
        {
            var ex = await Assert.ThrowsAsync<AppException>(() => service.PreviewAsync(badStream, default));
            Assert.Equal("INVALID_EXCEL_FILE", ex.Code);
        }

        // Missing required header "Lop"
        var missingHeader = BuildWorkbook(["MaSinhVien", "HoTen", "Khoa"], [["SV901", "A", "CNTT"]]);
        using (var ms = new MemoryStream(missingHeader))
        {
            var ex = await Assert.ThrowsAsync<AppException>(() => service.PreviewAsync(ms, default));
            Assert.Equal("MISSING_EXCEL_COLUMNS", ex.Code);
        }

        // Exceeds 500 rows
        var tooManyRows = Enumerable.Range(1, 501)
            .Select(i => new string?[] { $"SV{i:D4}", $"SV {i}", "CNTT", "DEMO01" })
            .ToArray();
        var bigXlsx = BuildWorkbook(["MaSinhVien", "HoTen", "Khoa", "Lop"], tooManyRows);
        using (var ms = new MemoryStream(bigXlsx))
        {
            var ex = await Assert.ThrowsAsync<AppException>(() => service.PreviewAsync(ms, default));
            Assert.Equal("EXCEL_TOO_MANY_ROWS", ex.Code);
        }
    }

    [Fact]
    public async Task ConfirmUsesConfiguredDefaultInitialPasswordWhenValidAndRejectsWeakConfiguredPassword()
    {
        var validDefault = "Dthu@123456789";
        var (service, repo, scenario) = CreateSetup(new StudentImportSettings($"  {validDefault}  "));
        var cntt = await scenario.Catalog.CreateFacultyAsync(new("Công nghệ thông tin"), default);
        await scenario.Catalog.CreateClassAsync(new(cntt.Id, "DHCNTT23A"), default);

        var headers = new[] { "MaSinhVien", "HoTen", "Khoa", "Lop" };
        var validXlsx = BuildWorkbook(headers, [
            ["0023410301", "Sinh viên Cấu Hình 1 (DEMO)", "Công nghệ thông tin", "DHCNTT23A"],
            ["0023410302", "Sinh viên Cấu Hình 2 (DEMO)", "Công nghệ thông tin", "DHCNTT23A"],
        ]);

        using (var confirmStream = new MemoryStream(validXlsx))
        {
            var confirmed = await service.ConfirmAsync(confirmStream, default);
            Assert.Equal(2, confirmed.CreatedCount);
            Assert.Equal("0023410301@student.dthu.edu.vn", confirmed.Credentials[0].Username);
            Assert.Equal("0023410302@student.dthu.edu.vn", confirmed.Credentials[1].Username);
            Assert.All(confirmed.Credentials, cred => Assert.Equal(validDefault, cred.InitialPassword));
            Assert.Single(repo.InsertedBatches);
            Assert.All(repo.InsertedBatches[0], item => Assert.Equal("HASH:" + validDefault, item.Account.PasswordHash));
        }

        // Weak configured password violating PasswordRules is rejected before inserting any records.
        foreach (var weak in new[] { "12345", "123456", "password" })
        {
            var (weakService, weakRepo, weakScenario) = CreateSetup(new StudentImportSettings(weak));
            var weakFac = await weakScenario.Catalog.CreateFacultyAsync(new("Công nghệ thông tin"), default);
            await weakScenario.Catalog.CreateClassAsync(new(weakFac.Id, "DHCNTT23A"), default);

            using var stream = new MemoryStream(validXlsx);
            var ex = await Assert.ThrowsAsync<AppException>(() => weakService.ConfirmAsync(stream, default));
            Assert.Equal("INVALID_IMPORT_DEFAULT_PASSWORD", ex.Code);
            Assert.Equal(400, ex.Status);
            Assert.Empty(weakRepo.InsertedBatches);
        }
    }

    [Fact]
    public async Task ImportGeneratesEmailFormattedUsernameWithFallbackDuplicateCheckAndMaxLengthValidation()
    {
        var (service, repo, scenario) = CreateSetup();
        var cntt = await scenario.Catalog.CreateFacultyAsync(new("Công nghệ thông tin"), default);
        await scenario.Catalog.CreateClassAsync(new(cntt.Id, "DHCNTT23A"), default);

        // (a) Row with EmailTruong uses lowercased email as Username (and stores unverified SchoolEmail);
        // (b) Row with blank EmailTruong generates {maSinhVien}@student.dthu.edu.vn while keeping SchoolEmail null.
        var headers = new[] { "MaSinhVien", "HoTen", "Khoa", "Lop", "EmailTruong" };
        var validXlsx = BuildWorkbook(headers, [
            ["0023412001", "SV Có Email (DEMO)", "Công nghệ thông tin", "DHCNTT23A", "  SV.CoEmail@Student.DTHU.Edu.Vn  "],
            ["0023412002", "SV Không Email (DEMO)", "Công nghệ thông tin", "DHCNTT23A", ""],
        ]);

        using (var ms = new MemoryStream(validXlsx))
        {
            var confirmed = await service.ConfirmAsync(ms, default);
            Assert.Equal(2, confirmed.CreatedCount);
            Assert.Equal("sv.coemail@student.dthu.edu.vn", confirmed.Credentials[0].Username);
            Assert.Equal("0023412002@student.dthu.edu.vn", confirmed.Credentials[1].Username);

            var inserted = Assert.Single(repo.InsertedBatches);
            Assert.Equal("SV.CoEmail@Student.DTHU.Edu.Vn", inserted[0].Student.SchoolEmail);
            Assert.Null(inserted[0].Student.SchoolEmailVerifiedAt);
            Assert.Null(inserted[1].Student.SchoolEmail);
            Assert.Null(inserted[1].Student.SchoolEmailVerifiedAt);
        }

        // (c) Duplicate EmailTruong across two different students in the same file is rejected.
        var dupEmailXlsx = BuildWorkbook(headers, [
            ["0023412011", "SV Trùng Email 1", "Công nghệ thông tin", "DHCNTT23A", "shared@student.dthu.edu.vn"],
            ["0023412012", "SV Trùng Email 2", "Công nghệ thông tin", "DHCNTT23A", "SHARED@student.dthu.edu.vn"],
        ]);
        using (var ms = new MemoryStream(dupEmailXlsx))
        {
            var preview = await service.PreviewAsync(ms, default);
            Assert.False(preview.CanConfirm);
            Assert.Equal(2, preview.ErrorRows);
            Assert.Contains(preview.Errors, e => e.RowNumber == 2 && e.Field == "EmailTruong");
            Assert.Contains(preview.Errors, e => e.RowNumber == 3 && e.Field == "EmailTruong");
        }

        // (d) EmailTruong longer than 100 characters is rejected cleanly (users.Username max length is 100).
        var longEmail = new string('a', 85) + "@student.dthu.edu.vn"; // 105 chars
        var longEmailXlsx = BuildWorkbook(headers, [
            ["0023412021", "SV Email Quá Dài", "Công nghệ thông tin", "DHCNTT23A", longEmail],
        ]);
        using (var ms = new MemoryStream(longEmailXlsx))
        {
            var preview = await service.PreviewAsync(ms, default);
            Assert.False(preview.CanConfirm);
            Assert.Equal(1, preview.ErrorRows);
            Assert.Contains(preview.Errors, e => e.RowNumber == 2 && e.Field == "EmailTruong" && e.Reason.Contains("100"));
        }
    }

    private sealed class FakeImportRepo(MemoryPorts store) : IStudentImportRepository
    {
        private readonly HashSet<string> _codes = new(StringComparer.OrdinalIgnoreCase) { store.Student.StudentCode };
        private readonly HashSet<string> _usernames = new(StringComparer.OrdinalIgnoreCase) { store.Student.StudentCode.ToLowerInvariant() };
        public List<IReadOnlyList<(UserAccount Account, Student Student)>> InsertedBatches { get; } = [];

        public Task<HashSet<string>> FindExistingStudentCodesAsync(IReadOnlyCollection<string> studentCodes, CancellationToken ct) =>
            Task.FromResult(studentCodes.Where(_codes.Contains).ToHashSet(StringComparer.OrdinalIgnoreCase));

        public Task<HashSet<string>> FindExistingUsernamesAsync(IReadOnlyCollection<string> usernames, CancellationToken ct) =>
            Task.FromResult(usernames.Where(_usernames.Contains).ToHashSet(StringComparer.OrdinalIgnoreCase));

        public Task AddBatchAsync(IReadOnlyList<(UserAccount Account, Student Student)> items, CancellationToken ct)
        {
            InsertedBatches.Add(items);
            foreach (var (account, student) in items)
            {
                _usernames.Add(account.Username);
                _codes.Add(student.StudentCode);
            }
            return Task.CompletedTask;
        }
    }

    private sealed class FakePasswordAdapter : IPasswordAdapter
    {
        public string Hash(UserAccount user, string password) => "HASH:" + password;
        public bool Verify(UserAccount? user, string password) => user is not null && user.PasswordHash == "HASH:" + password;
    }

    private sealed class PassThroughTransaction : ITransaction
    {
        public Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct) => action(ct);
    }
}
