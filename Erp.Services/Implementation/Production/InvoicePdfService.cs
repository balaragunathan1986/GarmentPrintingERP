using System.Globalization;
using Erp.Domain.DTO;
using Erp.Domain.DTO.ProductionAndLogistics;
using Erp.Services.Implementation.Purchase;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace Erp.Services.Implementation.Production;

public class InvoicePdfService
{
    private static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");

    public byte[] GeneratePdf(InvoiceMasterDTO invoice, CompanyDTO company, SupplierDTO supplier,
        IReadOnlyCollection<ItemDTO> items, IReadOnlyCollection<UomDTO> units,
        IReadOnlyCollection<string> clientDcNumbers, decimal paidAmount)
    {
        var itemMap = items.ToDictionary(item => item.Item_Id);
        var unitMap = units.ToDictionary(unit => unit.Uom_Id);
        var document = new Document();
        document.Info.Title = $"Invoice {invoice.InvoiceNo}";
        var normal = document.Styles["Normal"] ?? throw new InvalidOperationException("The default PDF style is missing.");
        normal.Font.Name = "Noto Sans";
        normal.Font.Size = Unit.FromPoint(8);
        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.TopMargin = Unit.FromCentimeter(2.1);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.6);
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.6);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.6);

        var heading = Table(section, 8.9, 8.9);
        var top = heading.AddRow();
        top.Cells[0].AddParagraph(Label("GSTIN : ", company.Gst_Number));
        Right(top.Cells[1], "Email Copy");
        var companyRow = heading.AddRow();
        companyRow.Cells[0].MergeRight = 1;
        Center(companyRow.Cells[0], "TAX INVOICE", true);
        var name = companyRow.Cells[0].AddParagraph(company.Company_Name ?? "Company");
        name.Format.Alignment = ParagraphAlignment.Center;
        name.Format.Font.Size = Unit.FromPoint(14);
        name.Format.Font.Bold = true;
        Center(companyRow.Cells[0], Join(", ", company.Address1, company.Address2, company.City, company.Company_State));
        Center(companyRow.Cells[0], Join("   ", Label("Tel : ", company.Phone_Number), Label("email : ", company.Email)));

        var info = Table(section, 9.7, 8.1).AddRow();
        info.Cells[0].AddParagraph("Bill To :").Format.Font.Bold = true;
        info.Cells[0].AddParagraph(supplier.Supplier_Name ?? invoice.SupplierName).Format.Font.Bold = true;
        foreach (var line in new[] { supplier.Address1, supplier.Address2, Join(", ", supplier.City, supplier.Supplier_State) }
            .Where(value => !string.IsNullOrWhiteSpace(value))) info.Cells[0].AddParagraph(line);
        info.Cells[0].AddParagraph(Label("GSTIN / UIN : ", supplier.Gst_Number));
        info.Cells[0].AddParagraph($"Client DC No : {string.Join(", ", clientDcNumbers)}");
        info.Cells[1].AddParagraph($"Invoice No. : {invoice.InvoiceNo}");
        info.Cells[1].AddParagraph($"Dated : {invoice.InvoiceDate?.ToString("dd/MM/yyyy") ?? ""}");
        info.Cells[1].AddParagraph($"Invoice Type : {TypeLabel(invoice.InvoiceType)}");
        info.Cells[1].AddParagraph($"Payment Status : {(paidAmount >= invoice.NetAmount && invoice.NetAmount > 0 ? "Paid" : paidAmount > 0 ? "Partially Paid" : "Pending")}");

        var table = Table(section, 1.068, 6.764, 2.136, 1.78, 1.424, 2.136, 2.492);
        table.TopPadding = Unit.FromPoint(3);
        table.BottomPadding = Unit.FromPoint(3);
        var header = table.AddRow();
        header.HeadingFormat = true;
        header.Shading.Color = Color.FromRgb(234, 241, 245);
        header.Format.Font.Bold = true;
        var labels = new[] { "S.N.", "DESCRIPTION OF GOODS", "HSN/SAC CODE", "QTY.", "UNIT", "PRICE", "AMOUNT (₹)" };
        for (var i = 0; i < labels.Length; i++) header.Cells[i].AddParagraph(labels[i]);
        var unitNames = new List<string>();
        for (var i = 0; i < invoice.Details.Count; i++)
        {
            var detail = invoice.Details[i];
            itemMap.TryGetValue(detail.Item_ID, out var item);
            var unitName = item?.Uom_Id is Guid unitId && unitMap.TryGetValue(unitId, out var unit)
                ? (!string.IsNullOrWhiteSpace(unit.Uom) ? unit.Uom : unit.Abbrevation ?? "") : "";
            unitNames.Add(unitName);
            var row = table.AddRow();
            row.Cells[0].AddParagraph((i + 1).ToString(India));
            row.Cells[1].AddParagraph(Join(" / ", detail.ItemName, detail.ColorName, detail.SizeName)).Format.Font.Bold = true;
            if (!string.IsNullOrWhiteSpace(detail.OutwardNo)) row.Cells[1].AddParagraph(detail.OutwardNo);
            if (!string.IsNullOrWhiteSpace(detail.Remarks)) row.Cells[1].AddParagraph(detail.Remarks);
            row.Cells[2].AddParagraph(item?.Hsn_Code ?? "");
            Right(row.Cells[3], Quantity(detail.InvoiceQty ?? detail.OutwardQty));
            row.Cells[4].AddParagraph(unitName);
            Right(row.Cells[5], Amount(detail.Rate));
            Right(row.Cells[6], Amount(detail.Amount));
        }
        if (invoice.Details.Count == 0)
        {
            var empty = table.AddRow();
            empty.Cells[0].MergeRight = 6;
            empty.Cells[0].AddParagraph("No invoice lines");
        }
        var totals = Table(section, 14, 3.8);
        Total(totals, "Sub Total", Amount(invoice.SubTotal));
        foreach (var charge in invoice.Charges)
            Total(totals, $"{(charge.AddLessType == "-" ? "Less" : "Add")} : {charge.ChargeName}",
                $"{(charge.AddLessType == "-" ? "−" : "")}{Amount(charge.Amount)}");
        Total(totals, "Paid", Amount(paidAmount));
        Total(totals, "Balance", Amount(Math.Max(0, invoice.NetAmount - paidAmount)));
        var grand = Table(section, 10.7, 7.1).AddRow();
        grand.Format.Font.Bold = true;
        var totalUnit = unitNames.Distinct().Count() == 1 ? unitNames[0] : "";
        grand.Cells[0].AddParagraph($"Grand Total   {Quantity(invoice.Details.Sum(detail => detail.InvoiceQty ?? detail.OutwardQty))} {totalUnit}");
        Right(grand.Cells[1], $"₹ {Amount(invoice.NetAmount)}");
        Table(section, 17.8).AddRow().Cells[0].AddParagraph(PurchasePdfService.AmountInWords(invoice.NetAmount));
        if (!string.IsNullOrWhiteSpace(invoice.Remarks))
            Table(section, 17.8).AddRow().Cells[0].AddParagraph($"Remarks : {invoice.Remarks}");
        var signature = Table(section, 8.9, 8.9).AddRow();
        signature.Height = Unit.FromCentimeter(2.1);
        signature.HeightRule = RowHeightRule.AtLeast;
        signature.Cells[0].AddParagraph("Receiver's Signature :");
        Right(signature.Cells[1], $"for {company.Company_Name ?? "Company"}");
        var authorised = signature.Cells[1].AddParagraph("Authorised Signatory");
        authorised.Format.Alignment = ParagraphAlignment.Right;
        authorised.Format.SpaceBefore = Unit.FromCentimeter(1.1);

        using var stream = new MemoryStream();
        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        renderer.PdfDocument.Save(stream, false);
        return stream.ToArray();
    }

    private static Table Table(Section section, params double[] widths)
    {
        var table = section.AddTable();
        table.Borders.Color = Color.FromRgb(23, 43, 58);
        table.Borders.Width = Unit.FromPoint(0.6);
        foreach (var width in widths) table.AddColumn(Unit.FromCentimeter(width));
        return table;
    }

    private static void Total(Table table, string label, string value)
    {
        var row = table.AddRow();
        Right(row.Cells[0], label);
        Right(row.Cells[1], value);
    }
    private static void Right(Cell cell, string text) => cell.AddParagraph(text).Format.Alignment = ParagraphAlignment.Right;
    private static void Center(Cell cell, string text, bool bold = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var paragraph = cell.AddParagraph(text);
        paragraph.Format.Alignment = ParagraphAlignment.Center;
        paragraph.Format.Font.Bold = bold;
    }
    private static string Amount(decimal value) => value.ToString("N2", India);
    private static string Quantity(decimal value) => value.ToString("#,##0.###", India);
    private static string Label(string label, string? value) => string.IsNullOrWhiteSpace(value) ? "" : label + value;
    private static string Join(string separator, params string?[] values) => string.Join(separator, values.Where(value => !string.IsNullOrWhiteSpace(value)));
    private static string TypeLabel(string? type) => type switch { "G" => "Good Receipt", "Q" => "Quotation", "O" => "Outward", _ => "" };
}
