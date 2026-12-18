using Erp.Domain.DTO;
using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Domain.Model.Purchase;
using Erp.Repository.Data;
using Erp.Repository.Interfaces.Purchase;
using Microsoft.EntityFrameworkCore;

namespace Erp.Repository.Implementation.Purchase
{
    public class PurchaseReceiptRepository : IPurchaseReceiptRepository
    {
        private readonly AppDBContext _dbContext;

        public PurchaseReceiptRepository(AppDBContext dbContext)
        {
            _dbContext = dbContext;
        }

        public Task<string> GenerateNumber() => DocumentNumberGenerator.Generate(_dbContext, nameof(Utility.Costants.PurchaseReceipt),
            _dbContext.PurchaseReceiptMaster.Select(x => x.Receipt_No));

        public async Task<List<PurchaseReceiptMasterDTO>> GetReceipts(
            string? searchText,
            DateTime? fromDate,
            DateTime? toDate)
        {
            var query =
                from receipt in _dbContext.PurchaseReceiptMaster.AsNoTracking()
                join supplier in _dbContext.Supplier.AsNoTracking()
                    on receipt.Supplier_Id equals supplier.Supplier_Id
                join company in _dbContext.Company.AsNoTracking()
                    on receipt.Company_Id equals company.Company_Id
                where receipt.DeletedAt == null
                    && (string.IsNullOrWhiteSpace(searchText)
                        || receipt.Receipt_No.Contains(searchText)
                        || (receipt.Supplier_Invoice_No ?? string.Empty).Contains(searchText)
                        || (supplier.Supplier_Name ?? string.Empty).Contains(searchText))
                    && (!fromDate.HasValue || receipt.Receipt_Date >= fromDate.Value)
                    && (!toDate.HasValue || receipt.Receipt_Date < toDate.Value.Date.AddDays(1))
                orderby receipt.Id descending
                select new PurchaseReceiptMasterDTO
                {
                    Id = receipt.Id,
                    PurchaseReceipt_Id = receipt.PurchaseReceipt_Id,
                    Receipt_No = receipt.Receipt_No,
                    Receipt_Date = receipt.Receipt_Date,
                    Company_Id = receipt.Company_Id,
                    Company_Name = company.Company_Name,
                    Supplier_Id = receipt.Supplier_Id,
                    Supplier_Name = supplier.Supplier_Name,
                    Dc_No = receipt.Dc_No,
                    Dc_Date = receipt.Dc_Date,
                    Supplier_Invoice_No = receipt.Supplier_Invoice_No,
                    Supplier_Invoice_Date = receipt.Supplier_Invoice_Date,
                    Remarks = receipt.Remarks,
                    IsApproved = receipt.IsApproved,
                    IsCancelled = receipt.IsCancelled,
                    CreatedBy = receipt.CreatedBy,
                    CreatedAt = receipt.CreatedAt,
                    UpdatedBy = receipt.UpdatedBy,
                    UpdatedAt = receipt.UpdatedAt,
                    DeletedBy = receipt.DeletedBy,
                    DeletedAt = receipt.DeletedAt
                };

            return await query.ToListAsync();
        }

