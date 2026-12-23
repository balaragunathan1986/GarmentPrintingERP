using System.Data;
using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Repository.Data;
using Microsoft.EntityFrameworkCore;

namespace Erp.Repository.Implementation.Purchase
{
    public class PurchaseInvoiceRepository(AppDBContext db)
    {
        public Task<string> GenerateNumber() => DocumentNumberGenerator.Generate(db, nameof(Utility.Costants.PurchaseInvoice),
            db.PurchaseInvoiceMaster.Select(x => x.PurchaseInvoiceNo));

        public Task<List<PurchaseInvoiceMasterDTO>> List() =>
            (from invoice in db.PurchaseInvoiceMaster.AsNoTracking()
             join supplier in db.Supplier.AsNoTracking() on invoice.Supplier_ID equals supplier.Supplier_Id
             join company in db.Company.AsNoTracking() on invoice.Company_Id equals (int?)company.Id into companies
             from company in companies.DefaultIfEmpty()
             where invoice.DeletedDate == null
             orderby invoice.ID descending
             select new PurchaseInvoiceMasterDTO {
                 ID = invoice.ID, PurchaseInvoice_Id = invoice.PurchaseInvoice_Id,
                 PurchaseInvoiceNo = invoice.PurchaseInvoiceNo, PurchaseInvoiceDate = invoice.PurchaseInvoiceDate,
                 Supplier_ID = invoice.Supplier_ID, SupplierName = supplier.Supplier_Name,
                 Company_Id = invoice.Company_Id, CompanyName = company == null ? null : company.Company_Name,
                 SubTotal = invoice.SubTotal, AddLessTotal = invoice.AddLessTotal, NetAmount = invoice.NetAmount,
                 Remarks = invoice.Remarks, ApprovalStatus = invoice.ApprovalStatus, PurchaseInvoice_Source = invoice.PurchaseInvoice_Source,
                 EmailStatus = db.EmailLogs.AsNoTracking()
                     .Where(log => log.Company_Id == invoice.Company_Id && log.Document_Type == "Purchase Invoice"
                         && log.Document_Id == invoice.PurchaseInvoice_Id)
                     .OrderByDescending(log => log.CreatedAt).ThenByDescending(log => log.Id)
                     .Select(log => log.Email_Status).FirstOrDefault()
             }).ToListAsync();

        public async Task<PurchaseInvoiceViewModel?> Get(Guid id)
        {
            var master = await db.PurchaseInvoiceMaster.AsNoTracking()
                .FirstOrDefaultAsync(x => x.PurchaseInvoice_Id == id && x.DeletedDate == null);
            if (master == null) return null;
            var details = await db.PurchaseInvoiceDetails.AsNoTracking()
                .Where(x => x.PurchaseInvoice_Id == id && x.DeletedAt == null).OrderBy(x => x.Id).ToListAsync();
            var detailIds = details.Where(x => x.PurchaseReceipt_Detail_Id.HasValue)
                .Select(x => x.PurchaseReceipt_Detail_Id!.Value).Distinct().ToList();
            var receiptIds = await db.PurchaseReceiptDetails.AsNoTracking()
                .Where(x => detailIds.Contains(x.PurchaseReceipt_Detail_Id))
                .ToDictionaryAsync(x => x.PurchaseReceipt_Detail_Id, x => x.PurchaseReceipt_Id);
            foreach (var detail in details)
                if (detail.PurchaseReceipt_Detail_Id.HasValue
                    && receiptIds.TryGetValue(detail.PurchaseReceipt_Detail_Id.Value, out var receiptId))
                    detail.PurchaseReceipt_Id = receiptId;
            return new PurchaseInvoiceViewModel {
                Master = master,
                Details = details,
                Charges = await db.PurchaseInvoiceCharges.AsNoTracking()
                    .Where(x => x.PurchaseInvoice_Id == id && x.DeletedAt == null).OrderBy(x => x.Id).ToListAsync()
            };
        }

