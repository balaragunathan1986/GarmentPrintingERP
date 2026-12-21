using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Domain.Model.Purchase;
using Erp.Repository.Data;
using Erp.Repository.Interfaces.Purchase;
using Microsoft.EntityFrameworkCore;

namespace Erp.Repository.Implementation.Purchase
{
    public class PurchaseRepository : IPurchaseRepository
    {
        private readonly AppDBContext _dbContext;

        public PurchaseRepository(AppDBContext dbContext)
        {
            _dbContext = dbContext;
        }

        public Task<string> GenerateNumber() => DocumentNumberGenerator.Generate(_dbContext, nameof(Utility.Costants.Purchase),
            _dbContext.PurchaseMaster.Select(x => x.Purchase_No));

        public async Task<bool?> RecordPrintAttempt(Guid purchaseId)
        {
            var approved = _dbContext.PurchaseMaster.Where(purchase =>
                purchase.Purchase_Id == purchaseId && purchase.DeletedAt == null && purchase.IsApproved);
            var first = await approved.Where(purchase => purchase.PrintAttempts == 0)
                .ExecuteUpdateAsync(setters => setters.SetProperty(purchase => purchase.PrintAttempts, 1));
            if (first > 0) return true;

            var duplicate = await approved.Where(purchase => purchase.PrintAttempts > 0)
                .ExecuteUpdateAsync(setters => setters.SetProperty(purchase => purchase.PrintAttempts, purchase => purchase.PrintAttempts + 1));
            return duplicate > 0 ? false : null;
        }

        public async Task<List<PurchaseMasterListDTO>> GetPurchases(
            string? searchText,
            DateTime? fromDate,
            DateTime? toDate)
        {
            var query =
                from purchase in _dbContext.PurchaseMaster.AsNoTracking()
                join supplier in _dbContext.Supplier.AsNoTracking()
                    on purchase.Supplier_Id equals supplier.Supplier_Id
                join company in _dbContext.Company.AsNoTracking()
                    on purchase.Company_Id equals company.Company_Id
                where purchase.DeletedAt == null
                    && (string.IsNullOrWhiteSpace(searchText)
                        || purchase.Purchase_No.Contains(searchText)
                        || (supplier.Supplier_Name ?? string.Empty).Contains(searchText)
                        || (company.Company_Name ?? string.Empty).Contains(searchText))
                    && (!fromDate.HasValue
                        || (purchase.Purchase_Date.HasValue && purchase.Purchase_Date.Value >= fromDate.Value))
                    && (!toDate.HasValue
                        || (purchase.Purchase_Date.HasValue
                            && purchase.Purchase_Date.Value < toDate.Value.Date.AddDays(1)))
                orderby purchase.Id descending
                select new PurchaseMasterListDTO
                {
                    Id = purchase.Id,
                    Purchase_Id = purchase.Purchase_Id,
                    Purchase_No = purchase.Purchase_No,
                    Purchase_Date = purchase.Purchase_Date,
                    Company_Id = purchase.Company_Id,
                    Company_Name = company.Company_Name,
                    Supplier_Id = purchase.Supplier_Id,
                    Supplier_Name = supplier.Supplier_Name,
                    Sub_Total = purchase.Sub_Total,
                    Discount_Amount = purchase.Discount_Amount,
                    Tax_Amount = purchase.Tax_Amount,
                    Other_Charges = purchase.Other_Charges,
                    Net_Amount = purchase.Net_Amount,
                    IsApproved = purchase.IsApproved,
                    IsClosed = purchase.IsClosed,
                    IsCancelled = purchase.IsCancelled,
                    EmailStatus = _dbContext.EmailLogs.AsNoTracking()
                        .Where(log => log.Company_Id == company.Id
                            && log.Document_Type == "Purchase Order"
                            && log.Document_Id == purchase.Purchase_Id)
                        .OrderByDescending(log => log.CreatedAt)
                        .ThenByDescending(log => log.Id)
                        .Select(log => log.Email_Status)
                        .FirstOrDefault()
                };

            return await query.ToListAsync();
        }

