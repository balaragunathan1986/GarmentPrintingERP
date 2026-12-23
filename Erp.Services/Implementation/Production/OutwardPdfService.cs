using System.Globalization;
using Erp.Domain.DTO;
using Erp.Domain.DTO.ProductionAndLogistics;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace Erp.Services.Implementation.Production;

public class OutwardPdfService
{
    private static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");

    public byte[] GeneratePdf(OutwardDTO outward, InwardMasterDTO inward, CompanyDTO company, SupplierDTO supplier)
    {
        var document = new Document();
        document.Info.Title = $"Outward {outward.OutwardNo}";
        var normal = document.Styles["Normal"] ?? throw new InvalidOperationException("The default PDF style is missing.");
        normal.Font.Name = "Noto Sans";
        normal.Font.Size = Unit.FromPoint(8);
        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.4);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.4);
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.4);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.4);

        var heading = Table(section, 12, 6.2).AddRow();
        heading.Cells[0].AddParagraph(company.Company_Name ?? "Company").Format.Font.Bold = true;
        AddIfPresent(heading.Cells[0], Join(company.Address1, company.Address2, company.City, company.Company_State));
        AddIfPresent(heading.Cells[0], Label("GST No : ", company.Gst_Number));
        AddIfPresent(heading.Cells[0], Join(Label("Mob-No:", company.Phone_Number), Label("E-Mail:", company.Email)));
        var title = heading.Cells[1].AddParagraph("OUTWARD");
        title.Format.Alignment = ParagraphAlignment.Right;
        title.Format.Font.Bold = true;
        Right(heading.Cells[1], "Delivery Challan");
        Right(heading.Cells[1], "Email Copy");

        var parties = Table(section, 9.1, 9.1).AddRow();
        parties.TopPadding = Unit.FromPoint(6);
        parties.BottomPadding = Unit.FromPoint(6);
        parties.Cells[0].AddParagraph("TO").Format.Font.Bold = true;
        parties.Cells[0].AddParagraph(supplier.Supplier_Name ?? "").Format.Font.Bold = true;
        AddIfPresent(parties.Cells[0], Join(supplier.Address1, supplier.Address2, supplier.City, supplier.Supplier_State));
        parties.Cells[0].AddParagraph($"GST NO : {supplier.Gst_Number ?? ""}");
        parties.Cells[0].AddParagraph($"CLIENT DC NO : {inward.Supplier_Dc_Number ?? ""}");
        parties.Cells[0].AddParagraph($"CLIENT DC DATE : {inward.Inward_Date?.ToString("dd/MM/yyyy") ?? ""}");
        parties.Cells[1].AddParagraph("DELIVERY DETAILS").Format.Font.Bold = true;
        parties.Cells[1].AddParagraph($"DC NO : {outward.OutwardNo}");
        parties.Cells[1].AddParagraph($"DC DATE : {outward.OutwardDate:dd/MM/yyyy}");
        parties.Cells[1].AddParagraph("PROCESS : Outward Printing");
        parties.Cells[1].AddParagraph($"ORDER NO : {inward.Inward_Number ?? ""}");
        parties.Cells[1].AddParagraph($"VEHICLE NO : {outward.VehicleNo ?? ""}");

        var lines = Table(section, 1.1, 6.5, 2.7, 2.1, 2.9, 2.9);
        lines.TopPadding = Unit.FromPoint(5);
        lines.BottomPadding = Unit.FromPoint(5);
        var header = lines.AddRow();
        header.HeadingFormat = true;
        header.Format.Font.Bold = true;
        header.Shading.Color = Color.FromRgb(220, 231, 236);
        var labels = new[] { "S.NO", "ITEM", "COLOR", "SIZE", "QUANTITY", "SHORTAGE QTY" };
        for (var i = 0; i < labels.Length; i++) header.Cells[i].AddParagraph(labels[i]);
        for (var i = 0; i < outward.Details.Count; i++)
        {
            var detail = outward.Details[i];
            var row = lines.AddRow();
            row.Cells[0].AddParagraph((i + 1).ToString(India));
            row.Cells[1].AddParagraph(detail.Item_Name ?? "");
            row.Cells[2].AddParagraph(detail.Color_Name ?? "");
            row.Cells[3].AddParagraph(detail.Size_Name ?? "");
            Right(row.Cells[4], Quantity(detail.OutwardQty));
            Right(row.Cells[5], Quantity(detail.ShortageQty ?? 0));
        }
        var total = lines.AddRow();
        total.Cells[0].MergeRight = 3;
        Right(total.Cells[0], "TOTAL");
        Right(total.Cells[4], Quantity(outward.Details.Sum(detail => detail.OutwardQty)));
        Right(total.Cells[5], Quantity(outward.Details.Sum(detail => detail.ShortageQty ?? 0)));
        var remarks = Table(section, 18.2).AddRow();
        remarks.Cells[0].AddParagraph($"REMARKS : {outward.Remarks ?? ""}");
        var signatures = Table(section, 4.55, 4.55, 4.55, 4.55);
        var signature = signatures.AddRow();
        signature.TopPadding = Unit.FromCentimeter(1.5);
        var names = new[] { "PREPARED BY", "VERIFIED BY", "RECEIVED BY", "APPROVED BY" };
        for (var i = 0; i < names.Length; i++)
            signature.Cells[i].AddParagraph(names[i]).Format.Alignment = ParagraphAlignment.Center;

        using var stream = new MemoryStream();
        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        renderer.PdfDocument.Save(stream, false);
        return stream.ToArray();
    }

    private static Table Table(Section section, params double[] widths)
    {
        var table = section.AddTable();
        table.Borders.Color = Color.FromRgb(200, 211, 218);
        table.Borders.Width = Unit.FromPoint(0.5);
        foreach (var width in widths) table.AddColumn(Unit.FromCentimeter(width));
        return table;
    }

    private static void Right(Cell cell, string text) => cell.AddParagraph(text).Format.Alignment = ParagraphAlignment.Right;
    private static void AddIfPresent(Cell cell, string text) { if (!string.IsNullOrWhiteSpace(text)) cell.AddParagraph(text); }
    private static string Quantity(decimal value) => value.ToString("#,##0.00#", India);
    private static string Label(string label, string? value) => string.IsNullOrWhiteSpace(value) ? "" : label + value;
    private static string Join(params string?[] values) => string.Join(", ", values.Where(value => !string.IsNullOrWhiteSpace(value)));
}