        public async Task<PurchaseInvoiceViewModel> Save(PurchaseInvoiceViewModel model, string user, bool edit)
        {
            Validate(model);
            var source = model.Master!;
            var now = DateTime.UtcNow;
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            PurchaseInvoiceMasterDTO invoice;
            var oldDetails = new List<PurchaseInvoiceDetailDTO>();
            if (edit)
            {
                invoice = await db.PurchaseInvoiceMaster.FromSqlRaw("SELECT * FROM dbo.PurchaseInvoice_Master WITH (UPDLOCK, HOLDLOCK)")
                    .FirstOrDefaultAsync(x => x.PurchaseInvoice_Id == source.PurchaseInvoice_Id && x.DeletedDate == null)
                    ?? throw new KeyNotFoundException("Purchase invoice not found.");
                EnsureEditable(invoice);
                oldDetails = await db.PurchaseInvoiceDetails
                    .Where(x => x.PurchaseInvoice_Id == invoice.PurchaseInvoice_Id && x.DeletedAt == null).ToListAsync();
                if (oldDetails.Any(x => !x.PurchaseReceipt_Detail_Id.HasValue))
                    throw new ArgumentException("This legacy invoice has items without receipt links and cannot be edited.");
            }
            else
            {
                invoice = new PurchaseInvoiceMasterDTO {
                    PurchaseInvoice_Id = Guid.NewGuid(), PurchaseInvoiceNo = await GenerateNumber(),
                    PurchaseInvoice_Source = "Receipt", ApprovalStatus = "Pending", CreatedDate = now
                };
            }

            var detailIds = model.Details.Select(x => x.PurchaseReceipt_Detail_Id!.Value)
                .Concat(oldDetails.Select(x => x.PurchaseReceipt_Detail_Id!.Value)).Distinct().ToList();
            var receipts = await LockReceiptDetails(detailIds);
            foreach (var old in oldDetails)
            {
                var receipt = receipts[old.PurchaseReceipt_Detail_Id!.Value];
                if ((receipt.Invoiced_Qty ?? 0m) < old.InvoiceQty)
                    throw new ArgumentException("The receipt invoiced quantity is inconsistent and must be reconciled.");
                receipt.Invoiced_Qty = (receipt.Invoiced_Qty ?? 0m) - old.InvoiceQty;
            }

            var company = await db.Company.AsNoTracking().FirstOrDefaultAsync(x => x.Id == source.Company_Id && !x.IsDeleted)
                ?? throw new ArgumentException("Select a valid company.");
            var selected = model.Details.Select(x => x.PurchaseReceipt_Detail_Id!.Value).ToHashSet();
            var receiptMasterIds = receipts.Values.Where(x => selected.Contains(x.PurchaseReceipt_Detail_Id))
                .Select(x => x.PurchaseReceipt_Id).Distinct().ToList();
            var masters = await db.PurchaseReceiptMaster.AsNoTracking()
                .Where(x => receiptMasterIds.Contains(x.PurchaseReceipt_Id)).ToListAsync();
            if (masters.Count != receiptMasterIds.Count || masters.Any(x => x.DeletedAt != null || x.IsCancelled
                || x.Company_Id != company.Company_Id || x.Supplier_Id != source.Supplier_ID))
                throw new ArgumentException("All selected receipts must belong to the selected company and supplier.");

            var purchaseIds = receipts.Values.Where(x => selected.Contains(x.PurchaseReceipt_Detail_Id))
                .Select(x => x.Purchase_Detail_Id).Distinct().ToList();
            var purchases = await db.PurchaseDetails.AsNoTracking()
                .Where(x => purchaseIds.Contains(x.Purchase_Detail_Id) && x.DeletedAt == null)
                .ToDictionaryAsync(x => x.Purchase_Detail_Id);
            if (purchases.Count != purchaseIds.Count) throw new ArgumentException("A linked purchase item is unavailable.");
            var colors = model.Details.Select(x => x.Color_ID).Distinct().ToList();
            var sizes = model.Details.Select(x => x.Size_ID).Distinct().ToList();
            var uoms = model.Details.Select(x => x.Uom_ID).Distinct().ToList();
            if (await db.Color.CountAsync(x => colors.Contains(x.Color_Id)) != colors.Count
                || await db.Size.CountAsync(x => sizes.Contains(x.Size_Id)) != sizes.Count
                || await db.Uom.CountAsync(x => uoms.Contains(x.Uom_Id)) != uoms.Count)
                throw new ArgumentException("Select valid color, size and UOM values for every invoice item.");
            var chargeIds = model.Charges.Select(x => x.Charge_Id).ToList();
            if (await db.Charge.CountAsync(x => chargeIds.Contains(x.Charge_Id)) != chargeIds.Count)
                throw new ArgumentException("One or more charges are unavailable.");

            if (edit)
            {
                var previousCharges = await db.PurchaseInvoiceCharges.Where(x => x.PurchaseInvoice_Id == invoice.PurchaseInvoice_Id).ToListAsync();
                db.PurchaseInvoiceDetails.RemoveRange(oldDetails);
                db.PurchaseInvoiceCharges.RemoveRange(previousCharges);
                await db.SaveChangesAsync();
                invoice.UpdatedDate = now;
            }
            invoice.PurchaseInvoiceDate = source.PurchaseInvoiceDate;
            invoice.Supplier_ID = source.Supplier_ID;
            invoice.Company_Id = source.Company_Id;
            invoice.Remarks = source.Remarks;
            invoice.SubTotal = decimal.Round(model.Details.Sum(x => x.InvoiceQty * x.Rate), 3, MidpointRounding.AwayFromZero);
            invoice.AddLessTotal = model.Charges.Sum(x => x.AddLessType == "+" ? x.Amount : -x.Amount);
            invoice.NetAmount = invoice.SubTotal + invoice.AddLessTotal;
            invoice.supp_inv_no = source.supp_inv_no;
            invoice.supp_inv_date = source.supp_inv_date;
            invoice.ref_no = source.ref_no;
            invoice.PurchaseOrderTermsConditions = source.PurchaseOrderTermsConditions;
            if (invoice.NetAmount < 0) throw new ArgumentException("Deductions cannot exceed the invoice subtotal.");
            if (!edit)
            {
                db.PurchaseInvoiceMaster.Add(invoice);
                await db.SaveChangesAsync();
            }

            foreach (var line in model.Details)
            {
                var receipt = receipts[line.PurchaseReceipt_Detail_Id!.Value];
                var purchase = purchases[receipt.Purchase_Detail_Id];
                if (line.Item_ID != purchase.Item_Id
                    || (purchase.Color_Id.HasValue && purchase.Color_Id != line.Color_ID)
                    || (purchase.Size_Id.HasValue && purchase.Size_Id != line.Size_ID)
                    || (purchase.UOM_Id.HasValue && purchase.UOM_Id != line.Uom_ID))
                    throw new ArgumentException("Invoice item dimensions must match the purchase receipt.");
                var debit = receipt.Debit_Qty ?? 0m;
                var remaining = receipt.Received_Qty - debit - (receipt.Invoiced_Qty ?? 0m);
                if (line.InvoiceQty > remaining)
                    throw new ArgumentException("Invoice quantity exceeds the receipt balance after debit returns and previous invoices.");
                receipt.Invoiced_Qty = (receipt.Invoiced_Qty ?? 0m) + line.InvoiceQty;
                receipt.UpdatedBy = user;
                receipt.UpdatedAt = now;
                db.PurchaseInvoiceDetails.Add(new PurchaseInvoiceDetailDTO {
                    PurchaseInvoiceDetail_Id = Guid.NewGuid(), PurchaseInvoice_Id = invoice.PurchaseInvoice_Id,
                    PurchaseReceipt_Detail_Id = line.PurchaseReceipt_Detail_Id, Item_ID = line.Item_ID,
                    Color_ID = line.Color_ID, Size_ID = line.Size_ID, Uom_ID = line.Uom_ID,
                    Received_Qty = receipt.Received_Qty, DebitQty = debit, InvoiceQty = line.InvoiceQty,
                    BalQty = remaining - line.InvoiceQty, Rate = line.Rate, Remarks = line.Remarks,
                    CreatedBy = user, CreatedAt = now
                });
            }
            foreach (var charge in model.Charges)
                db.PurchaseInvoiceCharges.Add(new PurchaseInvoiceChargeDTO {
                    PurchaseInvoice_Id = invoice.PurchaseInvoice_Id, Invoice_Id = invoice.PurchaseInvoice_Id,
                    Charge_Id = charge.Charge_Id, AddLessType = charge.AddLessType,
                    Percentage = charge.Percentage, Amount = charge.Amount, Remarks = charge.Remarks,
                    CreatedBy = user, CreatedAt = now
                });

            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return (await Get(invoice.PurchaseInvoice_Id))!;
        }