        public async Task<PurchaseReceiptViewModel?> GetReceipt(Guid receiptId)
        {
            var master = await (
                from receipt in _dbContext.PurchaseReceiptMaster.AsNoTracking()
                join supplier in _dbContext.Supplier.AsNoTracking()
                    on receipt.Supplier_Id equals supplier.Supplier_Id
                join company in _dbContext.Company.AsNoTracking()
                    on receipt.Company_Id equals company.Company_Id
                where receipt.PurchaseReceipt_Id == receiptId && receipt.DeletedAt == null
                select new PurchaseReceiptMasterDTO
                {
                    Id = receipt.Id,
                    PurchaseReceipt_Id = receipt.PurchaseReceipt_Id,
                    Receipt_No = receipt.Receipt_No,
                    Receipt_Date = receipt.Receipt_Date,
                    Company_Id = receipt.Company_Id,
                    Supplier_Id = receipt.Supplier_Id,
                    Dc_No = receipt.Dc_No,
                    Dc_Date = receipt.Dc_Date,
                    Supplier_Invoice_No = receipt.Supplier_Invoice_No,
                    Supplier_Invoice_Date = receipt.Supplier_Invoice_Date,
                    Remarks = receipt.Remarks,
                    IsApproved = receipt.IsApproved,
                    IsCancelled = receipt.IsCancelled,
                    CreatedBy = receipt.CreatedBy,
                    CreatedAt = receipt.CreatedAt,
                    UpdatedBy = receipt.UpdatedBy,
                    UpdatedAt = receipt.UpdatedAt,
                    DeletedBy = receipt.DeletedBy,
                    DeletedAt = receipt.DeletedAt,
                    Supplier_Name = supplier.Supplier_Name,
                    Company_Name = company.Company_Name
                }).FirstOrDefaultAsync();

            if (master == null)
            {
                return null;
            }

            var details = await (
                from receiptDetail in _dbContext.PurchaseReceiptDetails.AsNoTracking()
                join purchaseDetail in _dbContext.PurchaseDetails.AsNoTracking()
                    on receiptDetail.Purchase_Detail_Id equals purchaseDetail.Purchase_Detail_Id
                join purchase in _dbContext.PurchaseMaster.AsNoTracking()
                    on purchaseDetail.Purchase_Id equals purchase.Purchase_Id
                join item in _dbContext.Item.AsNoTracking()
                    on purchaseDetail.Item_Id equals item.Item_Id
                where receiptDetail.PurchaseReceipt_Id == receiptId
                    && receiptDetail.DeletedAt == null
                orderby receiptDetail.Id
                select new PurchaseReceiptDetailDTO
                {
                    Id = receiptDetail.Id,
                    PurchaseReceipt_Detail_Id = receiptDetail.PurchaseReceipt_Detail_Id,
                    PurchaseReceipt_Id = receiptDetail.PurchaseReceipt_Id,
                    Purchase_Detail_Id = receiptDetail.Purchase_Detail_Id,
                    Received_Qty = receiptDetail.Received_Qty,
                    Accepted_Qty = receiptDetail.Accepted_Qty,
                    Rejected_Qty = receiptDetail.Rejected_Qty,
                    Shortage_Qty = receiptDetail.Shortage_Qty,
                    Excess_Qty = receiptDetail.Excess_Qty,
                    Return_Qty = receiptDetail.Return_Qty,
                    Receivable_Qty = receiptDetail.Receivable_Qty,
                    Debit_Qty = receiptDetail.Debit_Qty,
                    Invoiced_Qty = receiptDetail.Invoiced_Qty,
                    Bal_Qty = receiptDetail.Bal_Qty,
                    Rate = receiptDetail.Rate,
                    Remarks = receiptDetail.Remarks,
                    CreatedBy = receiptDetail.CreatedBy,
                    CreatedAt = receiptDetail.CreatedAt,
                    UpdatedBy = receiptDetail.UpdatedBy,
                    UpdatedAt = receiptDetail.UpdatedAt,
                    DeletedBy = receiptDetail.DeletedBy,
                    DeletedAt = receiptDetail.DeletedAt,
                    Purchase_Id = purchase.Purchase_Id,
                    Purchase_No = purchase.Purchase_No,
                    Item_Id = purchaseDetail.Item_Id,
                    Item_Name = item.Item_Name,
                    UOM_Id = purchaseDetail.UOM_Id,
                    Color_Id = purchaseDetail.Color_Id,
                    Size_Id = purchaseDetail.Size_Id,
                    Ordered_Qty = purchaseDetail.Quantity,
                    Previously_Received_Qty = purchaseDetail.Received_Qty
                        - receiptDetail.Received_Qty
                }).ToListAsync();

            var detailIds = details.Select(x => x.Purchase_Detail_Id).Distinct().ToList();
            var excessSettings = await GetExcessSettings();
            var netReceivedQuantities = await PurchaseReceiptBalance.GetNetReceivedQuantities(_dbContext, detailIds);
            var legacy = await PurchaseReturnRepository.LegacyReturnPurchaseIds(_dbContext, details.Select(x => x.Purchase_Id).Distinct().ToList());
            foreach (var detail in details)
            {
                detail.Max_Excess_Qty = excessSettings == null
                    ? null : MaxExcessQuantity(detail.Ordered_Qty, excessSettings);
                detail.Balance_Reconciled = !legacy.Contains(detail.Purchase_Id);
                if (detail.Balance_Reconciled)
                {
                    var currentNetQty = detail.Received_Qty - (detail.Receivable_Qty ?? 0m);
                    detail.Previously_Received_Qty =
                        netReceivedQuantities.GetValueOrDefault(detail.Purchase_Detail_Id) - currentNetQty;
                }
            }

            return new PurchaseReceiptViewModel
            {
                PurchaseReceipt_Master = master,
                PurchaseReceipt_Details = details
            };
        }

        public async Task<List<PurchaseReceiptDetailDTO>> GetPurchaseDetails(Guid purchaseId)
        {
            if (!await _dbContext.PurchaseMaster.AnyAsync(purchase =>
                purchase.Purchase_Id == purchaseId && purchase.DeletedAt == null
                && purchase.IsApproved && !purchase.IsCancelled))
            {
                throw new ArgumentException("Purchase must be approved before it can be received.");
            }
            await PurchaseReturnRepository.EnsureNoLegacyReturns(_dbContext, new List<Guid> { purchaseId });
            var excessSettings = await GetExcessSettings();
            var details = await (
                from purchase in _dbContext.PurchaseMaster.AsNoTracking()
                join purchaseDetail in _dbContext.PurchaseDetails.AsNoTracking()
                    on purchase.Purchase_Id equals purchaseDetail.Purchase_Id
                join item in _dbContext.Item.AsNoTracking()
                    on purchaseDetail.Item_Id equals item.Item_Id
                where purchase.Purchase_Id == purchaseId
                    && purchase.DeletedAt == null
                    && purchaseDetail.DeletedAt == null
                orderby purchaseDetail.Id
                select new PurchaseReceiptDetailDTO
                {
                    Purchase_Id = purchase.Purchase_Id,
                    Purchase_Detail_Id = purchaseDetail.Purchase_Detail_Id,
                    Purchase_No = purchase.Purchase_No,
                    Item_Id = purchaseDetail.Item_Id,
                    Item_Name = item.Item_Name,
                    UOM_Id = purchaseDetail.UOM_Id,
                    Color_Id = purchaseDetail.Color_Id,
                    Size_Id = purchaseDetail.Size_Id,
                    Ordered_Qty = purchaseDetail.Quantity,
                    Previously_Received_Qty = 0,
                    AppRate = purchaseDetail.AppRate
                }).ToListAsync();
            if (details.Any(detail => !detail.AppRate.HasValue || detail.AppRate.Value < 0))
            {
                throw new ArgumentException("Every purchase line must have an approved rate before it can be received. Update the purchase approval.");
            }
            var netReceivedQuantities = await PurchaseReceiptBalance.GetNetReceivedQuantities(
                _dbContext,
                details.Select(detail => detail.Purchase_Detail_Id).ToList());
            foreach (var detail in details)
            {
                detail.Rate = detail.AppRate!.Value;
                detail.Previously_Received_Qty =
                    netReceivedQuantities.GetValueOrDefault(detail.Purchase_Detail_Id);
                detail.Max_Excess_Qty = excessSettings == null
                    ? null : MaxExcessQuantity(detail.Ordered_Qty, excessSettings);
            }
            return details;
        }

