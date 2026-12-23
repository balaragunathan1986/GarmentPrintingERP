using System.Globalization;
using System.Text.RegularExpressions;
using Erp.Domain.DTO;
using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Domain.Model.Purchase;
using Erp.Services.Interfaces.Purchase;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace Erp.Services.Implementation.Purchase
{
    public class PurchasePdfService : IPurchasePdfService
    {
        private static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");
        private const double Width = 17.8;
        private static readonly Color BorderColor = Color.FromRgb(23, 43, 58);
        private static readonly Color HeaderColor = Color.FromRgb(234, 241, 245);

        public byte[] GeneratePdf(PurchaseViewModel purchase, CompanyDTO? company, SupplierDTO? supplier,
            IReadOnlyCollection<ItemDTO> items, IReadOnlyCollection<UomDTO> units)
        {
            var master = purchase.Purchase_Master
                ?? throw new ArgumentException("Purchase master details are required.", nameof(purchase));
            var itemsById = items.ToDictionary(item => item.Item_Id);
            var unitsById = units.ToDictionary(unit => unit.Uom_Id);
            var document = new Document();
            document.Info.Title = $"Purchase Order {master.Purchase_No}";
            var normal = document.Styles["Normal"]
                ?? throw new InvalidOperationException("The default PDF style is missing.");
            normal.Font.Name = "Noto Sans";
            normal.Font.Size = Unit.FromPoint(8);
            normal.Font.Color = BorderColor;
            normal.ParagraphFormat.SpaceAfter = 0;

            var section = document.AddSection();
            section.PageSetup.PageFormat = PageFormat.A4;
            section.PageSetup.TopMargin = Unit.FromCentimeter(2.1);
            section.PageSetup.BottomMargin = Unit.FromCentimeter(1.6);
            section.PageSetup.LeftMargin = Unit.FromCentimeter(1.6);
            section.PageSetup.RightMargin = Unit.FromCentimeter(1.6);

            AddHeader(section, master, company);
            AddDetails(section, master, supplier);
            AddItems(section, purchase.Purchase_Details, itemsById, unitsById,
                string.IsNullOrWhiteSpace(master.Remarks) && string.IsNullOrWhiteSpace(master.PurchaseOrderTermsConditions));
            AddTotals(section, purchase, itemsById, unitsById);
            AddNotesAndSignatures(section, master, company?.Company_Name ?? master.Company_Name ?? "Company");

            using var stream = new MemoryStream();
            var renderer = new PdfDocumentRenderer { Document = document };
            renderer.RenderDocument();
            renderer.PdfDocument.Save(stream, false);
            return stream.ToArray();
        }

        public byte[] GenerateInvoicePdf(PurchaseInvoiceViewModel invoice, CompanyDTO company, SupplierDTO? supplier,
            IReadOnlyCollection<ItemDTO> items, IReadOnlyCollection<UomDTO> units, IReadOnlyCollection<ChargeDTO> charges,
            IReadOnlyDictionary<Guid, string> receiptReferences)
        {
            var master = invoice.Master ?? throw new ArgumentException("Purchase invoice master is required.", nameof(invoice));
            var itemMap = items.ToDictionary(item => item.Item_Id);
            var unitMap = units.ToDictionary(unit => unit.Uom_Id);
            var chargeMap = charges.ToDictionary(charge => charge.Charge_Id);
            var document = new Document();
            document.Info.Title = $"Purchase Invoice {master.PurchaseInvoiceNo}";
            var normal = document.Styles["Normal"] ?? throw new InvalidOperationException("The default PDF style is missing.");
            normal.Font.Name = "Noto Sans";
            normal.Font.Size = Unit.FromPoint(8);
            normal.Font.Color = BorderColor;
            var section = document.AddSection();
            section.PageSetup.PageFormat = PageFormat.A4;
            section.PageSetup.TopMargin = Unit.FromCentimeter(2.1);
            section.PageSetup.BottomMargin = Unit.FromCentimeter(1.6);
            section.PageSetup.LeftMargin = Unit.FromCentimeter(1.6);
            section.PageSetup.RightMargin = Unit.FromCentimeter(1.6);

            var heading = NewTable(section, Width / 2, Width / 2);
            var top = heading.AddRow();
            top.Cells[0].AddParagraph(WithLabel("GSTIN : ", company.Gst_Number));
            AddRight(top.Cells[1], "Email Copy");
            var headingRow = heading.AddRow();
            headingRow.Cells[0].MergeRight = 1;
            var title = headingRow.Cells[0].AddParagraph("PURCHASE INVOICE");
            title.Format.Alignment = ParagraphAlignment.Center;
            title.Format.Font.Bold = true;
            var companyTitle = headingRow.Cells[0].AddParagraph(company.Company_Name ?? "Company");
            companyTitle.Format.Alignment = ParagraphAlignment.Center;
            companyTitle.Format.Font.Size = Unit.FromPoint(14);
            companyTitle.Format.Font.Bold = true;
            AddCentered(headingRow.Cells[0], JoinNonEmpty(", ", company.Address1, company.Address2, company.City, company.Company_State));
            AddCentered(headingRow.Cells[0], JoinNonEmpty("   ", WithLabel("Tel : ", company.Phone_Number), WithLabel("email : ", company.Email)));

            var info = NewTable(section, 9.7, 8.1).AddRow();
            info.Cells[0].AddParagraph("Supplier Details :").Format.Font.Bold = true;
            info.Cells[0].AddParagraph(supplier?.Supplier_Name ?? master.Supplier_ID.ToString()).Format.Font.Bold = true;
            foreach (var line in new[] { supplier?.Address1, supplier?.Address2, JoinNonEmpty(", ", supplier?.City, supplier?.Supplier_State) }
                .Where(value => !string.IsNullOrWhiteSpace(value))) info.Cells[0].AddParagraph(line!);
            if (!string.IsNullOrWhiteSpace(supplier?.Gst_Number))
                info.Cells[0].AddParagraph($"GSTIN / UIN : {supplier.Gst_Number}");
            AddKeyValue(info.Cells[1], "Invoice No.", master.PurchaseInvoiceNo);
            AddKeyValue(info.Cells[1], "Dated", master.PurchaseInvoiceDate.ToString("dd-MM-yyyy"));
            AddKeyValue(info.Cells[1], "Supplier Inv. No.", master.supp_inv_no ?? "—");
            AddKeyValue(info.Cells[1], "Supplier Inv. Date", master.supp_inv_date?.ToString("dd-MM-yyyy") ?? "—");
            AddKeyValue(info.Cells[1], "Reference No.", master.ref_no ?? "—");

            var table = NewTable(section, 1.068, 6.764, 2.136, 1.78, 1.424, 2.136, 2.492);
            table.TopPadding = Unit.FromPoint(3);
            table.BottomPadding = Unit.FromPoint(3);
            var header = table.AddRow();
            header.HeadingFormat = true;
            header.Shading.Color = HeaderColor;
            header.Format.Font.Bold = true;
            var labels = new[] { "S.N.", "DESCRIPTION OF GOODS", "HSN/SAC CODE", "QTY.", "UNIT", "PRICE", "AMOUNT (₹)" };
            for (var i = 0; i < labels.Length; i++) header.Cells[i].AddParagraph(labels[i]);
            for (var i = 0; i < invoice.Details.Count; i++)
            {
                var detail = invoice.Details[i];
                itemMap.TryGetValue(detail.Item_ID, out var item);
                var row = table.AddRow();
                row.Cells[0].AddParagraph((i + 1).ToString(India));
                row.Cells[1].AddParagraph(item?.Item_Name ?? detail.Item_ID.ToString()).Format.Font.Bold = true;
                if (detail.PurchaseReceipt_Detail_Id.HasValue && receiptReferences.TryGetValue(detail.PurchaseReceipt_Detail_Id.Value, out var reference))
                    row.Cells[1].AddParagraph(reference);
                if (!string.IsNullOrWhiteSpace(detail.Remarks)) row.Cells[1].AddParagraph(detail.Remarks);
                row.Cells[2].AddParagraph(item?.Hsn_Code ?? "");
                AddRight(row.Cells[3], detail.InvoiceQty.ToString("#,##0.###", India));
                if (unitMap.TryGetValue(detail.Uom_ID, out var unit))
                    row.Cells[4].AddParagraph(unit.Uom ?? unit.Abbrevation ?? "");
                AddRight(row.Cells[5], Amount(detail.Rate));
                AddRight(row.Cells[6], Amount(detail.Amount));
            }
            if (invoice.Details.Count == 0)
            {
                var empty = table.AddRow();
                empty.Cells[0].MergeRight = 6;
                empty.Cells[0].AddParagraph("No invoice details");
            }

            var subtotal = invoice.Details.Sum(detail => detail.InvoiceQty * detail.Rate);
            var debit = invoice.Details.Where(detail => detail.InvoiceQty > 0).Sum(detail => detail.DebitQty * detail.Rate);
            var addLess = invoice.Charges.Sum(charge => (charge.AddLessType == "-" ? -1 : 1) * charge.Amount);
            var calculated = subtotal - debit + addLess;
            var totals = NewTable(section, 11.6, 2.4, 3.8);
            AddTotalRow(totals, "Sub Total", "", Amount(subtotal));
            AddTotalRow(totals, "Less : Debit Amount", "", $"−{Amount(debit)}");
            foreach (var charge in invoice.Charges)
            {
                chargeMap.TryGetValue(charge.Charge_Id, out var chargeInfo);
                AddTotalRow(totals, $"{(charge.AddLessType == "-" ? "Less" : "Add")} : {chargeInfo?.ChargeName ?? charge.Charge_Id.ToString()}",
                    "", $"{(charge.AddLessType == "-" ? "−" : "")}{Amount(charge.Amount)}");
            }
            var grand = NewTable(section, 10.7, 7.1).AddRow();
            grand.Format.Font.Bold = true;
            grand.Cells[0].AddParagraph($"Grand Total   {invoice.Details.Sum(detail => detail.InvoiceQty).ToString("#,##0.###", India)}");
            AddRight(grand.Cells[1], $"₹ {Amount(calculated)}");
            NewTable(section, Width).AddRow().Cells[0].AddParagraph(AmountInWords(calculated));
            if (Math.Abs(calculated - master.NetAmount) > 0.001m)
                NewTable(section, Width).AddRow().Cells[0].AddParagraph($"Saved invoice total: ₹{Amount(master.NetAmount)} (differs from calculated total)");
            AddNotesAndSignatures(section, new PurchaseMasterDTO {
                Remarks = master.Remarks, PurchaseOrderTermsConditions = master.PurchaseOrderTermsConditions
            }, company.Company_Name ?? "Company");
            using var stream = new MemoryStream();
            var renderer = new PdfDocumentRenderer { Document = document };
            renderer.RenderDocument();
            renderer.PdfDocument.Save(stream, false);
            return stream.ToArray();
        }

        private static Table NewTable(Section section, params double[] widths)
        {
            var table = section.AddTable();
            table.Borders.Color = BorderColor;
            table.Borders.Width = Unit.FromPoint(0.6);
            table.Rows.LeftIndent = 0;
            foreach (var width in widths) table.AddColumn(Unit.FromCentimeter(width));
            return table;
        }

        private static void AddHeader(Section section, PurchaseMasterDTO master, CompanyDTO? company)
        {
            var table = NewTable(section, Width / 2, Width / 2);
            var top = table.AddRow();
            top.Borders.Bottom.Visible = false;
            top.Cells[0].Borders.Right.Visible = false;
            top.Cells[1].Borders.Left.Visible = false;
            top.Cells[0].AddParagraph(string.IsNullOrWhiteSpace(company?.Gst_Number) ? "" : $"GSTIN : {company.Gst_Number}")
                .Format.Font.Bold = true;
            var copy = top.Cells[1].AddParagraph("Email Copy");
            copy.Format.Alignment = ParagraphAlignment.Right;
            copy.Format.Font.Italic = true;
            var row = table.AddRow();
            row.Cells[0].MergeRight = 1;
            row.Borders.Top.Visible = false;
            row.BottomPadding = Unit.FromPoint(6);
            var cell = row.Cells[0];
            var title = cell.AddParagraph("PURCHASE ORDER");
            title.Format.Alignment = ParagraphAlignment.Center;
            title.Format.Font.Bold = true;
            title.Format.Font.Underline = Underline.Single;
            var name = cell.AddParagraph(company?.Company_Name ?? master.Company_Name ?? "Company");
            name.Format.Alignment = ParagraphAlignment.Center;
            name.Format.Font.Size = Unit.FromPoint(14);
            name.Format.Font.Bold = true;
            AddCentered(cell, JoinNonEmpty(", ", company?.Address1, company?.Address2,
                JoinNonEmpty(", ", company?.City, company?.Company_State)));
            AddCentered(cell, JoinNonEmpty("   ", WithLabel("Tel : ", company?.Phone_Number), WithLabel("email : ", company?.Email)));
        }

        private static void AddCentered(Cell cell, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            cell.AddParagraph(text).Format.Alignment = ParagraphAlignment.Center;
        }

        private static void AddDetails(Section section, PurchaseMasterDTO master, SupplierDTO? supplier)
        {
            var table = NewTable(section, 9.7, 8.1);
            var row = table.AddRow();
            row.TopPadding = Unit.FromPoint(5);
            row.BottomPadding = Unit.FromPoint(5);
            var left = row.Cells[0];
            var heading = left.AddParagraph("Supplier Details :");
            heading.Format.Font.Bold = true;
            heading.Format.Font.Italic = true;
            left.AddParagraph(supplier?.Supplier_Name ?? master.Supplier_Name ?? "—").Format.Font.Bold = true;
            foreach (var line in new[] { supplier?.Address1, supplier?.Address2,
                JoinNonEmpty(", ", supplier?.City, supplier?.Supplier_State) }.Where(value => !string.IsNullOrWhiteSpace(value)))
                left.AddParagraph(line!);
            if (!string.IsNullOrWhiteSpace(supplier?.Gst_Number))
                left.AddParagraph($"GSTIN / UIN : {supplier.Gst_Number}");
            var right = row.Cells[1];
            AddKeyValue(right, "Reference No.", master.Reference_No ?? "—");
            AddKeyValue(right, "PO NO", master.Purchase_No);
            AddKeyValue(right, "PO DATE", master.Purchase_Date?.ToString("dd-MM-yyyy") ?? "—");
            AddKeyValue(right, "Place of Supply", supplier?.Supplier_State ?? "");
        }

        private static void AddKeyValue(Cell cell, string key, string value)
        {
            var paragraph = cell.AddParagraph();
            paragraph.Format.SpaceAfter = Unit.FromPoint(4);
            paragraph.AddFormattedText($"{key} : ", TextFormat.Bold);
            paragraph.AddText(value);
        }

        private static void AddItems(Section section, IReadOnlyList<PurchaseDetailDTO> details,
            IReadOnlyDictionary<Guid, ItemDTO> items, IReadOnlyDictionary<Guid, UomDTO> units, bool allowFiller)
        {
            var table = NewTable(section, 1.068, 6.764, 2.136, 1.78, 1.424, 2.136, 2.492);
            table.TopPadding = Unit.FromPoint(3);
            table.BottomPadding = Unit.FromPoint(3);
            var header = table.AddRow();
            header.HeadingFormat = true;
            header.Shading.Color = HeaderColor;
            header.Format.Font.Bold = true;
            var labels = new[] { "S.N.", "DESCRIPTION OF GOODS", "HSN/SAC CODE", "QTY.", "UNIT", "PRICE", "AMOUNT (₹)" };
            for (var i = 0; i < labels.Length; i++) header.Cells[i].AddParagraph(labels[i]);
            for (var i = 0; i < details.Count; i++)
            {
                var detail = details[i];
                items.TryGetValue(detail.Item_Id, out var item);
                var row = table.AddRow();
                row.Borders.Top.Visible = false;
                row.Borders.Bottom.Visible = false;
                row.Cells[0].AddParagraph((i + 1).ToString(India)).Format.Alignment = ParagraphAlignment.Center;
                row.Cells[1].AddParagraph(detail.Item_Name ?? item?.Item_Name ?? detail.Item_Id.ToString()).Format.Font.Bold = true;
                var spec = JoinNonEmpty(" / ", detail.Size_Name, detail.Color_Name);
                if (!string.IsNullOrWhiteSpace(spec)) row.Cells[1].AddParagraph(spec);
                if (!string.IsNullOrWhiteSpace(detail.Item_Remarks)) row.Cells[1].AddParagraph(detail.Item_Remarks);
                row.Cells[2].AddParagraph(item?.Hsn_Code ?? "");
                AddRight(row.Cells[3], detail.Quantity.ToString("#,##0.###", India));
                row.Cells[4].AddParagraph(UnitName(detail, item, units));
                AddRight(row.Cells[5], Amount(detail.Rate));
                AddRight(row.Cells[6], Amount(detail.Amount));
            }
            if (details.Count == 0)
            {
                var empty = table.AddRow();
                empty.Cells[0].MergeRight = 6;
                empty.Cells[0].AddParagraph("No purchase details").Format.Alignment = ParagraphAlignment.Center;
            }
            // A short order keeps the open goods area shown on the printed purchase.
            if (allowFiller && details.Count is > 0 and <= 3 &&
                details.All(detail => (detail.Item_Remarks?.Length ?? 0) < 80 && (detail.Item_Name?.Length ?? 0) < 80))
            {
                var filler = table.AddRow();
                filler.Borders.Top.Visible = false;
                filler.Height = Unit.FromCentimeter(12);
                filler.HeightRule = RowHeightRule.AtLeast;
            }
        }

        private static void AddTotals(Section section, PurchaseViewModel purchase,
            IReadOnlyDictionary<Guid, ItemDTO> items, IReadOnlyDictionary<Guid, UomDTO> units)
        {
            var master = purchase.Purchase_Master!;
            var table = NewTable(section, 11.6, 2.4, 3.8);
            AddTotalRow(table, "", "", Amount(master.Sub_Total - master.Discount_Amount));
            if (master.Tax_Amount > 0)
            {
                var rate = $"{master.Tax_Percent / 2:0.00} %";
                AddTotalRow(table, "Add : CGST", rate, Amount(master.Tax_Amount / 2));
                AddTotalRow(table, "Add : SGST", rate, Amount(master.Tax_Amount / 2));
            }
            foreach (var charge in purchase.Purchase_Charges)
                AddTotalRow(table, $"{(charge.AddLessType == "-" ? "Less" : "Add")} : {charge.Charge_Name ?? "Charge"}",
                    charge.Percentage > 0 ? $"{charge.Percentage:0.00} %" : "",
                    $"{(charge.AddLessType == "-" ? "−" : "")}{Amount(charge.Amount)}");

            var grand = NewTable(section, 10.7, 7.1).AddRow();
            grand.Format.Font.Bold = true;
            var quantity = purchase.Purchase_Details.Sum(detail => detail.Quantity);
            var names = purchase.Purchase_Details.Select(detail => {
                items.TryGetValue(detail.Item_Id, out var item);
                return UnitName(detail, item, units);
            }).Distinct().ToArray();
            grand.Cells[0].AddParagraph($"Grand Total   {quantity.ToString("#,##0.00#", India)} {(names.Length == 1 ? names[0] : "")}".TrimEnd());
            AddRight(grand.Cells[1], $"₹ {Amount(master.Net_Amount)}");
            AddTaxSummary(section, purchase, items);
            var words = NewTable(section, Width).AddRow();
            words.Format.Font.Bold = true;
            words.Cells[0].AddParagraph(AmountInWords(master.Net_Amount));
        }

        private static void AddTotalRow(Table table, string label, string rate, string amount)
        {
            var row = table.AddRow();
            AddRight(row.Cells[0], label);
            AddRight(row.Cells[1], rate);
            AddRight(row.Cells[2], amount);
        }

        private static void AddTaxSummary(Section section, PurchaseViewModel purchase, IReadOnlyDictionary<Guid, ItemDTO> items)
        {
            var master = purchase.Purchase_Master!;
            var hasMasterTax = master.Tax_Amount > 0;
            decimal Charge(string name) => purchase.Purchase_Charges
                .Where(c => string.Equals(c.Charge_Name?.Trim(), name, StringComparison.OrdinalIgnoreCase))
                .Sum(c => (c.AddLessType == "-" ? -1 : 1) * c.Amount);
            decimal Rate(string name) => purchase.Purchase_Charges
                .FirstOrDefault(c => string.Equals(c.Charge_Name?.Trim(), name, StringComparison.OrdinalIgnoreCase))?.Percentage ?? 0;
            var groups = purchase.Purchase_Details.GroupBy(detail => {
                items.TryGetValue(detail.Item_Id, out var item);
                return (Hsn: item?.Hsn_Code ?? "", Rate: hasMasterTax ? detail.Tax_Percent : Rate("cgst") + Rate("sgst"));
            }).Select(group => new {
                group.Key.Hsn,
                group.Key.Rate,
                Taxable = group.Sum(detail => Math.Max(0, detail.Quantity * detail.Rate - detail.Discount_Amount)),
                Tax = group.Sum(detail => detail.Tax_Amount)
            }).ToArray();
            var totalTaxable = groups.Sum(group => group.Taxable);
            var table = NewTable(section, 2.5, 2.3, 3.25, 3.25, 3.25, 3.25);
            table.Borders.Width = Unit.FromPoint(0.3);
            var header = table.AddRow();
            header.Format.Font.Bold = true;
            var labels = new[] { "HSN/SAC", "Tax Rate", "Taxable Amt.", "CGST Amt.", "SGST Amt.", "Total Tax" };
            for (var i = 0; i < labels.Length; i++) header.Cells[i].AddParagraph(labels[i]);
            foreach (var group in groups)
            {
                var share = totalTaxable > 0 ? group.Taxable / totalTaxable : 1m / groups.Length;
                var cgst = hasMasterTax ? group.Tax / 2 : Charge("cgst") * share;
                var sgst = hasMasterTax ? group.Tax / 2 : Charge("sgst") * share;
                var row = table.AddRow();
                row.Cells[0].AddParagraph(group.Hsn);
                AddRight(row.Cells[1], $"{group.Rate.ToString("0.##", India)}%");
                AddRight(row.Cells[2], Amount(group.Taxable));
                AddRight(row.Cells[3], Amount(cgst));
                AddRight(row.Cells[4], Amount(sgst));
                AddRight(row.Cells[5], Amount(cgst + sgst));
            }
        }

        private static void AddNotesAndSignatures(Section section, PurchaseMasterDTO master, string companyName)
        {
            if (!string.IsNullOrWhiteSpace(master.Remarks))
                NewTable(section, Width).AddRow().Cells[0].AddParagraph($"Remarks : {master.Remarks}");
            if (!string.IsNullOrWhiteSpace(master.PurchaseOrderTermsConditions))
            {
                var cell = NewTable(section, Width).AddRow().Cells[0];
                cell.AddParagraph("Terms & Conditions :").Format.Font.Bold = true;
                var lines = master.PurchaseOrderTermsConditions.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(line => line.Trim()).Where(line => line.Length > 0).ToArray();
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    cell.AddParagraph(Regex.IsMatch(line, @"^\d+[.)]") ? line : $"{i + 1}. {line}");
                }
            }
            var row = NewTable(section, Width / 2, Width / 2).AddRow();
            row.Height = Unit.FromCentimeter(2.1);
            row.HeightRule = RowHeightRule.AtLeast;
            row.Cells[0].AddParagraph("Receiver's Signature :");
            AddRight(row.Cells[1], $"for {companyName}");
            var signature = row.Cells[1].AddParagraph("Authorised Signatory");
            signature.Format.Alignment = ParagraphAlignment.Right;
            signature.Format.SpaceBefore = Unit.FromCentimeter(1.1);
        }

        private static string UnitName(PurchaseDetailDTO detail, ItemDTO? item, IReadOnlyDictionary<Guid, UomDTO> units)
        {
            if (!string.IsNullOrWhiteSpace(detail.UOM_Name)) return detail.UOM_Name;
            foreach (var id in new[] { detail.UOM_Id, item?.Uom_Id })
            {
                if (id.HasValue && units.TryGetValue(id.Value, out var unit))
                {
                    if (!string.IsNullOrWhiteSpace(unit.Uom)) return unit.Uom;
                    if (!string.IsNullOrWhiteSpace(unit.Abbrevation)) return unit.Abbrevation;
                }
            }
            return "";
        }

        private static void AddRight(Cell cell, string value) =>
            cell.AddParagraph(value).Format.Alignment = ParagraphAlignment.Right;

        private static string Amount(decimal value) => value.ToString("N2", India);
        private static string JoinNonEmpty(string separator, params string?[] values) =>
            string.Join(separator, values.Where(value => !string.IsNullOrWhiteSpace(value)));
        private static string WithLabel(string label, string? value) => string.IsNullOrWhiteSpace(value) ? "" : label + value;

        internal static string AmountInWords(decimal value)
        {
            var totalPaise = decimal.ToInt64(decimal.Round(Math.Abs(value) * 100, 0, MidpointRounding.AwayFromZero));
            var rupees = totalPaise / 100;
            var paise = (int)(totalPaise % 100);
            var parts = new List<string>();
            foreach (var (size, name) in new[] { (10000000L, "Crore"), (100000L, "Lakh"), (1000L, "Thousand") })
            {
                var count = rupees / size;
                if (count > 0) parts.Add($"{Words((int)count)} {name}");
                rupees %= size;
            }
            if (rupees > 0) parts.Add(Words((int)rupees));
            var result = parts.Count > 0 ? string.Join(" ", parts) : "Zero";
            return $"Rupees {result}{(paise > 0 ? $" and {Words(paise)} Paise" : "")} Only";
        }

        private static string Words(int value)
        {
            string[] ones = { "", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen" };
            string[] tens = { "", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety" };
            if (value >= 1000) return $"{Words(value / 1000)} Thousand{(value % 1000 > 0 ? $" {Words(value % 1000)}" : "")}";
            var hundred = value / 100;
            var rest = value % 100;
            var restWords = rest < 20 ? ones[rest] : $"{tens[rest / 10]}{(rest % 10 > 0 ? $" {ones[rest % 10]}" : "")}";
            return JoinNonEmpty(" ", hundred > 0 ? $"{ones[hundred]} Hundred" : "", restWords);
        }
    }
}