        //public async Task<bool> Delete(Guid id, string user)
        //{
        //    await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        //    var invoice = await db.PurchaseInvoiceMaster.FromSqlRaw("SELECT * FROM dbo.PurchaseInvoice_Master WITH (UPDLOCK, HOLDLOCK)")
        //        .FirstOrDefaultAsync(x => x.PurchaseInvoice_Id == id && x.DeletedDate == null);
        //    if (invoice == null) return false;
        //    EnsureEditable(invoice);
        //    var details = await db.PurchaseInvoiceDetails.Where(x => x.PurchaseInvoice_Id == id && x.DeletedAt == null).ToListAsync();
        //    if (details.Any(x => !x.PurchaseReceipt_Detail_Id.HasValue))
        //        throw new ArgumentException("This legacy invoice has items without receipt links and cannot be deleted.");
        //    var receipts = await LockReceiptDetails(details.Select(x => x.PurchaseReceipt_Detail_Id!.Value).Distinct().ToList());
        //    var now = DateTime.UtcNow;
        //    foreach (var detail in details)
        //    {
        //        var receipt = receipts[detail.PurchaseReceipt_Detail_Id!.Value];
        //        if ((receipt.Invoiced_Qty ?? 0m) < detail.InvoiceQty)
        //            throw new ArgumentException("The receipt invoiced quantity is inconsistent and must be reconciled.");
        //        receipt.Invoiced_Qty = (receipt.Invoiced_Qty ?? 0m) - detail.InvoiceQty;
        //        receipt.UpdatedBy = user;
        //        receipt.UpdatedAt = now;
        //        detail.DeletedBy = user;
        //        detail.DeletedAt = now;
        //    }
        //    var charges = await db.PurchaseInvoiceCharges.Where(x => x.PurchaseInvoice_Id == id && x.DeletedAt == null).ToListAsync();
        //    foreach (var charge in charges) { charge.DeletedBy = user; charge.DeletedAt = now; }
        //    invoice.DeletedDate = now;
        //    await db.SaveChangesAsync();
        //    await tx.CommitAsync();
        //    return true;
        //}