        public async Task<PurchaseViewModel?> GetPurchase(Guid purchaseId)
        {
            var master = await (
                from purchase in _dbContext.PurchaseMaster.AsNoTracking()
                join supplier in _dbContext.Supplier.AsNoTracking()
                    on purchase.Supplier_Id equals supplier.Supplier_Id
                join company in _dbContext.Company.AsNoTracking()
                    on purchase.Company_Id equals company.Company_Id
                where purchase.Purchase_Id == purchaseId && purchase.DeletedAt == null
                select new PurchaseMasterDTO
                {
                    Id = purchase.Id,
                    Purchase_Id = purchase.Purchase_Id,
                    Purchase_No = purchase.Purchase_No,
                    Purchase_Date = purchase.Purchase_Date,
                    Company_Id = purchase.Company_Id,
                    Supplier_Id = purchase.Supplier_Id,
                    Reference_No = purchase.Reference_No,
                    PaymentTerms_Id = purchase.PaymentTerms_Id,
                    Sub_Total = purchase.Sub_Total,
                    Discount_Amount = purchase.Discount_Amount,
                    Tax_Percent = purchase.Tax_Percent,
                    Tax_Amount = purchase.Tax_Amount,
                    Other_Charges = purchase.Other_Charges,
                    Net_Amount = purchase.Net_Amount,
                    Remarks = purchase.Remarks,
                    PurchaseOrderTermsConditions = purchase.PurchaseOrderTermsConditions,
                    IsApproved = purchase.IsApproved,
                    ApprovedBy = purchase.ApprovedBy,
                    ApprovedAt = purchase.ApprovedAt,
                    IsClosed = purchase.IsClosed,
                    IsCancelled = purchase.IsCancelled,
                    CreatedBy = purchase.CreatedBy,
                    CreatedAt = purchase.CreatedAt,
                    UpdatedBy = purchase.UpdatedBy,
                    UpdatedAt = purchase.UpdatedAt,
                    DeletedBy = purchase.DeletedBy,
                    DeletedAt = purchase.DeletedAt,
                    Supplier_Name = supplier.Supplier_Name,
                    Company_Name = company.Company_Name
                }).FirstOrDefaultAsync();

            if (master == null)
            {
                return null;
            }

            var details = await (
                from detail in _dbContext.PurchaseDetails.AsNoTracking()
                join item in _dbContext.Item.AsNoTracking()
                    on detail.Item_Id equals item.Item_Id
                join uomItem in _dbContext.Uom.AsNoTracking()
                    on detail.UOM_Id equals (Guid?)uomItem.Uom_Id into uoms
                from uom in uoms.DefaultIfEmpty()
                join sizeItem in _dbContext.Size.AsNoTracking()
                    on detail.Size_Id equals (Guid?)sizeItem.Size_Id into sizes
                from size in sizes.DefaultIfEmpty()
                join colorItem in _dbContext.Color.AsNoTracking()
                    on detail.Color_Id equals (Guid?)colorItem.Color_Id into colors
                from color in colors.DefaultIfEmpty()
                where detail.Purchase_Id == purchaseId && detail.DeletedAt == null
                select new PurchaseDetailDTO
                {
                    Id = detail.Id,
                    Purchase_Detail_Id = detail.Purchase_Detail_Id,
                    Purchase_Id = detail.Purchase_Id,
                    Item_Id = detail.Item_Id,
                    UOM_Id = detail.UOM_Id,
                    Size_Id = detail.Size_Id,
                    Color_Id = detail.Color_Id,
                    Quantity = detail.Quantity,
                    Received_Qty = detail.Received_Qty,
                    Rate = detail.Rate,
                    AppRate = detail.AppRate,
                    Discount_Amount = detail.Discount_Amount,
                    Tax_Percent = detail.Tax_Percent,
                    Tax_Amount = detail.Tax_Amount,
                    Amount = detail.Amount,
                    Required_Date = detail.Required_Date,
                    Item_Remarks = detail.Item_Remarks,
                    CreatedBy = detail.CreatedBy,
                    CreatedAt = detail.CreatedAt,
                    UpdatedBy = detail.UpdatedBy,
                    UpdatedAt = detail.UpdatedAt,
                    DeletedBy = detail.DeletedBy,
                    DeletedAt = detail.DeletedAt,
                    Item_Name = item.Item_Name,
                    UOM_Name = uom == null ? null : uom.Uom,
                    Size_Name = size == null ? null : size.Size_Name,
                    Color_Name = color == null ? null : color.Color_Name
                }).ToListAsync();

            var charges = await (
                from purchaseCharge in _dbContext.PurchaseCharges.AsNoTracking()
                join charge in _dbContext.Charge.AsNoTracking()
                    on purchaseCharge.Charge_Id equals charge.Charge_Id
                where purchaseCharge.Purchase_Id == purchaseId && purchaseCharge.DeletedAt == null
                select new PurchaseChargeDTO
                {
                    Id = purchaseCharge.Id,
                    Purchase_Charge_Id = purchaseCharge.Purchase_Charge_Id,
                    Purchase_Id = purchaseCharge.Purchase_Id,
                    Charge_Id = purchaseCharge.Charge_Id,
                    AddLessType = purchaseCharge.AddLessType,
                    Percentage = purchaseCharge.Percentage,
                    Amount = purchaseCharge.Amount,
                    Remarks = purchaseCharge.Remarks,
                    CreatedBy = purchaseCharge.CreatedBy,
                    CreatedAt = purchaseCharge.CreatedAt,
                    UpdatedBy = purchaseCharge.UpdatedBy,
                    UpdatedAt = purchaseCharge.UpdatedAt,
                    DeletedBy = purchaseCharge.DeletedBy,
                    DeletedAt = purchaseCharge.DeletedAt,
                    Charge_Name = charge.ChargeName
                }).ToListAsync();

            return new PurchaseViewModel
            {
                Purchase_Master = master,
                Purchase_Details = details,
                Purchase_Charges = charges
            };
        }

