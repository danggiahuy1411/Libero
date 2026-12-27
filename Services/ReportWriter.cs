using ClosedXML.Excel;
using Libero.Shared.DTOs;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using System.IO;

namespace Libero.Services;

public static class ReportWriter
{
    private record Table(string Name, string[] Columns, IEnumerable<object[]> Rows);

    private static IEnumerable<Table> Tables(SalesReport r)
    {
        yield return new("Tổng quan", ["Chỉ tiêu", "Giá trị"], new object[][]
        {
            ["Doanh thu (đ)", r.Revenue], ["Doanh thu kỳ trước cùng số ngày (đ)", r.PriorRevenue],
            ["Đơn mới", r.Created], ["Đơn đã thu tiền", r.Completed], ["Đơn hủy", r.Cancelled], ["Đơn đã nhận hoàn", r.Returned],
            ["Số cuốn bán", r.Products.Sum(x => x.Units)],
            ["Khách hàng hiện tại", r.Customers], ["Nhân viên hiện tại", r.Staff],
            ["Quản trị viên hiện tại", r.Admins], ["Tài khoản đang khóa", r.Locked]
        });
        yield return new("Theo ngày", ["Ngày", "Đơn hoàn thành", "Doanh thu (đ)"],
            r.Trend.Select(p => new object[] { p.Date.ToString("dd/MM/yyyy"), p.Sales, p.Revenue }));
        yield return new("Sách bán", ["Tên sách", "Mã", "Số cuốn", "Doanh thu (đ)"],
            r.Products.Select(p => new object[] { p.Title, p.BookId, p.Units, p.Revenue }));
        yield return new("Nhân viên", ["Nhân viên", "Đơn hoàn thành", "Doanh thu (đ)"],
            r.ByStaff.Select(s => new object[] { s.Username, s.Orders, s.Revenue }));
        yield return new("Tồn kho hiện tại", ["Danh mục", "Đầu sách", "Cuốn", "Sắp hết", "Hết", "Giá bán × tồn (đ)"],
            r.Stock.Select(s => new object[] { s.Category, s.Titles, s.Units, s.Low, s.Empty, s.RetailValue }));
    }

    private static string Caption(SalesReport r) =>
        $"{r.From:dd/MM/yyyy} – {r.To:dd/MM/yyyy}   |   Số liệu lúc {r.GeneratedAt.AddHours(7):HH:mm dd/MM/yyyy} (UTC+7)";

    public static void Write(SalesReport report, string path, bool pdf) =>
        Write(Tables(report), Caption(report), path, pdf);

    public static void Write(FinanceReport report, string path, bool pdf) =>
        Write(FinanceTables(report), $"{report.From:dd/MM/yyyy} – {report.To:dd/MM/yyyy}   |   Chốt số liệu {report.GeneratedAt.AddHours(7):HH:mm dd/MM/yyyy} (UTC+7)", path, pdf);

    private static IEnumerable<Table> FinanceTables(FinanceReport r)
    {
        var s=r.Statement;
        var m=s.Margin;
        yield return new("Kết quả kinh doanh", ["Chỉ tiêu", "Giá trị"], new object[][]
        {
            ["Tiền sách sau giảm và hoàn (đ)",m.Sales],["Giá vốn đã biết (đ)",m.Cost],
            ["Số cuốn thiếu giá vốn",m.MissingUnits],["Doanh số thiếu vốn (đ)",m.MissingSales],
            ["Phí giao hàng (đ)",s.Freight],["Thu khác (đ)",s.Income],["Chi phí (đ)",s.Expenses],["Thuế (đ)",s.Tax],
            ["Lãi ròng (đ)",s.Net.HasValue?(object)s.Net.Value:"Chưa đủ giá vốn"],
            ["Đã trả nhà cung cấp trong kỳ (đ)",s.Settlements],["Dư nợ hiện tại (đ)",r.Debts.Sum(d=>d.Due)]
        });
        yield return new("Sổ thu chi",["Nội dung","Ngày","Khoản","Số tiền (đ)","Phiếu nhập"],
            r.Ledger.Select(l=>new object[] { $"#{l.Id} · {l.Note}",l.At.AddHours(7).ToString("dd/MM/yyyy"),
                l.Kind switch { "Income"=>"Thu khác","Expense"=>"Chi phí","Tax"=>"Thuế",_=>"Trả NCC" },l.Amount,l.Receipt?.ToString()??"—" }));
        yield return new("Công nợ hiện tại",["Nhà cung cấp","Phiếu","Tổng (đ)","Đã trả (đ)","Còn nợ (đ)"],
            r.Debts.Select(d=>new object[]{d.Supplier,d.Number,d.Amount,d.Paid,d.Due}));
        yield return new("Ca mở trong kỳ",["Ca · Nhân viên · Ngày","Đầu ca","Bán hàng","Đếm két","Lệch"],
            r.Shifts.Select(c=>new object[] { $"#{c.Id} · NV {c.OperatorId} · {c.Opened.AddHours(7):dd/MM/yyyy}",c.Opening,c.Sales,
                c.Counted.HasValue?(object)c.Counted.Value:"Đang mở",c.Counted.HasValue?(object)(c.Counted.Value-c.Expected):"—" }));
        yield return new("Đối soát hiện tại",["Hạng mục","Mã","Dự kiến","Ghi nhận"],
            r.Issues.Select(c=>new object[] {c.Area,c.Id,c.Expected,c.Actual}));
    }