        public async Task<bool> Delete(Guid id, string user)
        {
            await using var tx = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

            var invoice = await db.PurchaseInvoiceMaster
                .FromSqlRaw("SELECT * FROM dbo.PurchaseInvoice_Master WITH (UPDLOCK, HOLDLOCK)")
                .FirstOrDefaultAsync(x => x.PurchaseInvoice_Id == id);

            if (invoice == null)
                return false;

            EnsureEditable(invoice);

            var details = await db.PurchaseInvoiceDetails
                .Where(x => x.PurchaseInvoice_Id == id)
                .ToListAsync();

            if (details.Any(x => !x.PurchaseReceipt_Detail_Id.HasValue))
                throw new ArgumentException(
                    "This legacy invoice has items without receipt links and cannot be deleted.");

            var receipts = await LockReceiptDetails(
                details.Select(x => x.PurchaseReceipt_Detail_Id!.Value)
                    .Distinct().ToList());

            var now = DateTime.UtcNow;

            foreach (var detail in details)
            {
                var receipt = receipts[detail.PurchaseReceipt_Detail_Id!.Value];

                if ((receipt.Invoiced_Qty ?? 0m) < detail.InvoiceQty)
                    throw new ArgumentException(
                        "The receipt invoiced quantity is inconsistent and must be reconciled.");

                receipt.Invoiced_Qty =
                    (receipt.Invoiced_Qty ?? 0m) - detail.InvoiceQty;

                receipt.UpdatedBy = user;
                receipt.UpdatedAt = now;
            }

            // Permanently delete invoice charges
            var charges = await db.PurchaseInvoiceCharges
                .Where(x => x.PurchaseInvoice_Id == id)
                .ToListAsync();

            db.PurchaseInvoiceCharges.RemoveRange(charges);

            // Permanently delete invoice details
            db.PurchaseInvoiceDetails.RemoveRange(details);

            // Permanently delete invoice master
            db.PurchaseInvoiceMaster.Remove(invoice);

            await db.SaveChangesAsync();

            await tx.CommitAsync();

            return true;
        }


