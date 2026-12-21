using Erp.Domain.DTO;
using Erp.Domain.Model.Purchase;
using Erp.Services.Interfaces.Purchase;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace Erp.Services.Implementation.Purchase
{
    public class PurchasePdfService : IPurchasePdfService
    {
        private const string FontName = "Noto Sans";

        public byte[] GeneratePdf(PurchaseViewModel purchase, CompanyDTO? company, SupplierDTO? supplier)
        {
            var master = purchase.Purchase_Master
                ?? throw new ArgumentException("Purchase master details are required.", nameof(purchase));
            var document = new Document();
            document.Info.Title = $"Purchase Order {master.Purchase_No}";
            document.Info.Author = "Garment Printing ERP";
            ConfigureStyles(document);

            var section = document.AddSection();
            ConfigurePage(section);
            AddCompanyHeader(section, company, master.Company_Name);
            AddTitle(section, master.Purchase_No);
            AddPurchaseDetails(section, master, supplier);
            AddItemsTable(section, purchase.Purchase_Details);
            AddTotals(section, master);
            AddNotes(section, master.PurchaseOrderTermsConditions, master.Remarks);
            section.Footers.Primary.AddParagraph("Computer-generated purchase order")
                .Format.Alignment = ParagraphAlignment.Center;

            using var stream = new MemoryStream();
            var renderer = new PdfDocumentRenderer { Document = document };
            renderer.RenderDocument();
            renderer.PdfDocument.Save(stream, false);
            return stream.ToArray();
        }

        private static void ConfigureStyles(Document document)
        {
            var normal = document.Styles["Normal"]
                ?? throw new InvalidOperationException("The default PDF style is missing.");
            normal.Font.Name = FontName;
            normal.Font.Size = Unit.FromPoint(9);
            normal.ParagraphFormat.SpaceAfter = Unit.FromPoint(2);
        }

        private static void ConfigurePage(Section section)
        {
            section.PageSetup.PageFormat = PageFormat.A4;
            section.PageSetup.Orientation = Orientation.Portrait;
            section.PageSetup.TopMargin = Unit.FromCentimeter(1.2);
            section.PageSetup.BottomMargin = Unit.FromCentimeter(1.2);
            section.PageSetup.LeftMargin = Unit.FromCentimeter(1.2);
            section.PageSetup.RightMargin = Unit.FromCentimeter(1.2);
            section.PageSetup.FooterDistance = Unit.FromCentimeter(0.6);
        }

        private static void AddCompanyHeader(Section section, CompanyDTO? company, string? fallbackName)
        {
            var name = section.AddParagraph(company?.Company_Name ?? fallbackName ?? "Company");
            name.Format.Font.Name = FontName;
            name.Format.Font.Size = Unit.FromPoint(16);
            name.Format.Font.Bold = true;
            name.Format.SpaceAfter = Unit.FromPoint(3);

            var address = string.Join(", ", new[]
            {
                company?.Address1,
                company?.Address2,
                company?.City,
                company?.Company_State,
                company?.Country
            }.Where(value => !string.IsNullOrWhiteSpace(value)));
            if (!string.IsNullOrWhiteSpace(address)) section.AddParagraph(address);
            if (!string.IsNullOrWhiteSpace(company?.Phone_Number)) section.AddParagraph($"Phone: {company.Phone_Number}");
            if (!string.IsNullOrWhiteSpace(company?.Email)) section.AddParagraph($"Email: {company.Email}");
            if (!string.IsNullOrWhiteSpace(company?.Gst_Number)) section.AddParagraph($"GSTIN: {company.Gst_Number}");
        }

        private static void AddTitle(Section section, string purchaseNumber)
        {
            var title = section.AddParagraph("PURCHASE ORDER");
            title.Format.Alignment = ParagraphAlignment.Center;
            title.Format.Font.Size = Unit.FromPoint(15);
            title.Format.Font.Bold = true;
            title.Format.SpaceBefore = Unit.FromPoint(12);
            title.Format.SpaceAfter = Unit.FromPoint(2);

            var copy = section.AddParagraph($"Supplier copy · {purchaseNumber}");
            copy.Format.Alignment = ParagraphAlignment.Center;
            copy.Format.Font.Color = Colors.Gray;
            copy.Format.SpaceAfter = Unit.FromPoint(14);
        }

        private static void AddPurchaseDetails(
            Section section,
            Erp.Domain.DTO.ProductionAndLogistics.Purchase.PurchaseMasterDTO master,
            SupplierDTO? supplier)
        {
            var table = section.AddTable();
            table.Borders.Color = Colors.LightGray;
            table.Borders.Width = Unit.FromPoint(0.5);
            table.AddColumn(Unit.FromCentimeter(9.25));
            table.AddColumn(Unit.FromCentimeter(9.25));

            var row = table.AddRow();
            row.TopPadding = Unit.FromPoint(7);
            row.BottomPadding = Unit.FromPoint(7);
            AddPartyDetails(row.Cells[0], "SUPPLIER", supplier?.Supplier_Name ?? master.Supplier_Name,
                supplier?.Address1, supplier?.Address2, supplier?.City, supplier?.Supplier_State, supplier?.Gst_Number);
            AddPartyDetails(row.Cells[1], "PURCHASE DETAILS",
                $"Purchase No.: {master.Purchase_No}",
                $"Date: {master.Purchase_Date?.ToString("dd-MM-yyyy") ?? "—"}",
                $"Reference: {master.Reference_No ?? "—"}",
                null,
                null,
                null);
            section.AddParagraph().Format.SpaceAfter = Unit.FromPoint(8);
        }

        private static void AddPartyDetails(
            Cell cell,
            string heading,
            string? name,
            string? address1,
            string? address2,
            string? city,
            string? state,
            string? gst)
        {
            var title = cell.AddParagraph(heading);
            title.Format.Font.Bold = true;
            title.Format.Font.Color = Colors.DarkBlue;
            title.Format.SpaceAfter = Unit.FromPoint(4);
            if (!string.IsNullOrWhiteSpace(name)) cell.AddParagraph(name);
            foreach (var value in new[] { address1, address2, city, state })
            {
                if (!string.IsNullOrWhiteSpace(value)) cell.AddParagraph(value);
            }
            if (!string.IsNullOrWhiteSpace(gst)) cell.AddParagraph($"GSTIN: {gst}");
        }

        private static void AddItemsTable(
            Section section,
            IReadOnlyCollection<Erp.Domain.DTO.ProductionAndLogistics.Purchase.PurchaseDetailDTO> details)
        {
            var table = section.AddTable();
            table.Borders.Color = Colors.LightGray;
            table.Borders.Width = Unit.FromPoint(0.5);
            table.AddColumn(Unit.FromCentimeter(0.8));
            table.AddColumn(Unit.FromCentimeter(7.0));
            table.AddColumn(Unit.FromCentimeter(2.0));
            table.AddColumn(Unit.FromCentimeter(1.5));
            table.AddColumn(Unit.FromCentimeter(3.0));
            table.AddColumn(Unit.FromCentimeter(3.7));

            var header = table.AddRow();
            header.HeadingFormat = true;
            header.Shading.Color = Colors.LightGray;
            header.Format.Font.Bold = true;
            header.Format.Font.Color = Colors.DarkBlue;
            header.TopPadding = Unit.FromPoint(6);
            header.BottomPadding = Unit.FromPoint(6);
            foreach (var (index, label) in new[] { "#", "Item / Description", "Quantity", "UOM", "Rate", "Amount" }.Select((label, index) => (index, label)))
            {
                header.Cells[index].AddParagraph(label);
            }
            header.Cells[2].Format.Alignment = ParagraphAlignment.Right;
            header.Cells[4].Format.Alignment = ParagraphAlignment.Right;
            header.Cells[5].Format.Alignment = ParagraphAlignment.Right;

            var lineNumber = 0;
            foreach (var detail in details)
            {
                lineNumber++;
                var row = table.AddRow();
                row.TopPadding = Unit.FromPoint(5);
                row.BottomPadding = Unit.FromPoint(5);
                row.Cells[0].AddParagraph(lineNumber.ToString());
                var description = row.Cells[1].AddParagraph(detail.Item_Name ?? "Item");
                description.Format.Font.Bold = true;
                var specifications = string.Join(" / ", new[] { detail.Size_Name, detail.Color_Name }
                    .Where(value => !string.IsNullOrWhiteSpace(value)));
                if (!string.IsNullOrWhiteSpace(specifications))
                {
                    var spec = row.Cells[1].AddParagraph(specifications);
                    spec.Format.Font.Size = Unit.FromPoint(8);
                    spec.Format.Font.Color = Colors.Gray;
                }
                if (!string.IsNullOrWhiteSpace(detail.Item_Remarks))
                {
                    var remarks = row.Cells[1].AddParagraph(detail.Item_Remarks);
                    remarks.Format.Font.Size = Unit.FromPoint(8);
                }
                row.Cells[2].AddParagraph(detail.Quantity.ToString("N2"));
                row.Cells[3].AddParagraph(detail.UOM_Name ?? string.Empty);
                row.Cells[4].AddParagraph(FormatAmount(detail.Rate));
                row.Cells[5].AddParagraph(FormatAmount(detail.Amount));
                row.Cells[2].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[4].Format.Alignment = ParagraphAlignment.Right;
                row.Cells[5].Format.Alignment = ParagraphAlignment.Right;
            }
        }

        private static void AddTotals(
            Section section,
            Erp.Domain.DTO.ProductionAndLogistics.Purchase.PurchaseMasterDTO master)
        {
            section.AddParagraph().Format.SpaceAfter = Unit.FromPoint(4);
            var table = section.AddTable();
            table.Borders.Visible = false;
            table.AddColumn(Unit.FromCentimeter(12.5));
            table.AddColumn(Unit.FromCentimeter(5.5));
            AddTotalRow(table, "Subtotal", master.Sub_Total);
            if (master.Discount_Amount != 0) AddTotalRow(table, "Discount", -master.Discount_Amount);
            if (master.Tax_Amount != 0) AddTotalRow(table, "Tax", master.Tax_Amount);
            if (master.Other_Charges != 0) AddTotalRow(table, "Other charges", master.Other_Charges);
            var total = table.AddRow();
            total.TopPadding = Unit.FromPoint(7);
            total.Format.Font.Bold = true;
            total.Format.Font.Size = Unit.FromPoint(11);
            total.Cells[0].AddParagraph("Net Amount");
            total.Cells[1].AddParagraph(FormatAmount(master.Net_Amount));
            total.Cells[1].Format.Alignment = ParagraphAlignment.Right;
        }

        private static void AddTotalRow(Table table, string label, decimal amount)
        {
            var row = table.AddRow();
            row.Cells[0].AddParagraph(label);
            row.Cells[1].AddParagraph(FormatAmount(amount));
            row.Cells[1].Format.Alignment = ParagraphAlignment.Right;
        }

        private static void AddNotes(Section section, string? terms, string? remarks)
        {
            AddNote(section, "Terms and Conditions", terms);
            AddNote(section, "Remarks", remarks);
        }

        private static void AddNote(Section section, string heading, string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var title = section.AddParagraph(heading);
            title.Format.Font.Bold = true;
            title.Format.SpaceBefore = Unit.FromPoint(10);
            foreach (var line in text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                section.AddParagraph(line.Trim());
        }

        private static string FormatAmount(decimal value) =>
            $"₹ {value.ToString("N2", System.Globalization.CultureInfo.GetCultureInfo("en-IN"))}";
    }
}
