using Erp.Domain.DTO.ProductionAndLogistics;
using Erp.Domain.Model.Production;
using Erp.Repository.Data;
using Erp.Repository.Interfaces.Production;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace Erp.Repository.Implementation.Production
{
    public class JobOrderRepository : IJobOrderRepository
    {
        private readonly AppDBContext _dbContext;

        public JobOrderRepository(AppDBContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<string> GenerateNumber(string? jobOrdType = null)
        {
            var type = jobOrdType?.Trim().ToUpperInvariant();
            if (type is not (null or "" or "O" or "Q" or "S"))
                throw new ArgumentException("Invalid Job Order type.", nameof(jobOrdType));

            var entryType = type == "S" ? "SampleJobOrder" : nameof(Utility.Costants.JobOrder);
            var prefix = await DocumentNumberGenerator.GetPrefix(_dbContext, entryType);
            var numbers = _dbContext.JobOrderMaster
                .Where(x => x.JobOrder_Number != null && x.JobOrder_Number.StartsWith(prefix + "-"))
                .Select(x => x.JobOrder_Number);
            return await DocumentNumberGenerator.Generate(_dbContext, entryType, numbers);
        }

        public async Task<List<JobOrderMasterDTO>> GetJobOrders()
        {
            return await BuildMasterQuery()
                .OrderByDescending(jobOrder => jobOrder.Id)
                .ToListAsync();
        }

        public async Task<JobOrderMasterDTO> GetJobOrder(Guid jobOrderId)
        {
            var jobOrder = await BuildMasterQuery()
                .Where(master => master.JobOrder_Id == jobOrderId)
                .FirstOrDefaultAsync();

            if (jobOrder == null)
            {
                return new JobOrderMasterDTO();
            }

            jobOrder.Details = await (
                from detail in _dbContext.JobOrderDetails.AsNoTracking()
                join item in _dbContext.Item.AsNoTracking() on detail.ItemID equals item.Item_Id
                join color in _dbContext.Color.AsNoTracking() on detail.ColorID equals color.Color_Id
                join size in _dbContext.Size.AsNoTracking() on detail.SizeID equals size.Size_Id
                join uom in _dbContext.Uom.AsNoTracking() on detail.UomID equals uom.Uom_Id into uoms
                from uom in uoms.DefaultIfEmpty()
                where detail.JobOrder_Id == jobOrderId && detail.DeletedAt == null
                select new JobOrderDetailDTO
                {
                    Id = detail.Id,
                    JobOrder_Details_Id = detail.JobOrder_Details_Id,
                    JobOrder_Id = detail.JobOrder_Id,
                    ItemID = detail.ItemID,
                    ColorID = detail.ColorID,
                    SizeID = detail.SizeID,
                    UomID = detail.UomID,
                    Qty = detail.Qty,
                    CreatedBy = detail.CreatedBy,
                    CreatedAt = detail.CreatedAt,
                    UpdatedBy = detail.UpdatedBy,
                    UpdatedAt = detail.UpdatedAt,
                    DeletedBy = detail.DeletedBy,
                    DeletedAt = detail.DeletedAt,
                    Item_Name = item.Item_Name,
                    Color_Name = color.Color_Name,
                    Size_Name = size.Size_Name,
                    Uom_Name = uom == null ? null : uom.Uom
                }).ToListAsync();

            return jobOrder;
        }

        public async Task<JobOrderMasterDTO> Save(JobOrderModel model)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            try
            {
                var now = DateTime.UtcNow;
                var sampleOrder = NormalizeSampleOrder(model);
                if (model.JobOrder_Id == Guid.Empty)
                {
                    model.JobOrder_Id = Guid.NewGuid();
                }
                if (model.Cancel != true && NormalizeGuid(model.Quotation_Id) is Guid quotationId)
                    await ValidateQuotationQuantities(quotationId, model.JobOrder_Id, model.JobOrder_Details ?? new());

                var jobOrder = new JobOrderMasterDTO
                {
                    JobOrder_Id = model.JobOrder_Id,
                    JobOrder_Number = model.JobOrder_Number,
                    Job_Order_Ref = model.Job_Order_Ref,
                    Quotation_Id = NormalizeGuid(model.Quotation_Id),
                    SampleOrder_Number = sampleOrder.Number,
                    SampleOrderConverted = sampleOrder.Converted,
                    Company_Id = model.Company_Id,
                    Supplier_Id = model.Supplier_Id,
                    Style_Id = model.Style_Id,
                    JobOrder_Date = model.JobOrder_Date,
                    Currency = model.Currency,
                    ExcessPer = model.ExcessPer,
                    Rate = model.Rate,
                    JobOrdType = model.JobOrdType,
                    Commit = model.Commit,
                    Cancel = model.Cancel,
                    CreatedBy = model.CreatedBy,
                    CreatedAt = model.CreatedAt ?? now,
                    ApprovedBy = model.ApprovedBy,
                    ApprovedDate = model.ApprovedDate,
                    ApprovalStatus = string.IsNullOrWhiteSpace(model.ApprovalStatus) ? "Pending" : model.ApprovalStatus,
                    Remarks = model.Remarks
                };

                await _dbContext.JobOrderMaster.AddAsync(jobOrder);
                await _dbContext.SaveChangesAsync();

                var details = (model.JobOrder_Details ?? new List<JobOrderDetailDTO>())
                    .Select(detail => CreateDetail(detail, model.JobOrder_Id, model.CreatedBy, now))
                    .ToList();

                if (details.Count > 0)
                {
                    await _dbContext.JobOrderDetails.AddRangeAsync(details);
                    await _dbContext.SaveChangesAsync();
                }

                await transaction.CommitAsync();
                return await GetJobOrder(model.JobOrder_Id);
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<JobOrderMasterDTO> Update(JobOrderModel model)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            try
            {
                if (model.JobOrder_Id == Guid.Empty)
                {
                    throw new ArgumentException("Job Order Id is required.");
                }

                var jobOrder = await _dbContext.JobOrderMaster.FirstOrDefaultAsync(item =>
                    item.JobOrder_Id == model.JobOrder_Id && item.DeletedAt == null);

                if (jobOrder == null)
                {
                    throw new KeyNotFoundException("Job Order not found.");
                }
                if (jobOrder.AmendmentReviewRequired)
                    throw new InvalidOperationException("This Job Order requires quotation amendment review. Reload it before saving.");
                if (jobOrder.AmendmentVersion != model.AmendmentVersion)
                    throw new InvalidOperationException("The Job Order has changed since it was opened. Reload it before saving.");
                var sampleOrder = NormalizeSampleOrder(model);

                var existingDetails = await _dbContext.JobOrderDetails
                    .Where(detail => detail.JobOrder_Id == model.JobOrder_Id && detail.DeletedAt == null)
                    .ToListAsync();
                var incomingDetails = model.JobOrder_Details ?? new List<JobOrderDetailDTO>();
                var quantitiesChanged = NormalizeGuid(model.Quotation_Id) != jobOrder.Quotation_Id
                    || incomingDetails.Count != existingDetails.Count
                    || incomingDetails.Any(detail => !existingDetails.Any(saved =>
                        saved.JobOrder_Details_Id == detail.JobOrder_Details_Id && saved.Qty == detail.Qty
                        && saved.ItemID == detail.ItemID && saved.ColorID == detail.ColorID
                        && saved.SizeID == detail.SizeID && saved.UomID == detail.UomID));
                if ((quantitiesChanged || jobOrder.Cancel == true) && model.Cancel != true
                    && NormalizeGuid(model.Quotation_Id) is Guid quotationId)
                    await ValidateQuotationQuantities(quotationId, model.JobOrder_Id, incomingDetails);
                var linkedInwards = await GetLinkedInwards(jobOrder.JobOrder_Number);
                if (linkedInwards.Count > 0)
                {
                    await EnsureQuantityAmendmentAllowed(linkedInwards);

                    static string Text(string? value) => (value ?? "").Trim();
                    if (Text(jobOrder.JobOrder_Number) != Text(model.JobOrder_Number)
                        || Text(jobOrder.Job_Order_Ref) != Text(model.Job_Order_Ref)
                        || jobOrder.Quotation_Id != NormalizeGuid(model.Quotation_Id)
                        || Text(jobOrder.SampleOrder_Number) != Text(sampleOrder.Number)
                        || jobOrder.SampleOrderConverted != sampleOrder.Converted
                        || jobOrder.Company_Id != model.Company_Id || jobOrder.Supplier_Id != model.Supplier_Id
                        || jobOrder.Style_Id != model.Style_Id || jobOrder.JobOrder_Date?.Date != model.JobOrder_Date?.Date
                        || Text(jobOrder.Currency) != Text(model.Currency) || jobOrder.ExcessPer != model.ExcessPer
                        || jobOrder.Rate != model.Rate || Text(jobOrder.JobOrdType) != Text(model.JobOrdType)
                        || jobOrder.Commit != model.Commit || jobOrder.Cancel != model.Cancel
                        || jobOrder.ApprovedBy != model.ApprovedBy || jobOrder.ApprovedDate != model.ApprovedDate
                        || Text(jobOrder.ApprovalStatus) != Text(model.ApprovalStatus)
                        || Text(jobOrder.Remarks) != Text(model.Remarks)
                        || incomingDetails.Count != existingDetails.Count
                        || incomingDetails.Select(detail => detail.JobOrder_Details_Id).Distinct().Count() != existingDetails.Count
                        || incomingDetails.Any(detail => !existingDetails.Any(existing =>
                            existing.JobOrder_Details_Id == detail.JobOrder_Details_Id
                            && existing.ItemID == detail.ItemID && existing.ColorID == detail.ColorID
                            && existing.SizeID == detail.SizeID && existing.UomID == detail.UomID)))
                        throw new InvalidOperationException("Only existing Job Order quantities can be amended while inwards are linked.");
                    if (incomingDetails.Any(detail => detail.Qty == null || detail.Qty <= 0))
                        throw new ArgumentException("Job Order quantities must be greater than zero.");
                    if (incomingDetails.Any(detail => existingDetails.Single(existing =>
                        existing.JobOrder_Details_Id == detail.JobOrder_Details_Id).Qty != detail.Qty))
                    {
                        foreach (var inward in linkedInwards)
                        {
                            inward.AmendmentReviewRequired = true;
                            inward.AmendmentVersion = checked(inward.AmendmentVersion + 1);
                        }
                    }
                }

                var now = DateTime.UtcNow;
                jobOrder.JobOrder_Number = model.JobOrder_Number;
                jobOrder.Job_Order_Ref = model.Job_Order_Ref;
                jobOrder.Quotation_Id = NormalizeGuid(model.Quotation_Id);
                jobOrder.SampleOrder_Number = sampleOrder.Number;
                jobOrder.SampleOrderConverted = sampleOrder.Converted;
                jobOrder.Company_Id = model.Company_Id;
                jobOrder.Supplier_Id = model.Supplier_Id;
                jobOrder.Style_Id = model.Style_Id;
                jobOrder.JobOrder_Date = model.JobOrder_Date;
                jobOrder.Currency = model.Currency;
                jobOrder.ExcessPer = model.ExcessPer;
                jobOrder.Rate = model.Rate;
                jobOrder.JobOrdType = model.JobOrdType;
                jobOrder.Commit = model.Commit;
                jobOrder.Cancel = model.Cancel;
                jobOrder.UpdatedBy = model.UpdatedBy;
                jobOrder.UpdatedAt = now;
                jobOrder.ApprovedBy = model.ApprovedBy;
                jobOrder.ApprovedDate = model.ApprovedDate;
                jobOrder.ApprovalStatus = string.IsNullOrWhiteSpace(model.ApprovalStatus) ? "Pending" : model.ApprovalStatus;
                jobOrder.Remarks = model.Remarks;
                jobOrder.AmendmentVersion = checked(jobOrder.AmendmentVersion + 1);

                var retainedIds = incomingDetails
                    .Where(detail => detail.JobOrder_Details_Id != Guid.Empty)
                    .Select(detail => detail.JobOrder_Details_Id)
                    .ToHashSet();
                var updatedBy = model.UpdatedBy ?? model.CreatedBy;

             

                foreach (var existingDetail in existingDetails.Where(detail => !retainedIds.Contains(detail.JobOrder_Details_Id)))
                {
                    _dbContext.JobOrderDetails.RemoveRange(existingDetail);
                }

                foreach (var detail in incomingDetails)
                {
                    var existingDetail = existingDetails.FirstOrDefault(existing =>
                        existing.JobOrder_Details_Id == detail.JobOrder_Details_Id
                        && detail.JobOrder_Details_Id != Guid.Empty);

                    if (existingDetail == null)
                    {
                        await _dbContext.JobOrderDetails.AddAsync(CreateDetail(
                            detail,
                            model.JobOrder_Id,
                            updatedBy,
                            now));
                        continue;
                    }

                    existingDetail.ItemID = detail.ItemID;
                    existingDetail.ColorID = detail.ColorID;
                    existingDetail.SizeID = detail.SizeID;
                    existingDetail.UomID = detail.UomID;
                    existingDetail.Qty = detail.Qty;
                    existingDetail.UpdatedBy = updatedBy;
                    existingDetail.UpdatedAt = now;
                }

                await _dbContext.SaveChangesAsync();
                await transaction.CommitAsync();
                return await GetJobOrder(model.JobOrder_Id);
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<JobOrderMasterDTO> AmendQuantities(Guid jobOrderId, JobOrderQuantityAmendment amendment)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var jobOrder = await _dbContext.JobOrderMaster.FirstOrDefaultAsync(order =>
                order.JobOrder_Id == jobOrderId && order.DeletedAt == null)
                ?? throw new KeyNotFoundException("Job Order not found.");
            if (jobOrder.AmendmentVersion != amendment.AmendmentVersion)
                throw new InvalidOperationException("The Job Order has been amended since it was opened. Reload it before saving.");
            var linkedInwards = await GetLinkedInwards(jobOrder.JobOrder_Number);
            await EnsureQuantityAmendmentAllowed(linkedInwards);
            var existing = await _dbContext.JobOrderDetails
                .Where(detail => detail.JobOrder_Id == jobOrderId && detail.DeletedAt == null).ToListAsync();
            var incoming = amendment.Details;
            if (incoming == null || incoming.Count == 0 || incoming.Count != existing.Count || incoming.Any(detail => detail == null)
                || incoming.Select(detail => detail.JobOrder_Details_Id).Distinct().Count() != existing.Count
                || incoming.Any(detail => !existing.Any(saved => saved.JobOrder_Details_Id == detail.JobOrder_Details_Id)))
                throw new ArgumentException("All existing Job Order items must be included exactly once.");
            if (incoming.Any(detail => detail.Qty == null || detail.Qty <= 0 || detail.Qty > 999999999999999.999m
                || decimal.Round(detail.Qty.Value, 3) != detail.Qty.Value))
                throw new ArgumentException("Job Order quantities must be positive, within the supported range, and have at most three decimal places.");
            if (jobOrder.Cancel != true && jobOrder.Quotation_Id is Guid quotationId
                && incoming.Any(detail => existing.Single(saved => saved.JobOrder_Details_Id == detail.JobOrder_Details_Id).Qty != detail.Qty))
                await ValidateQuotationQuantities(quotationId, jobOrderId,
                    incoming.Select(detail => new JobOrderDetailDTO { Qty = detail.Qty }).ToList());

            var now = DateTime.UtcNow;
            var changed = false;
            foreach (var detail in incoming)
            {
                var saved = existing.Single(row => row.JobOrder_Details_Id == detail.JobOrder_Details_Id);
                if (saved.Qty == detail.Qty) continue;
                saved.Qty = detail.Qty;
                saved.UpdatedBy = amendment.UpdatedBy;
                saved.UpdatedAt = now;
                changed = true;
            }
            if (changed)
            {
                jobOrder.UpdatedBy = amendment.UpdatedBy;
                jobOrder.UpdatedAt = now;
                jobOrder.AmendmentVersion = checked(jobOrder.AmendmentVersion + 1);
                foreach (var inward in linkedInwards)
                {
                    inward.AmendmentReviewRequired = true;
                    inward.AmendmentVersion = checked(inward.AmendmentVersion + 1);
                }
                await _dbContext.SaveChangesAsync();
                var storedQuantities = await _dbContext.JobOrderDetails.AsNoTracking()
                    .Where(detail => detail.JobOrder_Id == jobOrderId && detail.DeletedAt == null)
                    .Select(detail => new { detail.JobOrder_Details_Id, detail.Qty }).ToListAsync();
                if (incoming.Any(detail => !storedQuantities.Any(saved =>
                    saved.JobOrder_Details_Id == detail.JobOrder_Details_Id && saved.Qty == detail.Qty)))
                    throw new InvalidOperationException("The database cannot store the requested Job Order quantities without rounding. No changes were saved.");
            }
            else if (jobOrder.AmendmentReviewRequired)
            {
                jobOrder.AmendmentReviewRequired = false;
                jobOrder.AmendmentVersion = checked(jobOrder.AmendmentVersion + 1);
                jobOrder.UpdatedBy = amendment.UpdatedBy;
                jobOrder.UpdatedAt = now;
                await _dbContext.SaveChangesAsync();
            }
            await transaction.CommitAsync();
            return await GetJobOrder(jobOrderId);
        }

        private async Task ValidateQuotationQuantities(Guid quotationId, Guid jobOrderId, List<JobOrderDetailDTO> details)
        {
            if (!await _dbContext.QuotationMaster.AnyAsync(quotation => quotation.Quotation_Id == quotationId && quotation.DeletedAt == null))
                throw new InvalidOperationException("The Job Order quotation could not be verified.");
            var quoted = await _dbContext.QuotationDetails.AsNoTracking()
                .Where(detail => detail.Quotation_Id == quotationId && detail.DeletedAt == null
                    && (detail.DeletedBy == null || detail.DeletedBy == "")).ToListAsync();
            var otherIds = await _dbContext.JobOrderMaster.AsNoTracking()
                .Where(order => order.DeletedAt == null && (order.DeletedBy == null || order.DeletedBy == "")
                    && order.Cancel != true && order.Quotation_Id == quotationId && order.JobOrder_Id != jobOrderId)
                .Select(order => order.JobOrder_Id).ToListAsync();
            var otherDetails = await _dbContext.JobOrderDetails.AsNoTracking()
                .Where(detail => otherIds.Contains(detail.JobOrder_Id) && detail.DeletedAt == null
                    && (detail.DeletedBy == null || detail.DeletedBy == "")).ToListAsync();
            if (quoted.Count == 0 || quoted.Any(line => line.Qty is null || line.Qty < 0))
                throw new InvalidOperationException("The quotation quantities could not be verified.");
            if (details.Count == 0 || details.Any(line => line.Qty is null || line.Qty <= 0)
                || otherDetails.Any(line => line.Qty is null || line.Qty < 0))
                throw new InvalidOperationException("Job Order quantities could not be verified.");
            if (details.Sum(line => line.Qty!.Value) + otherDetails.Sum(line => line.Qty!.Value)
                > quoted.Sum(line => line.Qty!.Value))
                throw new InvalidOperationException("Combined Job Order quantities must not exceed the available quotation quantity.");
        }

        private static (string? Number, bool Converted) NormalizeSampleOrder(JobOrderModel model)
        {
            if (!string.Equals(model.JobOrdType?.Trim(), "A", StringComparison.OrdinalIgnoreCase))
                return (null, false);

            var number = model.SampleOrder_Number?.Trim();
            if (string.IsNullOrWhiteSpace(number))
                throw new ArgumentException("Sample Order Number is required for an Against Sample Job Order.");
            if (number.Length > 20)
                throw new ArgumentException("Sample Order Number must not exceed 20 characters.");

            return (number, true);
        }

        private Task<List<InwardMasterDTO>> GetLinkedInwards(string jobOrderNumber)
        {
            var number = jobOrderNumber.Trim().ToLower();
            return _dbContext.InwardMaster
                .Where(inward => inward.DeletedAt == null && inward.JobOrder_Number != null
                    && inward.JobOrder_Number.Trim().ToLower() == number)
                .ToListAsync();
        }

        private async Task EnsureQuantityAmendmentAllowed(List<InwardMasterDTO> linkedInwards)
        {
            var enabled = await _dbContext.GeneralSettings.AsNoTracking().OrderBy(settings => settings.Id)
                .Select(settings => settings.AmendQuantityBeforeOutward).FirstOrDefaultAsync();
            if (enabled != true)
                throw new InvalidOperationException("This Job Order is linked to inward entries and cannot be updated.");
            var inwardIds = linkedInwards.Select(inward => inward.Inward_Id).ToList();
            if (await _dbContext.Outward.AnyAsync(outward => outward.DeletedAt == null
                && (inwardIds.Contains(outward.Inward_Id) || _dbContext.OutwardDetails.Any(detail =>
                    detail.Outward_Id == outward.Outward_Id && detail.DeletedAt == null && inwardIds.Contains(detail.Inward_ID)))))
                throw new InvalidOperationException("This Job Order cannot be amended because a linked inward is used by an outward.");
        }

        public async Task<bool> Delete(Guid jobOrderId, string? deletedBy)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync();

            try
            {
                var jobOrder = await _dbContext.JobOrderMaster
                    .FirstOrDefaultAsync(x => x.JobOrder_Id == jobOrderId);

                if (jobOrder == null)
                {
                    return false;
                }

                var details = await _dbContext.JobOrderDetails
                    .Where(x => x.JobOrder_Id == jobOrderId)
                    .ToListAsync();

                if (details.Any())
                {
                    _dbContext.JobOrderDetails.RemoveRange(details);
                }

                _dbContext.JobOrderMaster.Remove(jobOrder);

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

        private IQueryable<JobOrderMasterDTO> BuildMasterQuery()
        {
            return
                from master in _dbContext.JobOrderMaster.AsNoTracking()
                join company in _dbContext.Company.AsNoTracking() on master.Company_Id equals company.Id
                join supplier in _dbContext.Supplier.AsNoTracking() on master.Supplier_Id equals supplier.Id
                join quotation in _dbContext.QuotationMaster.AsNoTracking() on master.Quotation_Id equals (Guid?)quotation.Quotation_Id into quotations
                from quotation in quotations.DefaultIfEmpty()
                where master.DeletedAt == null
                select new JobOrderMasterDTO
                {
                    Id = master.Id,
                    JobOrder_Id = master.JobOrder_Id,
                    JobOrder_Number = master.JobOrder_Number,
                    Job_Order_Ref = master.Job_Order_Ref,
                    Quotation_Id = master.Quotation_Id,
                    SampleOrder_Number = master.SampleOrder_Number,
                    SampleOrderConverted = master.SampleOrderConverted,
                    Company_Id = master.Company_Id,
                    Supplier_Id = master.Supplier_Id,
                    Style_Id = master.Style_Id,
                    JobOrder_Date = master.JobOrder_Date,
                    Currency = master.Currency,
                    ExcessPer = master.ExcessPer,
                    Rate = master.Rate,
                    JobOrdType = master.JobOrdType,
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
                    Remarks = master.Remarks,
                    AmendmentReviewRequired = master.AmendmentReviewRequired,
                    AmendmentVersion = master.AmendmentVersion,
                    Company_Name = company.Company_Name,
                    Supplier_Name = supplier.Supplier_Name,
                    Quotation_Number = quotation == null ? null : quotation.Quotation_Number
                };
        }

        private static Guid? NormalizeGuid(Guid? value)
            => value == Guid.Empty ? null : value;

        private static JobOrderDetailDTO CreateDetail(
            JobOrderDetailDTO detail,
            Guid jobOrderId,
            string? createdBy,
            DateTime createdAt)
        {
            return new JobOrderDetailDTO
            {
                JobOrder_Details_Id = Guid.NewGuid(),
                JobOrder_Id = jobOrderId,
                ItemID = detail.ItemID,
                ColorID = detail.ColorID,
                SizeID = detail.SizeID,
                UomID = detail.UomID,
                Qty = detail.Qty,
                CreatedBy = createdBy,
                CreatedAt = createdAt
            };
        }
    }
}