        private async Task<Dictionary<Guid, PurchaseReceiptDetailDTO>> LockReceiptDetails(List<Guid> ids)
        {
            var receiptIds = await db.PurchaseReceiptDetails.AsNoTracking()
                .Where(x => ids.Contains(x.PurchaseReceipt_Detail_Id)).Select(x => x.PurchaseReceipt_Id).Distinct().ToListAsync();
            await db.PurchaseReceiptMaster.FromSqlRaw("SELECT * FROM dbo.PurchaseReceipt_Master WITH (UPDLOCK, HOLDLOCK)")
                .Where(x => receiptIds.Contains(x.PurchaseReceipt_Id)).OrderBy(x => x.PurchaseReceipt_Id).ToListAsync();
            var details = await db.PurchaseReceiptDetails.FromSqlRaw("SELECT * FROM dbo.PurchaseReceipt_Detail WITH (UPDLOCK, HOLDLOCK)")
                .Where(x => ids.Contains(x.PurchaseReceipt_Detail_Id) && x.DeletedAt == null)
                .OrderBy(x => x.PurchaseReceipt_Detail_Id).ToDictionaryAsync(x => x.PurchaseReceipt_Detail_Id);
            if (details.Count != ids.Count) throw new ArgumentException("A linked purchase receipt item is unavailable.");
            return details;
        }

        private static void EnsureEditable(PurchaseInvoiceMasterDTO invoice)
        {
            if (invoice.ApprovalStatus != "Pending")
                throw new ArgumentException("Only pending purchase invoices can be edited or deleted.");
        }

        private static void Validate(PurchaseInvoiceViewModel model)
        {
            if (model.Master == null || model.Master.PurchaseInvoiceDate == default
                || model.Master.Supplier_ID == Guid.Empty || !model.Master.Company_Id.HasValue)
                throw new ArgumentException("Invoice date, company and supplier are required.");
            if (model.Details == null || model.Details.Count == 0 || model.Details.Any(x =>
                !x.PurchaseReceipt_Detail_Id.HasValue || x.PurchaseReceipt_Detail_Id == Guid.Empty
                || x.Item_ID == Guid.Empty || x.Color_ID == Guid.Empty || x.Size_ID == Guid.Empty || x.Uom_ID == Guid.Empty
                || x.InvoiceQty <= 0 || x.InvoiceQty > 999999999999999.999m || decimal.Round(x.InvoiceQty, 3) != x.InvoiceQty
                || x.Rate < 0 || x.Rate > 99999999999999.9999m || decimal.Round(x.Rate, 4) != x.Rate))
                throw new ArgumentException("Each invoice item requires a receipt, item, color, size, UOM, positive quantity and non-negative rate.");
            if (model.Details.Select(x => x.PurchaseReceipt_Detail_Id).Distinct().Count() != model.Details.Count)
                throw new ArgumentException("A receipt item can appear only once per invoice.");
            if (model.Charges == null || model.Charges.Any(x => x.Charge_Id == Guid.Empty || (x.AddLessType != "+" && x.AddLessType != "-")
                || x.Percentage < 0 || x.Percentage > 999.99m || decimal.Round(x.Percentage, 2) != x.Percentage
                || x.Amount <= 0 || x.Amount > 9999999999.99m || decimal.Round(x.Amount, 2) != x.Amount)
                || model.Charges.Select(x => x.Charge_Id).Distinct().Count() != model.Charges.Count)
                throw new ArgumentException("Charges must be unique and have a valid type, percentage and positive amount.");
            if (!model.Details.Any(x => x.Rate > 0))
                throw new ArgumentException("At least one invoice item must have a positive rate.");
        }
    }
}
