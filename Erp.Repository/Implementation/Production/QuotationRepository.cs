using Erp.Domain.DTO.ProductionAndLogistics;
using Erp.Domain.Model.Production;
using Erp.Repository.Data;
using Erp.Repository.Interfaces.Production;
using Microsoft.EntityFrameworkCore;

namespace Erp.Repository.Implementation.Production
{
    public class QuotationRepository : IQuotationRepository
    {
        private readonly AppDBContext _dbContext;

        public QuotationRepository(AppDBContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<string> GenerateNumber()
        {
            var lastQuotationNumber = await _dbContext.QuotationMaster
                .OrderByDescending(quotation => quotation.Quotation_Number)
                .Select(quotation => quotation.Quotation_Number)
                .FirstOrDefaultAsync();

            return Utility.CommonFunctions.GenerateDocumentNumber(
                Utility.Costants.Quotation,
                Utility.CommonFunctions.GetTransactionNumber(lastQuotationNumber));
        }

        public async Task<List<QuotationMasterDTO>> GetQuotations()
        {
            return await (
                from quotation in _dbContext.QuotationMaster.AsNoTracking()
                join company in _dbContext.Company.AsNoTracking() on quotation.Company_Id equals company.Id
                join supplier in _dbContext.Supplier.AsNoTracking() on quotation.Supplier_Id equals supplier.Id
                where quotation.DeletedAt == null
                orderby quotation.Id descending
                select new QuotationMasterDTO
                {
                    Id = quotation.Id,
                    Quotation_Id = quotation.Quotation_Id,
                    Quotation_Number = quotation.Quotation_Number,
                    Company_Id = quotation.Company_Id,
                    Supplier_Id = quotation.Supplier_Id,
                    Style_Id = quotation.Style_Id,
                    Quotation_Date = quotation.Quotation_Date,
                    PrintQuality = quotation.PrintQuality,
                    Grade = quotation.Grade,
                    NoofColours = quotation.NoofColours,
                    Commit = quotation.Commit,
                    Cancel = quotation.Cancel,
                    CreatedBy = quotation.CreatedBy,
                    CreatedAt = quotation.CreatedAt,
                    UpdatedBy = quotation.UpdatedBy,
                    UpdatedAt = quotation.UpdatedAt,
                    DeletedBy = quotation.DeletedBy,
                    DeletedAt = quotation.DeletedAt,
                    ApprovedBy = quotation.ApprovedBy,
                    ApprovedDate = quotation.ApprovedDate,
                    ApprovalStatus = quotation.ApprovalStatus,
                    Validity_Days = quotation.Validity_Days,
                    Valid_Until = quotation.Valid_Until,
                    Conversion_Status = quotation.Conversion_Status,
                    Converted_Invoice_Id = quotation.Converted_Invoice_Id,
                    Converted_Date = quotation.Converted_Date,
                    Remarks = quotation.Remarks,
                    QuotationImagePath = quotation.QuotationImagePath,
                    ProfitPercentage = quotation.ProfitPercentage,
                    Total = quotation.Total,
                    OverHeads = quotation.OverHeads,
                    PcsPerRate = quotation.PcsPerRate,
                    OverRate = quotation.OverRate,
                    FinalRatePerPcs = quotation.FinalRatePerPcs,
                    Company_Name = company.Company_Name,
                    Supplier_Name = supplier.Supplier_Name
                }).ToListAsync();
        }

        public async Task<QuotationMasterDTO> GetQuotation(Guid quotationId)
        {
            var quotation = await (
                from master in _dbContext.QuotationMaster.AsNoTracking()
                join company in _dbContext.Company.AsNoTracking() on master.Company_Id equals company.Id
                join supplier in _dbContext.Supplier.AsNoTracking() on master.Supplier_Id equals supplier.Id
                where master.Quotation_Id == quotationId && master.DeletedAt == null
                select new QuotationMasterDTO
                {
                    Id = master.Id,
                    Quotation_Id = master.Quotation_Id,
                    Quotation_Number = master.Quotation_Number,
                    Company_Id = master.Company_Id,
                    Supplier_Id = master.Supplier_Id,
                    Style_Id = master.Style_Id,
                    Quotation_Date = master.Quotation_Date,
                    PrintQuality = master.PrintQuality,
                    Grade = master.Grade,
                    NoofColours = master.NoofColours,
                    Commit = master.Commit,
                    Cancel = master.Cancel,
                    CreatedBy = master.CreatedBy,
                    CreatedAt = master.CreatedAt,
                    UpdatedBy = master.UpdatedBy,
                    UpdatedAt = master.UpdatedAt,
                    DeletedBy = master.DeletedBy,
                    DeletedAt = master.DeletedAt,
                    ApprovedBy = master.ApprovedBy,
                    ApprovedDate = master.ApprovedDate,
                    ApprovalStatus = master.ApprovalStatus,
                    Validity_Days = master.Validity_Days,
                    Valid_Until = master.Valid_Until,
                    Conversion_Status = master.Conversion_Status,
                    Converted_Invoice_Id = master.Converted_Invoice_Id,
                    Converted_Date = master.Converted_Date,
                    Remarks = master.Remarks,
                    QuotationImagePath = master.QuotationImagePath,
                    ProfitPercentage = master.ProfitPercentage,
                    Total = master.Total,
                    OverHeads = master.OverHeads,
                    PcsPerRate = master.PcsPerRate,
                    OverRate = master.OverRate,
                    FinalRatePerPcs = master.FinalRatePerPcs,
                    Company_Name = company.Company_Name,
                    Supplier_Name = supplier.Supplier_Name
                }).FirstOrDefaultAsync();

            if (quotation == null)
            {
                return new QuotationMasterDTO();
            }

            quotation.Details = await (
                from detail in _dbContext.QuotationDetails.AsNoTracking()
                join item in _dbContext.Item.AsNoTracking() on detail.ItemID equals item.Item_Id
                join color in _dbContext.Color.AsNoTracking() on detail.ColorID equals color.Color_Id
                join size in _dbContext.Size.AsNoTracking() on detail.SizeID equals size.Size_Id
                where detail.Quotation_Id == quotationId && detail.DeletedAt == null
                select new QuotationDetailDTO
                {
                    Id = detail.Id,
                    Quotation_Details_Id = detail.Quotation_Details_Id,
                    Quotation_Id = detail.Quotation_Id,
                    ItemID = detail.ItemID,
                    ColorID = detail.ColorID,
                    SizeID = detail.SizeID,
                    UomID = detail.UomID,
                    Qty = detail.Qty,
                    Rate = detail.Rate,
                    AppRate = detail.AppRate,
                    Remarks = detail.Remarks,
                    CreatedBy = detail.CreatedBy,
                    CreatedAt = detail.CreatedAt,
                    UpdatedBy = detail.UpdatedBy,
                    UpdatedAt = detail.UpdatedAt,
                    DeletedBy = detail.DeletedBy,
                    DeletedAt = detail.DeletedAt,
                    Item_Name = item.Item_Name,
                    Color_Name = color.Color_Name,
                    Size_Name = size.Size_Name
                }).ToListAsync();

            quotation.Charges = await (
                from chargeDetail in _dbContext.QuotationCharges.AsNoTracking()
                join charge in _dbContext.Charge.AsNoTracking()
                    on chargeDetail.Charge_Id equals charge.Charge_Id
                where chargeDetail.Quotation_Id == quotationId && chargeDetail.DeletedAt == null
                select new QuotationChargeDTO
                {
                    Id = chargeDetail.Id,
                    Quotation_Charge_Id = chargeDetail.Quotation_Charge_Id,
                    Quotation_Id = chargeDetail.Quotation_Id,
                    Charge_Id = chargeDetail.Charge_Id,
                    AddLessType = chargeDetail.AddLessType,
                    RateType = chargeDetail.RateType,
                    Percentage = chargeDetail.Percentage,
                    Amount = chargeDetail.Amount,
                    Remarks = chargeDetail.Remarks,
                    CreatedBy = chargeDetail.CreatedBy,
                    CreatedAt = chargeDetail.CreatedAt,
                    UpdatedBy = chargeDetail.UpdatedBy,
                    UpdatedAt = chargeDetail.UpdatedAt,
                    DeletedBy = chargeDetail.DeletedBy,
                    DeletedAt = chargeDetail.DeletedAt,
                    ChargeName = charge.ChargeName ?? string.Empty
                }).ToListAsync();

            return quotation;
        }

        public async Task<QuotationMasterDTO> Save(QuotationModel model)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync();

            try
            {
                var now = DateTime.UtcNow;
                if (model.Quotation_Id == Guid.Empty)
                {
                    model.Quotation_Id = Guid.NewGuid();
                }

                var quotation = new QuotationMasterDTO
                {
                    Quotation_Id = model.Quotation_Id,
                    Quotation_Number = model.Quotation_Number,
                    Company_Id = model.Company_Id,
                    Supplier_Id = model.Supplier_Id,
                    Style_Id = model.Style_Id,
                    Quotation_Date = model.Quotation_Date,
                    PrintQuality = model.PrintQuality,
                    Grade = model.Grade,
                    NoofColours = model.NoofColours,
                    Commit = model.Commit,
                    Cancel = model.Cancel,
                    CreatedBy = model.CreatedBy,
                    CreatedAt = model.CreatedAt ?? now,
                    ApprovedBy = model.ApprovedBy,
                    ApprovedDate = model.ApprovedDate,
                    ApprovalStatus = string.IsNullOrWhiteSpace(model.ApprovalStatus) ? "Pending" : model.ApprovalStatus,
                    Validity_Days = model.Validity_Days,
                    Valid_Until = model.Quotation_Date?.Date.AddDays(model.Validity_Days),
                    Remarks = model.Remarks,
                    ProfitPercentage = model.ProfitPercentage,
                    Total = model.Total,
                    OverHeads = model.OverHeads,
                    PcsPerRate = model.PcsPerRate,
                    OverRate = model.OverRate,
                    FinalRatePerPcs = model.FinalRatePerPcs
                };

                await _dbContext.QuotationMaster.AddAsync(quotation);
                await _dbContext.SaveChangesAsync();

                var details = (model.Quotation_Details ?? new List<QuotationDetailDTO>())
                    .Select(detail => CreateDetail(detail, model.Quotation_Id, model.CreatedBy, now))
                    .ToList();

                if (details.Count > 0)
                {
                    await _dbContext.QuotationDetails.AddRangeAsync(details);
                    await _dbContext.SaveChangesAsync();
                }

                var charges = (model.Quotation_Charges ?? new List<QuotationChargeDTO>())
                    .Select(charge => CreateCharge(charge, model.Quotation_Id, model.CreatedBy, now))
                    .ToList();
                if (charges.Count > 0)
                {
                    await _dbContext.QuotationCharges.AddRangeAsync(charges);
                    await _dbContext.SaveChangesAsync();
                }

                await transaction.CommitAsync();
                return await GetQuotation(model.Quotation_Id);
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }


        public async Task<QuotationMasterDTO> Update(QuotationModel model)
        {
            await using var transaction =
                await _dbContext.Database.BeginTransactionAsync();

            try
            {
                if (model.Quotation_Id == Guid.Empty)
                {
                    throw new ArgumentException("Quotation Id is required.");
                }

                var quotation = await _dbContext.QuotationMaster
                    .FirstOrDefaultAsync(item =>
                        item.Quotation_Id == model.Quotation_Id &&
                        item.DeletedAt == null);

                if (quotation == null)
                {
                    throw new KeyNotFoundException("Quotation not found.");
                }

                var now = DateTime.UtcNow;

                var updatedBy = model.UpdatedBy ?? model.CreatedBy;

                var isNotApproved = model.ApprovedBy == null || model.ApprovedBy == 0;

                // ==========================================
                // UPDATE QUOTATION MASTER
                // ==========================================

                quotation.Quotation_Number = model.Quotation_Number;
                quotation.Company_Id = model.Company_Id;
                quotation.Supplier_Id = model.Supplier_Id;
                quotation.Style_Id = model.Style_Id;
                quotation.Quotation_Date = model.Quotation_Date;
                quotation.PrintQuality = model.PrintQuality;
                quotation.Grade = model.Grade;
                quotation.NoofColours = model.NoofColours;
                quotation.Commit = model.Commit;
                quotation.Cancel = model.Cancel;

                quotation.UpdatedBy = updatedBy;
                quotation.UpdatedAt = now;

                quotation.ApprovedBy = model.ApprovedBy;
                quotation.ApprovedDate = model.ApprovedDate;

                quotation.ApprovalStatus =
                    string.IsNullOrWhiteSpace(model.ApprovalStatus)
                        ? "Pending"
                        : model.ApprovalStatus;

                quotation.Validity_Days = model.Validity_Days;
                quotation.Valid_Until =
                    model.Quotation_Date?.Date.AddDays(model.Validity_Days);

                quotation.Remarks = model.Remarks;
                quotation.ProfitPercentage = model.ProfitPercentage;
                quotation.Total = model.Total;
                quotation.OverHeads = model.OverHeads;
                quotation.PcsPerRate = model.PcsPerRate;
                quotation.OverRate = model.OverRate;
                quotation.FinalRatePerPcs = model.FinalRatePerPcs;

                // ==========================================
                // GET EXISTING QUOTATION DETAILS
                // ==========================================

                var existingDetails = await _dbContext.QuotationDetails
                    .Where(detail =>
                        detail.Quotation_Id == model.Quotation_Id &&
                        detail.DeletedAt == null)
                    .ToListAsync();

                var existingDetailsById = existingDetails.ToDictionary(
                    detail => detail.Quotation_Details_Id);

                var existingDetailsByRowId = existingDetails.ToDictionary(
                    detail => detail.Id);

                var submittedDetailIds = new HashSet<Guid>();

                var incomingDetails =
                    model.Quotation_Details ?? new List<QuotationDetailDTO>();

                // ==========================================
                // INSERT / UPDATE QUOTATION DETAILS
                // ==========================================

                foreach (var detail in incomingDetails)
                {
                    // --------------------------------------
                    // EXISTING QUOTATION ITEM
                    // --------------------------------------

                    if (detail.Id > 0)
                    {
                        if (!existingDetailsByRowId.TryGetValue(
                            detail.Id, out var existingDetail))
                        {
                            throw new KeyNotFoundException(
                                $"Quotation detail record not found. Row ID: {detail.Id}");
                        }

                        var detailId = existingDetail.Quotation_Details_Id;

                        if (!submittedDetailIds.Add(detailId))
                        {
                            throw new InvalidOperationException(
                                "Quotation detail was submitted more than once.");
                        }

                        if (!existingDetailsById.TryGetValue(
                            detailId, out existingDetail))
                        {
                            throw new KeyNotFoundException(
                                $"Quotation detail record not found. Detail ID: {detailId}");
                        }

                        // Update existing record
                        existingDetail.ItemID = detail.ItemID;
                        existingDetail.ColorID = detail.ColorID;
                        existingDetail.SizeID = detail.SizeID;
                        existingDetail.UomID = detail.UomID;
                        existingDetail.Qty = detail.Qty;
                        existingDetail.Rate = detail.Rate;
                        //existingDetail.AppRate = detail.AppRate;
                        existingDetail.AppRate = isNotApproved ? 0 : detail.AppRate;
                        existingDetail.Remarks = detail.Remarks;

                        existingDetail.UpdatedBy = updatedBy;
                        existingDetail.UpdatedAt = now;
                    }
                    else
                    {
                        // --------------------------------------
                        // NEW QUOTATION ITEM
                        // --------------------------------------

                        var newDetail = CreateDetail(
                            detail,
                            model.Quotation_Id,
                            updatedBy,
                            now);

                        await _dbContext.QuotationDetails.AddAsync(newDetail);
                    }
                }

                // ==========================================
                // PERMANENTLY DELETE REMOVED QUOTATION ITEMS
                // ==========================================

                var removedDetails = existingDetails
                    .Where(detail =>
                        !submittedDetailIds.Contains(
                            detail.Quotation_Details_Id))
                    .ToList();

                if (removedDetails.Any())
                {
                    _dbContext.QuotationDetails.RemoveRange(removedDetails);
                }

                // ==========================================
                // GET EXISTING QUOTATION CHARGES
                // ==========================================

                if (model.Quotation_Charges != null)
                {
                    var existingCharges = await _dbContext.QuotationCharges
                        .Where(charge =>
                            charge.Quotation_Id == model.Quotation_Id &&
                            charge.DeletedAt == null)
                        .ToListAsync();

                    var existingChargesById = existingCharges.ToDictionary(
                        charge => charge.Quotation_Charge_Id);

                    var existingChargesByRowId = existingCharges.ToDictionary(
                        charge => charge.Id);

                    var submittedChargeIds = new HashSet<Guid>();

                    // ==========================================
                    // INSERT / UPDATE QUOTATION CHARGES
                    // ==========================================

                    foreach (var charge in model.Quotation_Charges)
                    {
                        // --------------------------------------
                        // EXISTING QUOTATION CHARGE
                        // --------------------------------------

                        if (charge.Id > 0)
                        {
                            if (!existingChargesByRowId.TryGetValue(
                                charge.Id, out var existingCharge))
                            {
                                throw new KeyNotFoundException(
                                    $"Quotation charge record not found. Row ID: {charge.Id}");
                            }

                            var chargeId = existingCharge.Quotation_Charge_Id;

                            if (!submittedChargeIds.Add(chargeId))
                            {
                                throw new InvalidOperationException(
                                    "Quotation charge was submitted more than once.");
                            }

                            if (!existingChargesById.TryGetValue(
                                chargeId, out existingCharge))
                            {
                                throw new KeyNotFoundException(
                                    $"Quotation charge record not found. Charge ID: {chargeId}");
                            }

                            // Update existing record
                            existingCharge.Charge_Id = charge.Charge_Id;
                            existingCharge.AddLessType = charge.AddLessType;
                            existingCharge.RateType = charge.RateType;
                            existingCharge.Percentage = charge.Percentage;
                            existingCharge.Amount = charge.Amount;
                            existingCharge.Remarks = charge.Remarks;

                            existingCharge.UpdatedBy = updatedBy;
                            existingCharge.UpdatedAt = now;
                        }
                        else
                        {
                            // --------------------------------------
                            // NEW QUOTATION CHARGE
                            // --------------------------------------

                            var newCharge = CreateCharge(
                                charge,
                                model.Quotation_Id,
                                updatedBy,
                                now);

                            await _dbContext.QuotationCharges.AddAsync(newCharge);
                        }
                    }

                    // ==========================================
                    // PERMANENTLY DELETE REMOVED QUOTATION CHARGES
                    // ==========================================

                    var removedCharges = existingCharges
                        .Where(charge =>
                            !submittedChargeIds.Contains(
                                charge.Quotation_Charge_Id))
                        .ToList();

                    if (removedCharges.Any())
                    {
                        _dbContext.QuotationCharges.RemoveRange(removedCharges);
                    }
                }

                // ==========================================
                // SAVE CHANGES
                // ==========================================

                await _dbContext.SaveChangesAsync();

                await transaction.CommitAsync();

                return await GetQuotation(model.Quotation_Id);
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }


        public async Task<bool> Delete(Guid quotationId, string? deletedBy)
        {
            await using var transaction =
                await _dbContext.Database.BeginTransactionAsync();

            try
            {
                // ============================
                // Find Production Batch
                // ============================

                var qtn = await _dbContext.QuotationMaster
                    .FromSqlInterpolated($"SELECT * FROM dbo.Quotation_Master WITH (UPDLOCK, ROWLOCK) WHERE Quotation_Id = {quotationId}")
                    .FirstOrDefaultAsync();

                if (qtn == null)
                {
                    return false;
                }

                await _dbContext.Entry(qtn).ReloadAsync();
                if (qtn.Converted_Invoice_Id.HasValue)
                {
                    throw new ConversionConflictException("A converted quotation cannot be deleted while its invoice exists.");
                }

                // ============================
                // Delete Quotation Details
                // ============================

                var details = await _dbContext.QuotationDetails
                    .Where(x =>
                        x.Quotation_Id == quotationId)
                    .ToListAsync();

                if (details.Any())
                {
                    _dbContext.QuotationDetails.RemoveRange(details);
                }

                var charges = await _dbContext.QuotationCharges
                    .Where(charge => charge.Quotation_Id == quotationId)
                    .ToListAsync();
                if (charges.Any())
                {
                    _dbContext.QuotationCharges.RemoveRange(charges);
                }

                // ============================
                // Delete Quotation Master
                // ============================

                _dbContext.QuotationMaster.Remove(qtn);

                // ============================
                // Save
                // ============================

                await _dbContext.SaveChangesAsync();

                // ============================
                // Commit
                // ============================

                await transaction.CommitAsync();

                return true;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> UpdateImagePath(Guid quotationId, string? imagePath)
        {
            var quotation = await _dbContext.QuotationMaster.FirstOrDefaultAsync(item =>
                item.Quotation_Id == quotationId && item.DeletedAt == null);

            if (quotation == null)
            {
                return false;
            }

            quotation.QuotationImagePath = imagePath;
            quotation.UpdatedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();
            return true;
        }

        private static QuotationDetailDTO CreateDetail(
         QuotationDetailDTO detail,
         Guid quotationId,
         string? createdBy,
         DateTime createdAt)
        {
            return new QuotationDetailDTO
            {
                Id = 0,
                Quotation_Details_Id = Guid.NewGuid(),
                Quotation_Id = quotationId,

                ItemID = detail.ItemID,
                ColorID = detail.ColorID,
                SizeID = detail.SizeID,
                UomID = detail.UomID,
                Qty = detail.Qty,
                Rate = detail.Rate,
                AppRate = detail.AppRate,
                Remarks = detail.Remarks,

                CreatedBy = createdBy,
                CreatedAt = createdAt
            };
        }


        private static QuotationChargeDTO CreateCharge(
            QuotationChargeDTO charge,
            Guid quotationId,
            string? createdBy,
            DateTime createdAt)
        {
            return new QuotationChargeDTO
            {
                Id = 0,
                Quotation_Charge_Id = Guid.NewGuid(),
                Quotation_Id = quotationId,

                Charge_Id = charge.Charge_Id,
                AddLessType = charge.AddLessType,
                RateType = charge.RateType,
                Percentage = charge.Percentage,
                Amount = charge.Amount,
                Remarks = charge.Remarks,

                CreatedBy = createdBy,
                CreatedAt = createdAt,

                UpdatedBy = null,
                UpdatedAt = null,
                DeletedBy = null,
                DeletedAt = null
            };
        }

    }
}