    private static void Write(IEnumerable<Table> tables,string caption,string path,bool pdf)
    {
        string temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!,
            $"{Guid.NewGuid():N}" + (pdf ? ".pdf" : ".xlsx"));
        try
        {
            if (pdf) Pdf(tables,caption,temp);
            else Excel(tables,caption,temp);
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private static void Excel(IEnumerable<Table> tables,string caption,string path)
    {
        using var workbook = new XLWorkbook();
        foreach (var table in tables)
        {
            var sheet = workbook.AddWorksheet(table.Name);
            int width = table.Columns.Length;
            sheet.Range(1, 1, 1, width).Merge().Value = "LIBERO   /   " + table.Name;
            sheet.Range(2, 1, 2, width).Merge().Value = caption;
            sheet.Row(1).Style.Font.SetBold().Font.SetFontSize(16);
            sheet.Row(1).Height = 28;
            for (int i = 0; i < width; i++)
            {
                sheet.Cell(4, i + 1).Value = table.Columns[i];
                sheet.Column(i + 1).Width = i == 0 ? 52 : 23;
            }
            var header = sheet.Range(4, 1, 4, width);
            header.Style.Fill.BackgroundColor = XLColor.FromHtml("#50382B");
            header.Style.Font.FontColor = XLColor.White;
            header.Style.Font.Bold = true;
            sheet.SheetView.FreezeRows(4);
            int row = 4;
            foreach (var values in table.Rows)
            {
                row++;
                for (int i = 0; i < values.Length; i++)
                {
                    var cell = sheet.Cell(row, i + 1);
                    if (values[i] is string text) cell.Value = text;
                    else
                    {
                        cell.Value = Convert.ToDouble(values[i]);
                        cell.Style.NumberFormat.Format = "#,##0.##";
                    }
                }
                if (row % 2 == 0) sheet.Range(row, 1, row, width).Style.Fill.BackgroundColor = XLColor.FromHtml("#F7F2EB");
            }
            if (row > 4) sheet.Range(4, 1, row, width).SetAutoFilter();
        }
        workbook.SaveAs(path);
    }

    private static void Pdf(IEnumerable<Table> tables,string caption,string path)
    {
        using var document = new PdfDocument();
        var title = new XFont("Segoe UI", 17, XFontStyleEx.Bold);
        var normal = new XFont("Segoe UI", 10);
        var ink = new XSolidBrush(XColor.FromArgb(71, 49, 35));
        foreach (var table in tables)
        {
            var rows = table.Rows.ToList();
            if (rows.Count == 0) rows.Add(["Không phát sinh"]);
            foreach (var pageRows in rows.Chunk(22))
            {
                var page = document.AddPage();
                page.Size = PdfSharp.PageSize.A4;
                page.Orientation = PdfSharp.PageOrientation.Landscape;
                using var g = XGraphics.FromPdfPage(page);
                g.DrawString("LIBERO   /   " + table.Name, title, ink, 32, 36);
                g.DrawString(caption, normal, ink, 32, 58);
                g.DrawString($"Trang {document.PageCount}", normal, ink, 748, 36);
                double first = table.Columns.Length > 4 ? 233 : 345;
                double rest = (776 - first) / (table.Columns.Length - 1);
                int y = 84;
                foreach (var values in new object[][] { table.Columns }.Concat(pageRows))
                {
                    bool header = y == 84;
                    if (header) g.DrawRectangle(ink, 32, y - 14, 776, 20);
                    for (int i = 0; i < values.Length; i++)
                    {
                        string value = values[i] is string t ? t.ReplaceLineEndings(" ") : $"{values[i]:#,##0.##}";
                        double max = (i == 0 ? first : rest) - 9;
                        if (g.MeasureString(value, normal).Width > max)
                        {
                            while (value.Length > 1 && g.MeasureString(value + "…", normal).Width > max)
                                value = value[..^1];
                            value += "…";
                        }
                        g.DrawString(value, normal, header ? XBrushes.White : ink, 36 + (i == 0 ? 0 : first + (i - 1) * rest), y);
                    }
                    y += 21;
                }
            }
        }
        document.Save(path);
    }
}