        public async Task<PurchaseReceiptViewModel> Save(PurchaseReceiptViewModel model)
        {
            var source = model.PurchaseReceipt_Master
                ?? throw new ArgumentException("PurchaseReceipt_Master is required.");
            ValidateSupplierDc(source);
            var sourceDetails = model.PurchaseReceipt_Details
                ?? throw new ArgumentException("PurchaseReceipt_Details is required.");
            if (sourceDetails.Count == 0)
            {
                throw new ArgumentException("At least one purchase receipt detail is required.");
            }
            ValidateReceiptQuantities(sourceDetails);

            if (string.IsNullOrWhiteSpace(source.Receipt_No))
            {
                throw new ArgumentException("Receipt_No is required.");
            }

            if (source.Receipt_No.Length > 15)
            {
                throw new ArgumentException("Receipt_No cannot exceed 15 characters when adding stock.");
            }
            ValidateExcessStockNumber(source.Receipt_No, sourceDetails);

            var purchaseDetailIds = sourceDetails
                .Select(detail => detail.Purchase_Detail_Id)
                .ToList();
            if (purchaseDetailIds.Any(id => id == Guid.Empty)
                || purchaseDetailIds.Distinct().Count() != purchaseDetailIds.Count)
            {
                throw new ArgumentException("Each purchase detail must be valid and appear only once.");
            }

            await using var transaction = await _dbContext.Database.BeginTransactionAsync();
            try
            {
                var purchaseDetails = await _dbContext.PurchaseDetails.FromSqlRaw("SELECT * FROM dbo.Purchase_Detail WITH (UPDLOCK, HOLDLOCK)")
                    .Where(detail => purchaseDetailIds.Contains(detail.Purchase_Detail_Id)
                        && detail.DeletedAt == null)
                    .ToListAsync();
                if (purchaseDetails.Count != purchaseDetailIds.Count)
                {
                    throw new ArgumentException("One or more purchase details were not found.");
                }

                await ValidateExcessLimits(sourceDetails, purchaseDetails.ToDictionary(row => row.Purchase_Detail_Id));

                var purchaseIds = purchaseDetails.Select(detail => detail.Purchase_Id).Distinct().ToList();
                await PurchaseReturnRepository.EnsureNoLegacyReturns(_dbContext, purchaseIds);
                var purchases = await _dbContext.PurchaseMaster
                    .Where(purchase => purchaseIds.Contains(purchase.Purchase_Id)
                        && purchase.DeletedAt == null)
                    .ToDictionaryAsync(purchase => purchase.Purchase_Id);
                if (purchases.Count != purchaseIds.Count)
                {
                    throw new ArgumentException("One or more linked purchases were not found.");
                }
                if (purchases.Values.Any(purchase => !purchase.IsApproved || purchase.IsCancelled))
                {
                    throw new ArgumentException("Purchase must be approved before it can be received.");
                }
                if (purchaseDetails.Any(detail => !detail.AppRate.HasValue || detail.AppRate.Value < 0))
                {
                    throw new ArgumentException("Every purchase line must have an approved rate before it can be received. Update the purchase approval.");
                }

                if (purchases.Values.Any(purchase =>
                        purchase.Company_Id != source.Company_Id
                        || purchase.Supplier_Id != source.Supplier_Id))
                {
                    throw new ArgumentException(
                        "Receipt company and supplier must match the linked purchase orders.");
                }

                var itemIds = purchaseDetails.Select(detail => detail.Item_Id).Distinct().ToList();
                var itemsById = await _dbContext.Item
                    .Where(item => itemIds.Contains(item.Item_Id))
                    .ToDictionaryAsync(item => item.Item_Id);
                if (itemsById.Count != itemIds.Count)
                {
                    throw new ArgumentException("One or more purchase items were not found.");
                }

                var now = DateTime.UtcNow;
                await PurchaseReceiptBalance.Update(_dbContext, purchaseDetails);
                var netReceivedQuantities = await PurchaseReceiptBalance.GetNetReceivedQuantities(
                    _dbContext,
                    purchaseDetailIds);
                var receiptId = Guid.NewGuid();
                var receipt = new PurchaseReceiptMasterDTO
                {
                    PurchaseReceipt_Id = receiptId,
                    Receipt_No = source.Receipt_No,
                    Receipt_Date = source.Receipt_Date == default ? now : source.Receipt_Date,
                    Company_Id = source.Company_Id,
                    Supplier_Id = source.Supplier_Id,
                    Dc_No = source.Dc_No,
                    Dc_Date = source.Dc_Date,
                    Supplier_Invoice_No = source.Supplier_Invoice_No,
                    Supplier_Invoice_Date = source.Supplier_Invoice_Date,
                    Remarks = source.Remarks,
                    IsApproved = source.IsApproved,
                    IsCancelled = source.IsCancelled,
                    CreatedBy = source.CreatedBy,
                    CreatedAt = now
                };

                _dbContext.PurchaseReceiptMaster.Add(receipt);
                await _dbContext.SaveChangesAsync();

                var receiptDetails = new List<PurchaseReceiptDetailDTO>(sourceDetails.Count);
                var stockDetails = new List<StockDetailDTO>(sourceDetails.Count);
                foreach (var sourceDetail in sourceDetails)
                {
                    var purchaseDetail = purchaseDetails.Single(detail =>
                        detail.Purchase_Detail_Id == sourceDetail.Purchase_Detail_Id);
                    sourceDetail.Rate = purchaseDetail.AppRate!.Value;
                    var item = itemsById[purchaseDetail.Item_Id];
                    var receivedQty = sourceDetail.Received_Qty;
                    var acceptedQty = sourceDetail.Accepted_Qty;
                    var rejectedQty = sourceDetail.Rejected_Qty;
                    if (netReceivedQuantities.GetValueOrDefault(purchaseDetail.Purchase_Detail_Id) + receivedQty
                        > purchaseDetail.Quantity)
                        throw new ArgumentException("Received quantity cannot exceed the ordered quantity.");
                    purchaseDetail.UpdatedBy = source.CreatedBy;
                    purchaseDetail.UpdatedAt = now;

                    receiptDetails.Add(new PurchaseReceiptDetailDTO
                    {
                        PurchaseReceipt_Detail_Id = Guid.NewGuid(),
                        PurchaseReceipt_Id = receiptId,
                        Purchase_Detail_Id = purchaseDetail.Purchase_Detail_Id,
                        Received_Qty = receivedQty,
                        Accepted_Qty = sourceDetail.Accepted_Qty,
                        Rejected_Qty = sourceDetail.Rejected_Qty,
                        Shortage_Qty = sourceDetail.Shortage_Qty,
                        Excess_Qty = sourceDetail.Excess_Qty ?? 0,
                        Rate = sourceDetail.Rate,
                        Remarks = sourceDetail.Remarks,
                        CreatedBy = source.CreatedBy,
                        CreatedAt = now
                    });

                    // 1. Accepted Stock
                    if (acceptedQty > 0)
                    {
                        stockDetails.Add(new StockDetailDTO
                        {
                            Stock_Id = Guid.NewGuid(),
                            StockNo = receipt.Receipt_No, // GR-2026-00001
                            ItemId = purchaseDetail.Item_Id,
                            ColorId = purchaseDetail.Color_Id,
                            SizeId = purchaseDetail.Size_Id,
                            Qty = acceptedQty,
                            Rate = sourceDetail.Rate,
                            BalQty = acceptedQty,
                            StockDate = receipt.Receipt_Date,
                            Company_Id = receipt.Company_Id,
                            Uom_Id = purchaseDetail.UOM_Id ?? item.Uom_Id,
                            SupplierId = receipt.Supplier_Id,
                            Remarks = sourceDetail.Remarks ?? receipt.Remarks,
                            MarkupRate = 0,
                            ItemCode = item.Item_Code,
                            IsActive = true,
                            IsDeleted = false,
                            CreatedBy = source.CreatedBy,
                            CreatedAt = now
                        });
                    }

                    // 2. Rejected Stock
                    if (rejectedQty > 0)
                    {
                        // Change GR to RG
                        var rejectedStockNo = "RG" + receipt.Receipt_No.Substring(2);

                        stockDetails.Add(new StockDetailDTO
                        {
                            Stock_Id = Guid.NewGuid(),
                            StockNo = rejectedStockNo, // RG-2026-00001
                            ItemId = purchaseDetail.Item_Id,
                            ColorId = purchaseDetail.Color_Id,
                            SizeId = purchaseDetail.Size_Id,
                            Qty = rejectedQty,
                            Rate = sourceDetail.Rate,
                            BalQty = rejectedQty,
                            StockDate = receipt.Receipt_Date,
                            Company_Id = receipt.Company_Id,
                            Uom_Id = purchaseDetail.UOM_Id ?? item.Uom_Id,
                            SupplierId = receipt.Supplier_Id,
                            Remarks = sourceDetail.Remarks ?? receipt.Remarks,
                            MarkupRate = 0,
                            ItemCode = item.Item_Code,
                            IsActive = true,
                            IsDeleted = false,
                            CreatedBy = source.CreatedBy,
                            CreatedAt = now
                        });
                    }
                    if (sourceDetail.Excess_Qty > 0)
                    {
                        stockDetails.Add(new StockDetailDTO
                        {
                            Stock_Id = Guid.NewGuid(),
                            StockNo = ExcessStockNumber(receipt.Receipt_No),
                            ItemId = purchaseDetail.Item_Id,
                            ColorId = purchaseDetail.Color_Id,
                            SizeId = purchaseDetail.Size_Id,
                            Qty = sourceDetail.Excess_Qty.Value,
                            Rate = sourceDetail.Rate,
                            BalQty = sourceDetail.Excess_Qty.Value,
                            StockDate = receipt.Receipt_Date,
                            Company_Id = receipt.Company_Id,
                            Uom_Id = purchaseDetail.UOM_Id ?? item.Uom_Id,
                            SupplierId = receipt.Supplier_Id,
                            Remarks = sourceDetail.Remarks ?? receipt.Remarks,
                            MarkupRate = 0,
                            ItemCode = item.Item_Code,
                            IsActive = true,
                            IsDeleted = false,
                            CreatedBy = source.CreatedBy,
                            CreatedAt = now
                        });
                    }
                    /////

                }

                await _dbContext.PurchaseReceiptDetails.AddRangeAsync(receiptDetails);
                await _dbContext.StockDetails.AddRangeAsync(stockDetails);
                await _dbContext.SaveChangesAsync();
                await PurchaseReceiptBalance.Update(_dbContext, purchaseDetails);
                await transaction.CommitAsync();

                return (await GetReceipt(receiptId))!;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }


        public async Task<bool> Delete(Guid receiptId, string? deletedBy)
        {
            await using var transaction =
                await _dbContext.Database.BeginTransactionAsync();

            try
            {
                // 1. Get Purchase Receipt
                var receipt = await _dbContext.PurchaseReceiptMaster
                    .FromSqlRaw(
                        "SELECT * FROM dbo.PurchaseReceipt_Master WITH (UPDLOCK, HOLDLOCK)")
                    .FirstOrDefaultAsync(row =>
                        row.PurchaseReceipt_Id == receiptId &&
                        row.DeletedAt == null);

                if (receipt == null)
                    return false;

                // 2. Check Purchase Return History
                if (await _dbContext.PurchaseReturnMaster
                    .AnyAsync(x => x.PurchaseReceipt_Id == receiptId))
                {
                    throw new ArgumentException(
                        "This receipt has purchase return history and cannot be deleted.");
                }
                if (await HasPurchaseInvoices(receiptId))
                    throw new ArgumentException("This receipt has purchase invoices and cannot be deleted.");

                // 3. Generate Accepted and Rejected Stock Numbers
                var acceptedStockNo = receipt.Receipt_No;

                if (string.IsNullOrWhiteSpace(acceptedStockNo) ||
                    acceptedStockNo.Length < 3)
                {
                    throw new ArgumentException("Invalid receipt number.");
                }

                var rejectedStockNo = "RG" + acceptedStockNo.Substring(2);
                var excessStockNo = ExcessStockNumber(acceptedStockNo);

                // 4. Get Receipt Details
                var details = await _dbContext.PurchaseReceiptDetails
                    .Where(row =>
                        row.PurchaseReceipt_Id == receiptId &&
                        row.DeletedAt == null)
                    .ToListAsync();

                var purchaseDetailIds = details
                    .Select(row => row.Purchase_Detail_Id)
                    .Distinct()
                    .ToList();

                // 5. Lock Purchase Details
                var purchaseDetails = await _dbContext.PurchaseDetails
                    .FromSqlRaw(
                        "SELECT * FROM dbo.Purchase_Detail WITH (UPDLOCK, HOLDLOCK)")
                    .Where(row =>
                        purchaseDetailIds.Contains(row.Purchase_Detail_Id))
                    .ToDictionaryAsync(row => row.Purchase_Detail_Id);

                if (purchaseDetails.Count != purchaseDetailIds.Count)
                {
                    throw new ArgumentException(
                        "One or more linked purchase details were not found.");
                }

                // 6. Get BOTH Accepted and Rejected Stock
                var stockRows = await _dbContext.StockDetails
                    .FromSqlRaw(
                        "SELECT * FROM dbo.StockDetail WITH (UPDLOCK, HOLDLOCK)")
                    .Where(row =>
                        (row.StockNo == acceptedStockNo ||
                         row.StockNo == rejectedStockNo ||
                         row.StockNo == excessStockNo) &&
                        row.Company_Id == receipt.Company_Id &&
                        row.SupplierId == receipt.Supplier_Id)
                    .ToListAsync();

                // 7. Check Whether Stock Has Already Been Used
                if (stockRows.Any(row =>
                    (row.BalQty ?? row.Qty) != row.Qty ||
                    (row.AllotedQty ?? 0) > 0))
                {
                    throw new ArgumentException(
                        "Stock from this receipt has already been used or allocated; the receipt cannot be deleted.");
                }

                var now = DateTime.UtcNow;
                await PurchaseReceiptBalance.Update(_dbContext, purchaseDetails.Values.ToList());
                var netReceivedQuantities = await PurchaseReceiptBalance.GetNetReceivedQuantities(
                    _dbContext,
                    purchaseDetailIds);

                // 8. Restore Purchase Received Quantity
                foreach (var group in details.GroupBy(row => row.Purchase_Detail_Id))
                {
                    var purchaseDetail = purchaseDetails[group.Key];

                    var removedQty = group.Sum(row => row.Received_Qty);

                    if (netReceivedQuantities.GetValueOrDefault(group.Key) < removedQty)
                    {
                        throw new ArgumentException(
                            "This receipt cannot be deleted because its received quantity is no longer available.");
                    }

                    purchaseDetail.UpdatedBy = deletedBy;
                    purchaseDetail.UpdatedAt = now;
                }

                // 9. Permanently Delete Accepted and Rejected Stock
                if (stockRows.Any())
                {
                    _dbContext.StockDetails.RemoveRange(stockRows);
                }

                // 10. Permanently Delete ALL Receipt Details
                var allReceiptDetails = await _dbContext.PurchaseReceiptDetails
                    .Where(x => x.PurchaseReceipt_Id == receiptId)
                    .ToListAsync();

                if (allReceiptDetails.Any())
                {
                    _dbContext.PurchaseReceiptDetails
                        .RemoveRange(allReceiptDetails);
                }

                // 11. Permanently Delete Receipt Master
                _dbContext.PurchaseReceiptMaster.Remove(receipt);

                // 12. Save Changes
                await _dbContext.SaveChangesAsync();
                await PurchaseReceiptBalance.Update(_dbContext, purchaseDetails.Values.ToList());

                // 13. Commit Transaction
                await transaction.CommitAsync();

                return true;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }


        public async Task<PurchaseReceiptViewModel> Update(PurchaseReceiptViewModel model)
        {
            var source = model.PurchaseReceipt_Master
                ?? throw new ArgumentException("PurchaseReceipt_Master is required.");
            ValidateSupplierDc(source);
            var sourceDetails = model.PurchaseReceipt_Details
                ?? throw new ArgumentException("PurchaseReceipt_Details is required.");
            if (sourceDetails.Count == 0)
                throw new ArgumentException("At least one purchase receipt detail is required.");
            ValidateReceiptQuantities(sourceDetails);

            await using var transaction = await _dbContext.Database.BeginTransactionAsync();
            try
            {
                var receipt = await _dbContext.PurchaseReceiptMaster.FromSqlRaw("SELECT * FROM dbo.PurchaseReceipt_Master WITH (UPDLOCK, HOLDLOCK)")
                    .FirstOrDefaultAsync(row => row.PurchaseReceipt_Id == source.PurchaseReceipt_Id
                        && row.DeletedAt == null)
                    ?? throw new ArgumentException("Purchase receipt not found.");
                if (await _dbContext.PurchaseReturnMaster.AnyAsync(x => x.PurchaseReceipt_Id == receipt.PurchaseReceipt_Id && x.DeletedAt == null))
                    throw new ArgumentException("This receipt has a purchase return and cannot be edited.");
                if (await HasPurchaseInvoices(receipt.PurchaseReceipt_Id))
                    throw new ArgumentException("This receipt has purchase invoices and cannot be edited.");

                var existingDetails = await _dbContext.PurchaseReceiptDetails
                    .Where(row => row.PurchaseReceipt_Id == receipt.PurchaseReceipt_Id
                        && row.DeletedAt == null)
                    .ToListAsync();
                var existingPurchaseDetailIds = existingDetails
                    .Select(row => row.Purchase_Detail_Id)
                    .ToHashSet();
                if (sourceDetails.Count != existingDetails.Count
                    || sourceDetails.Select(row => row.Purchase_Detail_Id).Distinct().Count() != sourceDetails.Count
                    || sourceDetails.Any(row => !existingPurchaseDetailIds.Contains(row.Purchase_Detail_Id)))
                {
                    throw new ArgumentException("Receipt items cannot be added or removed when updating.");
                }

                var purchaseDetailIds = existingDetails.Select(row => row.Purchase_Detail_Id).ToList();
                var purchaseDetails = await _dbContext.PurchaseDetails.FromSqlRaw("SELECT * FROM dbo.Purchase_Detail WITH (UPDLOCK, HOLDLOCK)")
                    .Where(row => purchaseDetailIds.Contains(row.Purchase_Detail_Id))
                    .ToDictionaryAsync(row => row.Purchase_Detail_Id);
                if (purchaseDetails.Count != purchaseDetailIds.Count)
                    throw new ArgumentException("One or more linked purchase details were not found.");
                await ValidateExcessLimits(sourceDetails, purchaseDetails);
                if (receipt.Receipt_No.Length < 3)
                    throw new ArgumentException("Invalid receipt number.");

                ValidateExcessStockNumber(receipt.Receipt_No, sourceDetails);
                var rejectedStockNo = "RG" + receipt.Receipt_No.Substring(2);
                var excessStockNo = ExcessStockNumber(receipt.Receipt_No);
                var stockRows = await _dbContext.StockDetails.FromSqlRaw("SELECT * FROM dbo.StockDetail WITH (UPDLOCK, HOLDLOCK)")
                    .Where(row => (row.StockNo == receipt.Receipt_No || row.StockNo == rejectedStockNo || row.StockNo == excessStockNo)
                        && row.Company_Id == receipt.Company_Id
                        && row.SupplierId == receipt.Supplier_Id)
                    .ToListAsync();
                var itemIds = purchaseDetails.Values.Select(row => row.Item_Id).Distinct().ToList();
                var itemsById = await _dbContext.Item
                    .Where(item => itemIds.Contains(item.Item_Id))
                    .ToDictionaryAsync(item => item.Item_Id);
                if (itemsById.Count != itemIds.Count)
                    throw new ArgumentException("One or more purchase items were not found.");

                var now = DateTime.UtcNow;
                receipt.Receipt_Date = source.Receipt_Date == default ? receipt.Receipt_Date : source.Receipt_Date;
                receipt.Dc_No = source.Dc_No;
                receipt.Dc_Date = source.Dc_Date;
                receipt.Supplier_Invoice_No = source.Supplier_Invoice_No;
                receipt.Supplier_Invoice_Date = source.Supplier_Invoice_Date;
                receipt.Remarks = source.Remarks;
                receipt.UpdatedBy = source.UpdatedBy ?? source.CreatedBy;
                receipt.UpdatedAt = now;
                await PurchaseReceiptBalance.Update(_dbContext, purchaseDetails.Values.ToList());
                var netReceivedQuantities = await PurchaseReceiptBalance.GetNetReceivedQuantities(
                    _dbContext,
                    purchaseDetailIds);

                foreach (var sourceDetail in sourceDetails)
                {
                    var existing = existingDetails.FirstOrDefault(row =>
                        row.Purchase_Detail_Id == sourceDetail.Purchase_Detail_Id)
                        ?? throw new ArgumentException("Receipt items cannot be added or removed when updating.");
                    var purchaseDetail = purchaseDetails[existing.Purchase_Detail_Id];

                    var oldQty = existing.Received_Qty;
                    var newQty = sourceDetail.Received_Qty;
                    var delta = newQty - oldQty;

                    if (delta != 0)
                    {
                        if (netReceivedQuantities.GetValueOrDefault(purchaseDetail.Purchase_Detail_Id) + delta
                            > purchaseDetail.Quantity)
                        {
                            throw new ArgumentException(
                                "Received quantity cannot exceed the ordered quantity.");
                        }

                        purchaseDetail.UpdatedBy = receipt.UpdatedBy;
                        purchaseDetail.UpdatedAt = now;
                    }

                    existing.Received_Qty = newQty;
                    existing.Accepted_Qty = sourceDetail.Accepted_Qty;
                    existing.Rejected_Qty = sourceDetail.Rejected_Qty;
                    existing.Shortage_Qty = sourceDetail.Shortage_Qty;
                    existing.Excess_Qty = sourceDetail.Excess_Qty ?? 0;
                    existing.Rate = sourceDetail.Rate;
                    existing.Remarks = sourceDetail.Remarks;
                    existing.UpdatedBy = receipt.UpdatedBy;
                    existing.UpdatedAt = now;
                }

                var stockTargets = sourceDetails
                    .SelectMany(sourceDetail =>
                    {
                        var purchaseDetail = purchaseDetails[sourceDetail.Purchase_Detail_Id];
                        var item = itemsById[purchaseDetail.Item_Id];
                        var uomId = purchaseDetail.UOM_Id ?? item.Uom_Id;
                        var remarks = sourceDetail.Remarks ?? receipt.Remarks;
                        return new[]
                        {
                            new
                            {
                                StockNo = receipt.Receipt_No,
                                ItemId = (Guid?)purchaseDetail.Item_Id,
                                purchaseDetail.Color_Id,
                                purchaseDetail.Size_Id,
                                Rate = sourceDetail.Rate,
                                Uom_Id = uomId,
                                Qty = sourceDetail.Accepted_Qty,
                                ItemCode = item.Item_Code,
                                Remarks = remarks,
                            },
                            new
                            {
                                StockNo = rejectedStockNo,
                                ItemId = (Guid?)purchaseDetail.Item_Id,
                                purchaseDetail.Color_Id,
                                purchaseDetail.Size_Id,
                                Rate = sourceDetail.Rate,
                                Uom_Id = uomId,
                                Qty = sourceDetail.Rejected_Qty,
                                ItemCode = item.Item_Code,
                                Remarks = remarks,
                            },
                            new
                            {
                                StockNo = excessStockNo,
                                ItemId = (Guid?)purchaseDetail.Item_Id,
                                purchaseDetail.Color_Id,
                                purchaseDetail.Size_Id,
                                Rate = sourceDetail.Rate,
                                Uom_Id = uomId,
                                Qty = sourceDetail.Excess_Qty ?? 0,
                                ItemCode = item.Item_Code,
                                Remarks = remarks,
                            },
                        };
                    })
                    .Where(target => target.Qty > 0)
                    .GroupBy(target => (
                        target.StockNo,
                        target.ItemId,
                        target.Color_Id,
                        target.Size_Id,
                        target.Rate,
                        target.Uom_Id))
                    .ToDictionary(
                        group => group.Key,
                        group => (
                            Quantity: group.Sum(target => target.Qty),
                            ItemCode: group.First().ItemCode,
                            Remarks: group.First().Remarks));

                var stockKeys = stockRows
                    .Select(stock => (
                        StockNo: stock.StockNo,
                        ItemId: stock.ItemId,
                        Color_Id: stock.ColorId,
                        Size_Id: stock.SizeId,
                        Rate: stock.Rate ?? 0m,
                        Uom_Id: stock.Uom_Id))
                    .Concat(stockTargets.Keys)
                    .Distinct()
                    .ToList();

                foreach (var key in stockKeys)
                {
                    stockTargets.TryGetValue(key, out var target);
                    var targetQty = target.Quantity;
                    var matchingRows = stockRows.Where(stock =>
                            stock.StockNo == key.StockNo
                            && stock.ItemId == key.ItemId
                            && stock.ColorId == key.Color_Id
                            && stock.SizeId == key.Size_Id
                            && (stock.Rate ?? 0) == key.Rate
                            && stock.Uom_Id == key.Uom_Id)
                        .ToList();
                    var activeRows = matchingRows
                        .Where(stock => stock.IsActive && !stock.IsDeleted)
                        .ToList();
                    var currentQty = activeRows.Sum(stock => stock.Qty);
                    var stockUsed = matchingRows.Any(stock =>
                        (stock.BalQty ?? stock.Qty) != stock.Qty
                        || (stock.AllotedQty ?? 0) > 0);

                    if (targetQty == 0)
                    {
                        if (stockUsed)
                            throw new ArgumentException("Stock from this receipt has already been used; its accepted, rejected or excess stock cannot be removed.");
                        if (matchingRows.Count > 0)
                            _dbContext.StockDetails.RemoveRange(matchingRows);
                        continue;
                    }

                    if (currentQty != targetQty && stockUsed)
                        throw new ArgumentException("Stock from this receipt has already been used; its accepted, rejected or excess quantity cannot be changed.");

                    if (currentQty == targetQty)
                    {
                        if (!stockUsed)
                        {
                            foreach (var stock in activeRows)
                            {
                                stock.StockDate = receipt.Receipt_Date;
                                stock.Remarks = target.Remarks ?? receipt.Remarks;
                                stock.UpdatedBy = receipt.UpdatedBy;
                                stock.UpdatedAt = now;
                            }
                            var inactiveRows = matchingRows.Except(activeRows).ToList();
                            if (inactiveRows.Count > 0)
                                _dbContext.StockDetails.RemoveRange(inactiveRows);
                        }
                        continue;
                    }

                    var stockToKeep = activeRows.FirstOrDefault() ?? matchingRows.FirstOrDefault();
                    if (stockToKeep == null)
                    {
                        stockToKeep = new StockDetailDTO
                        {
                            Stock_Id = Guid.NewGuid(),
                            CreatedBy = receipt.UpdatedBy,
                            CreatedAt = now,
                        };
                        _dbContext.StockDetails.Add(stockToKeep);
                    }
                    else
                    {
                        var duplicates = matchingRows
                            .Where(stock => stock.Stock_Id != stockToKeep.Stock_Id)
                            .ToList();
                        if (duplicates.Count > 0)
                            _dbContext.StockDetails.RemoveRange(duplicates);
                    }

                    stockToKeep.StockNo = key.StockNo;
                    stockToKeep.ItemId = key.ItemId;
                    stockToKeep.ColorId = key.Color_Id;
                    stockToKeep.SizeId = key.Size_Id;
                    stockToKeep.Qty = targetQty;
                    stockToKeep.Rate = key.Rate;
                    stockToKeep.BalQty = targetQty;
                    stockToKeep.StockDate = receipt.Receipt_Date;
                    stockToKeep.Company_Id = receipt.Company_Id;
                    stockToKeep.Uom_Id = key.Uom_Id;
                    stockToKeep.SupplierId = receipt.Supplier_Id;
                    stockToKeep.Remarks = target.Remarks ?? receipt.Remarks;
                    stockToKeep.MarkupRate = 0;
                    stockToKeep.ItemCode = target.ItemCode;
                    stockToKeep.IsActive = true;
                    stockToKeep.IsDeleted = false;
                    stockToKeep.UpdatedBy = receipt.UpdatedBy;
                    stockToKeep.UpdatedAt = now;
                }

                await _dbContext.SaveChangesAsync();
                await PurchaseReceiptBalance.Update(_dbContext, purchaseDetails.Values.ToList());
                await transaction.CommitAsync();

                return (await GetReceipt(receipt.PurchaseReceipt_Id))!;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        private Task<bool> HasPurchaseInvoices(Guid receiptId) =>
            (from detail in _dbContext.PurchaseInvoiceDetails
             join master in _dbContext.PurchaseInvoiceMaster on detail.PurchaseInvoice_Id equals master.PurchaseInvoice_Id
             join receipt in _dbContext.PurchaseReceiptDetails on detail.PurchaseReceipt_Detail_Id equals (Guid?)receipt.PurchaseReceipt_Detail_Id
             where receipt.PurchaseReceipt_Id == receiptId && detail.DeletedAt == null && master.DeletedDate == null
             select detail.Id).AnyAsync();

        private static void ValidateSupplierDc(PurchaseReceiptMasterDTO source)
        {
            if (string.IsNullOrWhiteSpace(source.Dc_No) || !source.Dc_Date.HasValue)
                throw new ArgumentException("Supplier DC number and DC date are required.");
        }

        private static void ValidateReceiptQuantities(IReadOnlyCollection<PurchaseReceiptDetailDTO> details)
        {
            if (details.Any(detail =>
                detail.Received_Qty < 0
                || detail.Accepted_Qty < 0
                || detail.Rejected_Qty < 0
                || detail.Shortage_Qty < 0
                || (detail.Excess_Qty ?? 0) < 0
                || decimal.Round(detail.Excess_Qty ?? 0, 2) != (detail.Excess_Qty ?? 0)
                || detail.Rate < 0
                || detail.Accepted_Qty + detail.Rejected_Qty + detail.Shortage_Qty != detail.Received_Qty))
            {
                throw new ArgumentException(
                    "Received quantity must equal accepted plus rejected plus shortage. Quantities and rates must be non-negative; excess allows at most two decimal places.");
            }
        }

        private async Task ValidateExcessLimits(
            IEnumerable<PurchaseReceiptDetailDTO> details,
            IReadOnlyDictionary<Guid, PurchaseDetailDTO> purchaseDetails)
        {
            var settings = await GetExcessSettings();
            foreach (var detail in details)
            {
                var excess = detail.Excess_Qty ?? 0;
                if (settings == null)
                {
                    if (excess > 0)
                        throw new ArgumentException("Configure purchase receipt excess in general settings before entering excess quantities.");
                    continue;
                }

                var maximum = MaxExcessQuantity(purchaseDetails[detail.Purchase_Detail_Id].Quantity, settings);
                if (excess > maximum)
                    throw new ArgumentException($"Excess quantity for purchase item {detail.Purchase_Detail_Id} cannot exceed {maximum:0.##} per receipt.");
            }
        }

        private async Task<GeneralSettingsDTO?> GetExcessSettings()
        {
            var settings = await _dbContext.GeneralSettings.AsNoTracking().OrderBy(row => row.Id).FirstOrDefaultAsync();
            if (settings == null) return null;
            if (settings.PurchaseReceiptExcessPerQty < 0 || settings.PurchaseReceiptExcessQty < 0
                || (settings.PurchaseReceiptExcessPerQty > 0 && settings.PurchaseReceiptExcessQty > 0))
                throw new ArgumentException("Set either a valid purchase receipt excess percentage or quantity in general settings.");
            return settings;
        }

        private static decimal MaxExcessQuantity(decimal orderedQty, GeneralSettingsDTO settings)
        {
            var maximum = settings.PurchaseReceiptExcessPerQty > 0
                ? orderedQty * settings.PurchaseReceiptExcessPerQty / 100m
                : settings.PurchaseReceiptExcessQty;
            return decimal.Floor(maximum * 100m) / 100m;
        }

        private static string ExcessStockNumber(string receiptNo) => "GRE" + receiptNo.Substring(2);

        private static void ValidateExcessStockNumber(string receiptNo, IEnumerable<PurchaseReceiptDetailDTO> details)
        {
            if (details.Any(detail => detail.Excess_Qty > 0)
                && (!receiptNo.StartsWith("GR-", StringComparison.OrdinalIgnoreCase) || receiptNo.Length + 1 > 15))
                throw new ArgumentException("Excess stock requires a GR- receipt number that fits within the 15-character GRE stock number limit.");
        }

    }
}
