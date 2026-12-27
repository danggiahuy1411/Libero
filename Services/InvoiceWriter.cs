using Libero.Shared.DTOs;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Libero.Services;

public static class InvoiceWriter
{
    public static IEnumerable<string> Rows(Bill bill)
    {
        yield return $"LIBERO    /    PHIẾU BÁN HÀNG    #{bill.Id}";
        var method=bill.Method=="Cash" ? $"Tiền mặt · Ca #{bill.ShiftId}" : bill.Method;
        yield return $"Đặt ngày {bill.Date.ToUniversalTime().AddHours(7):dd/MM/yyyy HH:mm}   ·   {method}";
        yield return $"Khách hàng   {bill.Buyer}";
        foreach (var l in bill.Lines)
        {
            yield return $"#{l.Id}   {l.Title}";
            yield return $"    {l.Qty:N0} × {l.Price:N0} đ     −   {l.Discount:N0} đ     =   {l.Qty*l.Price-l.Discount:N0} đ";
        }
        yield return $"Đã giảm {bill.Discount:N0} đ    ·    Giao hàng {bill.Shipping:N0} đ";
        yield return $"Đã thanh toán {bill.Total:N0} đ    ·    Đã hoàn {bill.Refunded:N0} đ";
        if (bill.CashTendered is decimal cash)
            yield return $"Khách đưa {cash:N0} đ    ·    Trả lại {cash-bill.Total:N0} đ";
        yield return $"Thực thu   {bill.Total-bill.Refunded:N0} đ";
        yield return "Phiếu bán hàng nội bộ, không thay thế hóa đơn thuế.";
    }

    public static void Print(Bill bill)
    {
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true) return;
        var document = new FlowDocument { ColumnWidth = double.PositiveInfinity, FontSize = 14,
            PageWidth = dialog.PrintableAreaWidth, PageHeight = dialog.PrintableAreaHeight };
        foreach (var row in Rows(bill)) document.Blocks.Add(new Paragraph(new Run(row)));
        dialog.PrintDocument(((IDocumentPaginatorSource)document).DocumentPaginator, $"Libero #{bill.Id}");
    }

    public static void Pdf(Bill bill, string path)
    {
        using var doc = new PdfDocument();
        var font = new XFont("Segoe UI",11);
        var heading = new XFont("Segoe UI",16,XFontStyleEx.Bold);
        var lines = Rows(bill).SelectMany(s => s.Replace('\n',' ').Replace('\r',' ').Chunk(53)
            .Select(part => new string(part)));
        foreach (var pageLines in lines.Chunk(30))
        {
            var page = doc.AddPage();
            page.Size = PdfSharp.PageSize.A4;
            using var g = XGraphics.FromPdfPage(page);
            int y = 55;
            foreach (var line in pageLines)
            {
                g.DrawString(line,y == 55 && doc.PageCount == 1 ? heading : font,XBrushes.Black,35,y);
                y += 24;
            }
            g.DrawString($"Libero #{bill.Id}   ·   Trang {doc.PageCount}",font,XBrushes.Gray,35,810);
        }
        doc.Save(path);
    }
}