        public async Task<PurchaseViewModel> Save(PurchaseViewModel model)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync();
            try
            {
                var now = DateTime.UtcNow;
                var source = model.Purchase_Master!;
                var purchase = new PurchaseMasterDTO
                {
                    Purchase_Id = Guid.NewGuid(),
                    Purchase_No = source.Purchase_No,
                    Purchase_Date = source.Purchase_Date ?? now,
                    Company_Id = source.Company_Id,
                    Supplier_Id = source.Supplier_Id,
                    Reference_No = source.Reference_No,
                    PaymentTerms_Id = source.PaymentTerms_Id,
                    Sub_Total = source.Sub_Total,
                    Discount_Amount = source.Discount_Amount,
                    Tax_Percent = source.Tax_Percent,
                    Tax_Amount = source.Tax_Amount,
                    Other_Charges = source.Other_Charges,
                    Net_Amount = source.Net_Amount,
                    Remarks = source.Remarks,
                    PurchaseOrderTermsConditions = source.PurchaseOrderTermsConditions,
                    IsApproved = source.IsApproved,
                    ApprovedBy = source.ApprovedBy,
                    ApprovedAt = source.ApprovedAt,
                    IsClosed = source.IsClosed,
                    IsCancelled = source.IsCancelled,
                    CreatedBy = source.CreatedBy,
                    CreatedAt = now
                };

                _dbContext.PurchaseMaster.Add(purchase);
                await _dbContext.SaveChangesAsync();

                await AddDetails(purchase.Purchase_Id, model.Purchase_Details, purchase.CreatedBy, now);
                await AddCharges(purchase.Purchase_Id, model.Purchase_Charges, purchase.CreatedBy, now);
                await _dbContext.SaveChangesAsync();
                await transaction.CommitAsync();

                return (await GetPurchase(purchase.Purchase_Id))!;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }


        public async Task<PurchaseViewModel> Update(PurchaseViewModel model)
        {
            await using var transaction =
                await _dbContext.Database.BeginTransactionAsync();

            try
            {
                var source = model.Purchase_Master!;

                var purchase = await _dbContext.PurchaseMaster
                    .FirstOrDefaultAsync(item =>
                        item.Purchase_Id == source.Purchase_Id &&
                        item.DeletedAt == null);

                if (purchase == null)
                {
                    throw new KeyNotFoundException(
                        "Purchase record not found.");
                }

                var now = DateTime.UtcNow;

                // ==========================================
                // UPDATE PURCHASE MASTER
                // ==========================================

                purchase.Purchase_No = source.Purchase_No;
                purchase.Purchase_Date =
                    source.Purchase_Date ?? purchase.Purchase_Date ?? now;

                purchase.Company_Id = source.Company_Id;
                purchase.Supplier_Id = source.Supplier_Id;
                purchase.Reference_No = source.Reference_No;
                purchase.PaymentTerms_Id = source.PaymentTerms_Id;

                purchase.Sub_Total = source.Sub_Total;
                purchase.Discount_Amount = source.Discount_Amount;
                purchase.Tax_Percent = source.Tax_Percent;
                purchase.Tax_Amount = source.Tax_Amount;
                purchase.Other_Charges = source.Other_Charges;
                purchase.Net_Amount = source.Net_Amount;

                purchase.Remarks = source.Remarks;
                purchase.PurchaseOrderTermsConditions = source.PurchaseOrderTermsConditions;

                var revertingApproval = purchase.IsApproved && !source.IsApproved;
                purchase.IsApproved = source.IsApproved;
                purchase.ApprovedBy = source.ApprovedBy;
                purchase.ApprovedAt = source.ApprovedAt;

                purchase.IsClosed = source.IsClosed;
                purchase.IsCancelled = source.IsCancelled;

                purchase.UpdatedBy = source.UpdatedBy;
                purchase.UpdatedAt = now;

                // ==========================================
                // GET EXISTING PURCHASE DETAILS
                // ==========================================

                var existingDetails = await _dbContext.PurchaseDetails
                    .FromSqlRaw("SELECT * FROM dbo.Purchase_Detail WITH (UPDLOCK, HOLDLOCK)")
                    .Where(detail =>
                        detail.Purchase_Id == purchase.Purchase_Id &&
                        detail.DeletedAt == null)
                    .ToListAsync();

                // ==========================================
                // GET EXISTING PURCHASE CHARGES
                // ==========================================

                var existingCharges = await _dbContext.PurchaseCharges
                    .Where(charge =>
                        charge.Purchase_Id == purchase.Purchase_Id &&
                        charge.DeletedAt == null)
                    .ToListAsync();

                var auditUser = source.UpdatedBy ?? purchase.CreatedBy;

                // ==========================================
                // UPDATE / INSERT / DELETE PURCHASE DETAILS
                // ==========================================

                UpdateDetails(
                    purchase.Purchase_Id,
                    existingDetails,
                    model.Purchase_Details ?? Enumerable.Empty<PurchaseDetailDTO>(),
                    auditUser,
                    now,
                    revertingApproval);

                // ==========================================
                // UPDATE / INSERT / DELETE PURCHASE CHARGES
                // ==========================================

                UpdateCharges(
                    purchase.Purchase_Id,
                    existingCharges,
                    model.Purchase_Charges ?? Enumerable.Empty<PurchaseChargeDTO>(),
                    auditUser,
                    now);

                // ==========================================
                // SAVE CHANGES
                // ==========================================

                await _dbContext.SaveChangesAsync();
                await PurchaseReceiptBalance.Update(_dbContext, existingDetails.Where(x => _dbContext.Entry(x).State != EntityState.Detached).ToList());

                await transaction.CommitAsync();

                return (await GetPurchase(purchase.Purchase_Id))!;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }


        public async Task<bool> Delete(Guid purchaseId, string? deletedBy)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync();
            try
            {
                var purchase = await _dbContext.PurchaseMaster.FirstOrDefaultAsync(item =>
                    item.Purchase_Id == purchaseId && item.DeletedAt == null);
                if (purchase == null)
                {
                    await transaction.CommitAsync();
                    return false;
                }

                var now = DateTime.UtcNow;
                purchase.DeletedBy = deletedBy;
                purchase.DeletedAt = now;


                var detailscharge = await _dbContext.PurchaseCharges
                                    .Where(x =>
                                        x.Purchase_Id == purchase.Purchase_Id)
                                    .ToListAsync();

                if (detailscharge.Any())
                {
                    _dbContext.PurchaseCharges.RemoveRange(detailscharge);
                }

                var grndetails = await _dbContext.PurchaseDetails
                        .Where(x =>
                            x.Purchase_Id == purchase.Purchase_Id)
                        .ToListAsync();

                if (grndetails.Any())
                {
                    _dbContext.PurchaseDetails.RemoveRange(grndetails);
                }

                // ============================
                // Delete Outward Master
                // ============================

                _dbContext.PurchaseMaster.Remove(purchase);

                await _dbContext.SaveChangesAsync();
                await transaction.CommitAsync();
                return true;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }



        private void UpdateDetails(
            Guid purchaseId,
            IReadOnlyCollection<PurchaseDetailDTO> existingDetails,
            IEnumerable<PurchaseDetailDTO> details,
            string? updatedBy,
            DateTime now,
            bool revertingApproval)
        {
            var existingById = existingDetails.ToDictionary(
                detail => detail.Purchase_Detail_Id);

            var existingByRowId = existingDetails.ToDictionary(
                detail => detail.Id);

            var submittedIds = new HashSet<Guid>();

            foreach (var source in details)
            {
                PurchaseDetailDTO detail;

                // ==========================================
                // EXISTING PURCHASE ITEM
                // ==========================================
                if (source.Id > 0)
                {
                    // Find existing record using database ID
                    if (!existingByRowId.TryGetValue(
                        source.Id, out var existingRow))
                    {
                        throw new KeyNotFoundException(
                            $"Purchase detail record not found. Row ID: {source.Id}");
                    }

                    var detailId = existingRow.Purchase_Detail_Id;

                    // Validate duplicate submission
                    if (!submittedIds.Add(detailId))
                    {
                        throw new InvalidOperationException(
                            "Purchase detail was submitted more than once.");
                    }

                    // Find existing record using GUID
                    if (!existingById.TryGetValue(detailId, out detail!))
                    {
                        throw new KeyNotFoundException(
                            $"Purchase detail record not found. Detail ID: {detailId}");
                    }

                    // Preserve original database identifiers
                    detail.UpdatedBy = updatedBy;
                    detail.UpdatedAt = now;
                }
                else
                {
                    // ==========================================
                    // NEW PURCHASE ITEM
                    // ==========================================

                    detail = new PurchaseDetailDTO
                    {
                        Purchase_Detail_Id = Guid.NewGuid(),
                        Purchase_Id = purchaseId,
                        CreatedBy = updatedBy,
                        CreatedAt = now
                    };

                    _dbContext.PurchaseDetails.Add(detail);
                }

                // ==========================================
                // COMMON FIELD ASSIGNMENTS
                // ==========================================

                detail.Purchase_Id = purchaseId;
                detail.Item_Id = source.Item_Id;
                detail.UOM_Id = source.UOM_Id;
                detail.Size_Id = source.Size_Id;
                detail.Color_Id = source.Color_Id;
                detail.Quantity = source.Quantity;
                detail.Rate = source.Rate;
                detail.AppRate = revertingApproval ? 0m : source.AppRate;
                detail.Discount_Amount = source.Discount_Amount;
                detail.Tax_Percent = source.Tax_Percent;
                detail.Tax_Amount = source.Tax_Amount;
                detail.Amount = source.Amount;
                detail.Required_Date = source.Required_Date;
                detail.Item_Remarks = source.Item_Remarks;
            }

            // ==========================================
            // SOFT DELETE REMOVED PURCHASE ITEMS
            // ==========================================

            var removedDetails = existingDetails
                               .Where(detail => !submittedIds.Contains(detail.Purchase_Detail_Id))
                               .ToList();

            if (removedDetails.Any())
            {
                _dbContext.PurchaseDetails.RemoveRange(removedDetails);
            }
        }


        private void UpdateCharges(
            Guid purchaseId,
            IReadOnlyCollection<PurchaseChargeDTO> existingCharges,
            IEnumerable<PurchaseChargeDTO> charges,
            string? updatedBy,
            DateTime now)
        {
            var existingById = existingCharges.ToDictionary(
                charge => charge.Purchase_Charge_Id);

            var existingByRowId = existingCharges.ToDictionary(
                charge => charge.Id);

            var submittedIds = new HashSet<Guid>();

            foreach (var source in charges)
            {
                PurchaseChargeDTO charge;

                // ==========================================
                // EXISTING PURCHASE CHARGE
                // ==========================================
                if (source.Id > 0)
                {
                    // Find existing charge using database ID
                    if (!existingByRowId.TryGetValue(
                        source.Id, out var existingRow))
                    {
                        throw new KeyNotFoundException(
                            $"Purchase charge record not found. Row ID: {source.Id}");
                    }

                    var chargeId = existingRow.Purchase_Charge_Id;

                    // Validate duplicate submission
                    if (!submittedIds.Add(chargeId))
                    {
                        throw new InvalidOperationException(
                            "Purchase charge was submitted more than once.");
                    }

                    // Find existing charge using GUID
                    if (!existingById.TryGetValue(chargeId, out charge!))
                    {
                        throw new KeyNotFoundException(
                            $"Purchase charge record not found. Charge ID: {chargeId}");
                    }

                    // Update audit fields
                    charge.UpdatedBy = updatedBy;
                    charge.UpdatedAt = now;
                }
                else
                {
                    // ==========================================
                    // NEW PURCHASE CHARGE
                    // ==========================================

                    charge = new PurchaseChargeDTO
                    {
                        Purchase_Charge_Id = Guid.NewGuid(),
                        Purchase_Id = purchaseId,
                        CreatedBy = updatedBy,
                        CreatedAt = now
                    };

                    _dbContext.PurchaseCharges.Add(charge);
                }

                // ==========================================
                // COMMON FIELD ASSIGNMENTS
                // ==========================================

                charge.Purchase_Id = purchaseId;
                charge.Charge_Id = source.Charge_Id;
                charge.AddLessType = source.AddLessType;
                charge.Percentage = source.Percentage;
                charge.Amount = source.Amount;
                charge.Remarks = source.Remarks;
            }

            // ==========================================
            // SOFT DELETE REMOVED PURCHASE CHARGES
            // ==========================================

            var removedCharges = existingCharges
                               .Where(charge => !submittedIds.Contains(charge.Purchase_Charge_Id))
                               .ToList();

            if (removedCharges.Any())
            {
                _dbContext.PurchaseCharges.RemoveRange(removedCharges);
            }
        }


        private async Task AddDetails(
            Guid purchaseId,
            IEnumerable<PurchaseDetailDTO> details,
            string? createdBy,
            DateTime now)
        {
            foreach (var detail in details)
            {
                detail.Id = 0;
                detail.Purchase_Detail_Id = Guid.NewGuid();
                detail.Purchase_Id = purchaseId;
                detail.CreatedBy = createdBy;
                detail.CreatedAt = now;
                detail.UpdatedBy = null;
                detail.UpdatedAt = null;
                detail.DeletedBy = null;
                detail.DeletedAt = null;
            }

            await _dbContext.PurchaseDetails.AddRangeAsync(details);
        }

        private async Task AddCharges(
            Guid purchaseId,
            IEnumerable<PurchaseChargeDTO> charges,
            string? createdBy,
            DateTime now)
        {
            foreach (var charge in charges)
            {
                charge.Id = 0;
                charge.Purchase_Charge_Id = Guid.NewGuid();
                charge.Purchase_Id = purchaseId;
                charge.CreatedBy = createdBy;
                charge.CreatedAt = now;
                charge.UpdatedBy = null;
                charge.UpdatedAt = null;
                charge.DeletedBy = null;
                charge.DeletedAt = null;
            }

            await _dbContext.PurchaseCharges.AddRangeAsync(charges);
        }
    }
}
