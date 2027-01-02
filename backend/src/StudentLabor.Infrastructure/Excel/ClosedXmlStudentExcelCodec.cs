using ClosedXML.Excel;
using StudentLabor.Application;
using StudentLabor.Application.Features.Catalog;
using StudentLabor.Application.Features.Identity;

namespace StudentLabor.Infrastructure.Excel;

public sealed class ClosedXmlStudentExcelCodec : IStudentExcelCodec
{
    private static readonly string[] Columns =
    [
        "MaSinhVien", "HoTen", "Khoa", "Lop",
        "NganhHoc", "KhoaHoc", "GioiTinh", "EmailTruong", "SoDienThoai"
    ];

    private static readonly string[] RequiredColumns = ["MaSinhVien", "HoTen", "Khoa", "Lop"];

    public byte[] GenerateTemplate(IReadOnlyList<AcademicClassDto> catalogClasses)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("DanhSachSinhVien");

        for (var i = 0; i < Columns.Length; i++)
        {
            var cell = sheet.Cell(1, i + 1);
            cell.Value = Columns[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#E7F3EE");
            sheet.Column(i + 1).Style.NumberFormat.Format = "@";
        }

        var sampleFaculty = catalogClasses.FirstOrDefault()?.FacultyName ?? "CNTT (DEMO)";
        var sampleClass = catalogClasses.FirstOrDefault()?.Name ?? "DEMO01";

        var samples = new[]
        {
            new[] { "SVDEMO01", "Nguyễn Văn An (DEMO)", sampleFaculty, sampleClass, "Kỹ thuật phần mềm", "K24", "Nam", "svdemo01@example.edu", "0901234567" },
            new[] { "SVDEMO02", "Trần Thị Bình (DEMO)", sampleFaculty, sampleClass, "Khoa học máy tính", "K24", "Nữ", "svdemo02@example.edu", "0907654321" }
        };

        for (var r = 0; r < samples.Length; r++)
        {
            for (var c = 0; c < samples[r].Length; c++)
                sheet.Cell(r + 2, c + 1).SetValue(samples[r][c]);
        }

        sheet.Columns().AdjustToContents();

        var guide = workbook.Worksheets.Add("HuongDan");
        var guideRows = new (string Item, string Description)[]
        {
            ("Cột bắt buộc", "MaSinhVien, HoTen, Khoa, Lop"),
            ("Cột tùy chọn", "NganhHoc, KhoaHoc, GioiTinh, EmailTruong, SoDienThoai"),
            ("Tên đăng nhập", "Hệ thống dùng EmailTruong (chữ thường) nếu có nhập, hoặc tự tạo dạng {MaSinhVien}@student.dthu.edu.vn (chữ thường) và kiểm tra trùng cả mã sinh viên lẫn tên đăng nhập."),
            ("Khoa & Lớp", "Phải khớp chính xác với danh mục Khoa/Lớp đang hoạt động trong hệ thống."),
            ("Giới tính", "Để trống hoặc nhập 'Nam' / 'Nữ'."),
            ("Email trường", "Email nhập từ Excel được lưu ở trạng thái CHƯA xác minh."),
            ("Giới hạn", "Tối đa 500 dòng dữ liệu và dung lượng tệp tối đa 5 MB."),
            ("Lưu ý DEMO", "Xóa 2 dòng ví dụ DEMO trước khi nhập danh sách thật.")
        };
        guide.Cell(1, 1).Value = "Mục";
        guide.Cell(1, 2).Value = "Hướng dẫn";
        guide.Row(1).Style.Font.Bold = true;
        for (var i = 0; i < guideRows.Length; i++)
        {
            guide.Cell(i + 2, 1).SetValue(guideRows[i].Item);
            guide.Cell(i + 2, 2).SetValue(guideRows[i].Description);
        }
        guide.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public IReadOnlyList<ExcelStudentRow> Parse(Stream stream, int maxRows)
    {
        XLWorkbook workbook;
        try
        {
            workbook = new XLWorkbook(stream);
        }
        catch (Exception)
        {
            throw new AppException("INVALID_EXCEL_FILE", "Tệp không phải định dạng Excel (.xlsx) hợp lệ hoặc đã bị hỏng.", 400);
        }

        using (workbook)
        {
            var sheet = workbook.Worksheets.FirstOrDefault(w =>
                            string.Equals(w.Name, "DanhSachSinhVien", StringComparison.OrdinalIgnoreCase))
                        ?? workbook.Worksheets.FirstOrDefault();
            if (sheet is null)
                throw new AppException("EXCEL_EMPTY", "Tệp Excel không có trang tính dữ liệu.", 400);

            var headerRow = sheet.Row(1);
            var columnIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var lastCol = Math.Min(headerRow.LastCellUsed()?.Address.ColumnNumber ?? 0, 50);
            for (var col = 1; col <= lastCol; col++)
            {
                var header = headerRow.Cell(col).GetString().Trim();
                if (!string.IsNullOrEmpty(header) && !columnIndex.ContainsKey(header))
                    columnIndex[header] = col;
            }

            var missing = RequiredColumns.Where(c => !columnIndex.ContainsKey(c)).ToArray();
            if (missing.Length > 0)
            {
                throw new AppException(
                    "MISSING_EXCEL_COLUMNS",
                    $"Tệp Excel thiếu cột bắt buộc: {string.Join(", ", missing)}. Hãy tải lại tệp mẫu chuẩn.",
                    400);
            }

            string ReadCell(IXLRow row, string colName) =>
                columnIndex.TryGetValue(colName, out var idx) ? row.Cell(idx).GetString().Trim() : "";

            var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
            var rows = new List<ExcelStudentRow>();
            for (var rowNum = 2; rowNum <= lastRow; rowNum++)
            {
                var row = sheet.Row(rowNum);
                var code = ReadCell(row, "MaSinhVien");
                var name = ReadCell(row, "HoTen");
                var faculty = ReadCell(row, "Khoa");
                var className = ReadCell(row, "Lop");
                var major = ReadCell(row, "NganhHoc");
                var cohort = ReadCell(row, "KhoaHoc");
                var gender = ReadCell(row, "GioiTinh");
                var email = ReadCell(row, "EmailTruong");
                var phone = ReadCell(row, "SoDienThoai");

                if (string.IsNullOrEmpty(code) && string.IsNullOrEmpty(name) &&
                    string.IsNullOrEmpty(faculty) && string.IsNullOrEmpty(className) &&
                    string.IsNullOrEmpty(major) && string.IsNullOrEmpty(cohort) &&
                    string.IsNullOrEmpty(gender) && string.IsNullOrEmpty(email) &&
                    string.IsNullOrEmpty(phone))
                {
                    continue;
                }

                if (rows.Count >= maxRows)
                {
                    throw new AppException(
                        "EXCEL_TOO_MANY_ROWS",
                        $"Tệp Excel vượt quá giới hạn tối đa {maxRows} dòng dữ liệu.",
                        400);
                }

                rows.Add(new ExcelStudentRow(
                    rowNum, code, name, faculty, className,
                    string.IsNullOrEmpty(major) ? null : major,
                    string.IsNullOrEmpty(cohort) ? null : cohort,
                    string.IsNullOrEmpty(gender) ? null : gender,
                    string.IsNullOrEmpty(email) ? null : email,
                    string.IsNullOrEmpty(phone) ? null : phone));
            }

            if (rows.Count == 0)
                throw new AppException("EXCEL_EMPTY", "Tệp Excel không có dòng dữ liệu sinh viên nào.", 400);

            return rows;
        }
    }
}
