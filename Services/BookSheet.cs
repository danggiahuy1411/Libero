using ClosedXML.Excel;
using Libero.Shared.DTOs;
using System.IO;

namespace Libero.Services;

public static class BookSheet
{
    private static readonly string[] Headers=["ISBN","Tên sách","Tác giả","Mã danh mục","Giá bán","Tồn kho","Giá vốn"];

    public static void Write(string path,List<ImportRow> rows)
    {
        using var file=new XLWorkbook();
        var sheet=file.AddWorksheet("Sách");
        sheet.Column(1).Style.NumberFormat.Format="@";
        for (int i=0;i<Headers.Length;i++) sheet.Cell(1,i+1).Value=Headers[i];
        int n=1;
        foreach (var row in rows)
        {
            n++;
            sheet.Cell(n,1).Value=row.Isbn;
            sheet.Cell(n,2).Value=row.Title;
            sheet.Cell(n,3).Value=row.Author;
            sheet.Cell(n,4).Value=row.CategoryId;
            sheet.Cell(n,5).Value=row.Price;
            sheet.Cell(n,6).Value=row.Quantity;
            sheet.Cell(n,7).Value=row.UnitCost;
        }
        sheet.Range(1,1,1,7).Style.Fill.BackgroundColor=XLColor.DarkGreen;
        sheet.Range(1,1,1,7).Style.Font.FontColor=XLColor.White;
        sheet.Columns(1,7).Width=20;
        sheet.Column(2).Width=44;
        sheet.Column(3).Width=28;
        sheet.SheetView.FreezeRows(1);
        file.SaveAs(path);
    }

    public static List<ImportRow> Read(string path)
    {
        using var file=new XLWorkbook(path);
        var sheet=file.Worksheet(1);
        for (int i=0;i<Headers.Length;i++)
            if (sheet.Cell(1,i+1).GetString().Trim()!=Headers[i]) throw new InvalidDataException("Sai cột "+Headers[i]+". Hãy dùng tệp mẫu.");
        int last=sheet.LastRowUsed()?.RowNumber() ?? 0;
        if (last is <2 or >1001) throw new InvalidDataException("Tệp cần từ 1 đến 1.000 dòng sách.");
        var rows=new List<ImportRow>();
        for (int n=2;n<=last;n++)
        {
            var row=sheet.Row(n);
            if (row.Cells(1,7).Any(c=>c.HasFormula) || !row.Cell(4).TryGetValue<int>(out var category)
                || !row.Cell(5).TryGetValue<decimal>(out var price) || !row.Cell(6).TryGetValue<int>(out var qty)
                || !row.Cell(7).TryGetValue<decimal>(out var cost))
                throw new InvalidDataException($"Dòng {n} chứa công thức hoặc sai định dạng số.");
            rows.Add(new ImportRow(row.Cell(1).GetString(),row.Cell(2).GetString(),row.Cell(3).GetString(),category,price,qty,cost));
        }
        return rows;
    }
}