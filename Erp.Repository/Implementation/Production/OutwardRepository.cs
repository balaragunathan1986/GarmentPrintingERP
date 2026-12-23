using Erp.Domain.DTO.ProductionAndLogistics;
using Erp.Domain.Model.Production;
using Erp.Repository.Data;
using Erp.Repository.Interfaces.Production;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace Erp.Repository.Implementation.Production
{
    public class OutwardRepository : IOutwardRepository
    {
        private readonly AppDBContext _dbContext;

        public OutwardRepository(AppDBContext dbContext)
        {
            _dbContext = dbContext;
        }

        public Task<string> GenerateNumber() => DocumentNumberGenerator.Generate(_dbContext, nameof(Utility.Costants.Outward),
            _dbContext.Outward.Select(x => x.OutwardNo));

        public async Task<List<OutwardDTO>> GetOutwards()
        {
            var outwards = await _dbContext.Outward.AsNoTracking()
                .Where(outward => outward.DeletedAt == null)
                .OrderByDescending(outward => outward.OutwardID)
                .Select(outward => new {
                    Outward = outward,
                    EmailStatus = _dbContext.EmailLogs.AsNoTracking()
                        .Where(log => log.Document_Type == "Outward" && log.Document_Id == outward.Outward_Id
                            && (!outward.Company_Id.HasValue || log.Company_Id == outward.Company_Id.Value))
                        .OrderByDescending(log => log.CreatedAt).ThenByDescending(log => log.Id)
                        .Select(log => log.Email_Status).FirstOrDefault()
                }).ToListAsync();

            var rows = outwards.Select(row => {
                row.Outward.EmailStatus = row.EmailStatus;
                return row.Outward;
            }).ToList();
            var outwardIds = rows.Select(outward => outward.Outward_Id).ToList();
            var details = await _dbContext.OutwardDetails.AsNoTracking()
                .Where(detail => outwardIds.Contains(detail.Outward_Id) && detail.DeletedAt == null)
                .ToListAsync();
            var detailsByOutward = details.ToLookup(detail => detail.Outward_Id);
            var inwardIds = rows.Select(outward => outward.Inward_Id).Distinct().ToList();
            var inwardNumbers = await _dbContext.InwardMaster.AsNoTracking()
                .Where(inward => inwardIds.Contains(inward.Inward_Id))
                .ToDictionaryAsync(inward => inward.Inward_Id, inward => inward.Inward_Number);
            var itemIds = details.Select(detail => detail.Item_ID).Distinct().ToList();
            var colorIds = details.Select(detail => detail.Color_ID).Distinct().ToList();
            var sizeIds = details.Select(detail => detail.Size_ID).Distinct().ToList();
            var itemNames = await _dbContext.Item.AsNoTracking().Where(item => itemIds.Contains(item.Item_Id))
                .ToDictionaryAsync(item => item.Item_Id, item => item.Item_Name);
            var colorNames = await _dbContext.Color.AsNoTracking().Where(color => colorIds.Contains(color.Color_Id))
                .ToDictionaryAsync(color => color.Color_Id, color => color.Color_Name);
            var sizeNames = await _dbContext.Size.AsNoTracking().Where(size => sizeIds.Contains(size.Size_Id))
                .ToDictionaryAsync(size => size.Size_Id, size => size.Size_Name);
            foreach (var detail in details)
            {
                detail.Item_Name = itemNames.GetValueOrDefault(detail.Item_ID);
                detail.Color_Name = colorNames.GetValueOrDefault(detail.Color_ID);
                detail.Size_Name = sizeNames.GetValueOrDefault(detail.Size_ID);
            }
            foreach (var outward in rows)
            {
                outward.Details = detailsByOutward[outward.Outward_Id].ToList();
                outward.Inward_Number = inwardNumbers.GetValueOrDefault(outward.Inward_Id);
            }

            return rows;
        }

        public async Task<OutwardDTO> GetOutward(Guid outwardId)
        {
            var outward = await _dbContext.Outward.AsNoTracking()
                .FirstOrDefaultAsync(item => item.Outward_Id == outwardId && item.DeletedAt == null);

            if (outward == null)
            {
                return new OutwardDTO();
            }

            outward.Inward_Number = await _dbContext.InwardMaster.AsNoTracking()
                .Where(inward => inward.Inward_Id == outward.Inward_Id)
                .Select(inward => inward.Inward_Number)
                .FirstOrDefaultAsync();

            outward.Details = await (
                from detail in _dbContext.OutwardDetails.AsNoTracking()
                join item in _dbContext.Item.AsNoTracking() on detail.Item_ID equals item.Item_Id
                join color in _dbContext.Color.AsNoTracking() on detail.Color_ID equals color.Color_Id
                join size in _dbContext.Size.AsNoTracking() on detail.Size_ID equals size.Size_Id
                where detail.Outward_Id == outwardId && detail.DeletedAt == null
                select new OutwardDetailDTO
                {
                    OutwardDetailID = detail.OutwardDetailID,
                    OutwardDetail_Id = detail.OutwardDetail_Id,
                    Outward_Id = detail.Outward_Id,
                    Inward_ID = detail.Inward_ID,
                    Inward_Item_Id = detail.Inward_Item_Id,
                    Item_ID = detail.Item_ID,
                    Color_ID = detail.Color_ID,
                    Size_ID = detail.Size_ID,
                    InwardQty = detail.InwardQty,
                    OutwardQty = detail.OutwardQty,
                    ExcessQty = detail.ExcessQty ?? 0,
                    ShortageQty = detail.ShortageQty ?? 0,
                    DamagedQty = detail.DamagedQty ?? 0,
                    BalQty = detail.BalQty,
                    BalanceQty = detail.InwardQty - detail.OutwardQty - (detail.ShortageQty ?? 0) - (detail.DamagedQty ?? 0),
                    AvailableQty = detail.InwardQty - (_dbContext.OutwardDetails
                        .Where(allocation => allocation.Inward_Item_Id == detail.Inward_Item_Id
                            && allocation.DeletedAt == null
                            && _dbContext.Outward.Any(outward => outward.Outward_Id == allocation.Outward_Id
                                && outward.DeletedAt == null))
                        .Select(allocation => (decimal?)(allocation.OutwardQty + (allocation.ShortageQty ?? 0) + (allocation.DamagedQty ?? 0)))
                        .Sum() ?? 0),
                    Remarks = detail.Remarks,
                    CreatedBy = detail.CreatedBy,
                    CreatedAt = detail.CreatedAt,
                    UpdatedBy = detail.UpdatedBy,
                    UpdatedAt = detail.UpdatedAt,
                    Item_Name = item.Item_Name,
                    Color_Name = color.Color_Name,
                    Size_Name = size.Size_Name
                }).ToListAsync();

            return outward;
        }

        public async Task<bool?> RecordPrintAttempt(Guid outwardId)
        {
            var firstPrintOnly = await _dbContext.GeneralSettings.AsNoTracking()
                .OrderBy(settings => settings.Id)
                .Select(settings => settings.EnableOutwardGatePassOnFirstPrint)
                .FirstOrDefaultAsync();
            var outwards = _dbContext.Outward.Where(outward => outward.Outward_Id == outwardId && outward.DeletedAt == null);
            var marked = await outwards.Where(outward => !outward.HasBeenPrinted)
                .ExecuteUpdateAsync(setters => setters.SetProperty(outward => outward.HasBeenPrinted, true));

            if (marked == 0 && !await outwards.AnyAsync())
                return null;

            return !firstPrintOnly || marked > 0;
        }

        public Task<List<InwardMasterDTO>> GetAvailableInwards(Guid? excludeOutwardId = null)
        {
            return GetInwardsWithAvailableBalance(excludeOutwardId);
        }

        private async Task<List<InwardMasterDTO>> GetInwardsWithAvailableBalance(Guid? excludeOutwardId)
        {
            var allocations = await (
                from detail in _dbContext.OutwardDetails.AsNoTracking()
                join outward in _dbContext.Outward.AsNoTracking() on detail.Outward_Id equals outward.Outward_Id
                where detail.DeletedAt == null && outward.DeletedAt == null
                    && (!excludeOutwardId.HasValue || outward.Outward_Id != excludeOutwardId.Value)
                group detail by detail.Inward_Item_Id into inwardAllocations
                select new
                {
                    InwardItemId = inwardAllocations.Key,
                    Quantity = inwardAllocations.Sum(detail => detail.OutwardQty + (detail.ShortageQty ?? 0) + (detail.DamagedQty ?? 0))
                }).ToDictionaryAsync(allocation => allocation.InwardItemId, allocation => allocation.Quantity);

            var inwardItems = await _dbContext.InwardItems.AsNoTracking().ToListAsync();
            var availableInwardIds = inwardItems
                .Where(item => item.Quantity > allocations.GetValueOrDefault(item.Inward_Item_Id))
                .Select(item => item.Inward_Id)
                .Distinct()
                .ToList();

            var inwards = await _dbContext.InwardMaster.AsNoTracking()
                .Where(inward => inward.DeletedAt == null && availableInwardIds.Contains(inward.Inward_Id))
                .OrderByDescending(inward => inward.Id)
                .ToListAsync();
            var orderNumbers = inwards.Select(inward => inward.JobOrder_Number).Where(number => number != null).Distinct().ToList();
            var orders = await _dbContext.JobOrderMaster.AsNoTracking()
                .Where(order => order.DeletedAt == null && orderNumbers.Contains(order.JobOrder_Number))
                .Select(order => new { order.JobOrder_Number, order.Company_Id })
                .ToListAsync();
            foreach (var inward in inwards)
            {
                var matching = orders.Where(order => order.JobOrder_Number == inward.JobOrder_Number).ToList();
                if (matching.Count == 1) inward.Company_Id = matching[0].Company_Id;
            }
            return inwards;
        }

        public async Task<List<OutwardDetailDTO>> GetInwardItems(Guid inwardId, Guid? excludeOutwardId = null)
        {
            return await (
                from inwardItem in _dbContext.InwardItems.AsNoTracking()
                join item in _dbContext.Item.AsNoTracking() on inwardItem.Item_Id equals item.Item_Id
                join color in _dbContext.Color.AsNoTracking() on inwardItem.Color_Id equals color.Color_Id
                join size in _dbContext.Size.AsNoTracking() on inwardItem.Size_Id equals size.Size_Id
                where inwardItem.Inward_Id == inwardId
                select new OutwardDetailDTO
                {
                    Inward_ID = inwardItem.Inward_Id,
                    Inward_Item_Id = inwardItem.Inward_Item_Id,
                    Item_ID = inwardItem.Item_Id,
                    Color_ID = inwardItem.Color_Id,
                    Size_ID = inwardItem.Size_Id,
                    InwardQty = inwardItem.Quantity,
                    OutwardQty = 0,
                    BalanceQty = inwardItem.Quantity - (_dbContext.OutwardDetails
                        .Where(detail => detail.Inward_Item_Id == inwardItem.Inward_Item_Id
                            && detail.DeletedAt == null
                            && (!excludeOutwardId.HasValue || detail.Outward_Id != excludeOutwardId.Value)
                            && _dbContext.Outward.Any(outward => outward.Outward_Id == detail.Outward_Id
                                && outward.DeletedAt == null))
                        .Select(detail => (decimal?)(detail.OutwardQty + (detail.ShortageQty ?? 0) + (detail.DamagedQty ?? 0)))
                        .Sum() ?? 0),
                    AvailableQty = inwardItem.Quantity - (_dbContext.OutwardDetails
                        .Where(detail => detail.Inward_Item_Id == inwardItem.Inward_Item_Id
                            && detail.DeletedAt == null
                            && (!excludeOutwardId.HasValue || detail.Outward_Id != excludeOutwardId.Value)
                            && _dbContext.Outward.Any(outward => outward.Outward_Id == detail.Outward_Id
                                && outward.DeletedAt == null))
                        .Select(detail => (decimal?)(detail.OutwardQty + (detail.ShortageQty ?? 0) + (detail.DamagedQty ?? 0)))
                        .Sum() ?? 0),
                    Item_Name = item.Item_Name,
                    Color_Name = color.Color_Name,
                    Size_Name = size.Size_Name,
                    Remarks = inwardItem.Remarks
                }).ToListAsync();
        }

        public async Task<OutwardDTO> Save(OutwardModel model)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var now = DateTime.UtcNow;
                if (model.Outward_Id == Guid.Empty)
                {
                    model.Outward_Id = Guid.NewGuid();
                }

                var details = model.Details ?? new List<OutwardDetailDTO>();
                await ValidateAvailableQuantities(model.Inward_Id, details, null);

                var outward = new OutwardDTO
                {
                    Outward_Id = model.Outward_Id,
                    OutwardNo = model.OutwardNo,
                    Inward_Id = model.Inward_Id,
                    OutwardDate = model.OutwardDate,
                    ProcessTypeID = model.ProcessTypeID,
                    Company_Id = model.Company_Id,
                    ExpectedReturnDate = model.ExpectedReturnDate,
                    DeliveryChallanNo = model.DeliveryChallanNo,
                    VehicleNo = model.VehicleNo,
                    Status = model.Status,
                    Remarks = model.Remarks,
                    CreatedBy = model.CreatedBy ?? string.Empty,
                    CreatedAt = model.CreatedAt ?? now
                };

                await _dbContext.Outward.AddAsync(outward);
                await _dbContext.SaveChangesAsync();
                await _dbContext.OutwardDetails.AddRangeAsync(details.Select(detail => CreateDetail(
                    detail, outward.Outward_Id, detail.Inward_ID, outward.CreatedBy, now)));
                await _dbContext.SaveChangesAsync();
                await transaction.CommitAsync();

                return await GetOutward(outward.Outward_Id);
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<OutwardDTO> Update(OutwardModel model)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var outward = await _dbContext.Outward.FirstOrDefaultAsync(item =>
                    item.Outward_Id == model.Outward_Id && item.DeletedAt == null);
                if (outward == null)
                {
                    throw new KeyNotFoundException("Outward record not found.");
                }

                var usedByInvoice = await (
                    from invoiceDetail in _dbContext.InvoiceDetails.AsNoTracking()
                    join invoice in _dbContext.InvoiceMaster.AsNoTracking() on invoiceDetail.Invoice_Id equals invoice.Invoice_Id
                    where invoice.DeletedDate == null && invoiceDetail.DeletedAt == null
                        && (invoiceDetail.Outward_ID == outward.Outward_Id
                            || _dbContext.OutwardDetails.Any(detail => detail.Outward_Id == outward.Outward_Id
                                && invoiceDetail.OutwardDetail_Id == detail.OutwardDetail_Id))
                    select invoiceDetail.Invoice_Id).AnyAsync();
                if (usedByInvoice)
                    throw new InvalidOperationException("This outward is already used by an invoice and cannot be updated.");

                var details = model.Details ?? new List<OutwardDetailDTO>();
                await ValidateAvailableQuantities(model.Inward_Id, details, outward.Outward_Id);

                var now = DateTime.UtcNow;
                outward.OutwardNo = model.OutwardNo;
                outward.Inward_Id = model.Inward_Id;
                outward.OutwardDate = model.OutwardDate;
                outward.ProcessTypeID = model.ProcessTypeID;
                outward.Company_Id = model.Company_Id;
                outward.ExpectedReturnDate = model.ExpectedReturnDate;
                outward.DeliveryChallanNo = model.DeliveryChallanNo;
                outward.VehicleNo = model.VehicleNo;
                outward.Status = model.Status;
                outward.Remarks = model.Remarks;
                outward.UpdatedBy = model.UpdatedBy;
                outward.UpdatedAt = now;

                var existingDetails = await _dbContext.OutwardDetails
                    .Where(detail => detail.Outward_Id == outward.Outward_Id && detail.DeletedAt == null)
                    .ToListAsync();
                var unmatchedDetails = existingDetails.ToList();
                var updatedBy = model.UpdatedBy ?? model.CreatedBy ?? string.Empty;

                foreach (var detail in details)
                {
                    var existingDetail = detail.OutwardDetailID > 0
                        ? unmatchedDetails.FirstOrDefault(existing =>
                            existing.OutwardDetailID == detail.OutwardDetailID)
                        : null;
                    existingDetail ??= detail.OutwardDetail_Id != Guid.Empty
                        ? unmatchedDetails.FirstOrDefault(existing =>
                            existing.OutwardDetail_Id == detail.OutwardDetail_Id)
                        : null;
                    existingDetail ??= unmatchedDetails.FirstOrDefault(existing =>
                        existing.Inward_Item_Id == detail.Inward_Item_Id);

                    if (existingDetail == null)
                    {
                        if (detail.OutwardDetailID > 0)
                            throw new ArgumentException("Outward detail does not match an existing row.");
                        await _dbContext.OutwardDetails.AddAsync(CreateDetail(
                            detail, outward.Outward_Id, detail.Inward_ID, updatedBy, now));
                        continue;
                    }

                    UpdateDetail(existingDetail, detail, detail.Inward_ID, updatedBy, now);
                    unmatchedDetails.Remove(existingDetail);
                }

                // PERMANENTLY DELETE REMOVED DETAILS
                if (unmatchedDetails.Count > 0)
                {
                    _dbContext.OutwardDetails.RemoveRange(unmatchedDetails);
                }

                await _dbContext.SaveChangesAsync();
                await transaction.CommitAsync();

                return await GetOutward(outward.Outward_Id);
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> Delete(Guid outwardId, string? deletedBy)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync();

            try
            {
                var outward = await _dbContext.Outward
                    .FirstOrDefaultAsync(x => x.Outward_Id == outwardId);

                if (outward == null)
                {
                    return false;
                }

                var details = await _dbContext.OutwardDetails
                    .Where(x => x.Outward_Id == outwardId)
                    .ToListAsync();

                if (details.Any())
                {
                    _dbContext.OutwardDetails.RemoveRange(details);
                    await _dbContext.SaveChangesAsync();
                }

                _dbContext.Outward.Remove(outward);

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

        private async Task ValidateAvailableQuantities(
            Guid inwardId,
            List<OutwardDetailDTO> details,
            Guid? excludeOutwardId)
        {
            if (details.Any(detail => detail.OutwardQty < 0 || (detail.ShortageQty ?? 0) < 0 || (detail.DamagedQty ?? 0) < 0))
            {
                throw new ArgumentException("Outward, shortage, and damaged quantities cannot be negative.");
            }

            foreach (var detail in details)
            {
                if (detail.Inward_ID == Guid.Empty) detail.Inward_ID = inwardId;
            }
            var inwardIds = details.Select(detail => detail.Inward_ID).Distinct().ToList();
            if (inwardId == Guid.Empty || !inwardIds.Contains(inwardId))
                throw new ArgumentException("The selected inward must be present in the outward details.");
            var pendingInwards = await _dbContext.InwardMaster.AsNoTracking()
                .Where(inward => inwardIds.Contains(inward.Inward_Id) && inward.AmendmentReviewRequired)
                .Select(inward => inward.Inward_Number).ToListAsync();
            if (pendingInwards.Count > 0)
                throw new ArgumentException($"Review amended inward entries before creating an outward: {string.Join(", ", pendingInwards)}.");
            var pendingOrders = await (
                from inward in _dbContext.InwardMaster.AsNoTracking()
                join order in _dbContext.JobOrderMaster.AsNoTracking()
                    on inward.JobOrder_Number!.Trim().ToLower() equals order.JobOrder_Number.Trim().ToLower()
                where inwardIds.Contains(inward.Inward_Id) && inward.DeletedAt == null
                    && order.DeletedAt == null && order.AmendmentReviewRequired
                select order.JobOrder_Number).Distinct().ToListAsync();
            if (pendingOrders.Count > 0)
                throw new ArgumentException($"Review amended Job Orders before creating an outward: {string.Join(", ", pendingOrders)}.");
            if (inwardIds.Count > 1)
            {
                var inwards = await _dbContext.InwardMaster.AsNoTracking()
                    .Where(inward => inwardIds.Contains(inward.Inward_Id) && inward.DeletedAt == null)
                    .ToListAsync();
                if (inwards.Count != inwardIds.Count || inwards.Any(inward => inward.Supplier_Id == Guid.Empty)
                    || inwards.Select(inward => inward.Supplier_Id).Distinct().Count() != 1)
                    throw new ArgumentException("Selected inwards must have the same supplier.");
                var numbers = inwards.Select(inward => inward.JobOrder_Number).Where(number => !string.IsNullOrWhiteSpace(number)).Distinct().ToList();
                var orders = await _dbContext.JobOrderMaster.AsNoTracking()
                    .Where(order => order.DeletedAt == null && numbers.Contains(order.JobOrder_Number))
                    .Select(order => new { order.JobOrder_Number, order.Company_Id }).ToListAsync();
                if (inwards.Any(inward => string.IsNullOrWhiteSpace(inward.JobOrder_Number)
                    || orders.Count(order => order.JobOrder_Number == inward.JobOrder_Number) != 1)
                    || orders.Select(order => order.Company_Id).Distinct().Count() != 1)
                    throw new ArgumentException("Selected inwards must have the same verified company.");
            }
            var requested = details
                .GroupBy(detail => detail.Inward_Item_Id)
                .ToDictionary(group => group.Key, group => group.Sum(detail => detail.OutwardQty + (detail.ShortageQty ?? 0) + (detail.DamagedQty ?? 0)));
            var itemIds = requested.Keys.ToList();
            var inwardItems = await _dbContext.InwardItems.AsNoTracking()
                .Where(item => inwardIds.Contains(item.Inward_Id) && itemIds.Contains(item.Inward_Item_Id))
                .ToDictionaryAsync(item => item.Inward_Item_Id);

            if (inwardItems.Count != itemIds.Count)
            {
                throw new ArgumentException("One or more outward lines do not belong to the selected inward.");
            }
            if (details.Any(detail => inwardItems[detail.Inward_Item_Id].Inward_Id != detail.Inward_ID))
                throw new ArgumentException("One or more outward lines do not belong to their selected inward.");

            var priorOutwards = await (
                from detail in _dbContext.OutwardDetails.AsNoTracking()
                join outward in _dbContext.Outward.AsNoTracking() on detail.Outward_Id equals outward.Outward_Id
                where itemIds.Contains(detail.Inward_Item_Id)
                    && detail.DeletedAt == null
                    && outward.DeletedAt == null
                    && (!excludeOutwardId.HasValue || outward.Outward_Id != excludeOutwardId.Value)
                group detail by detail.Inward_Item_Id into allocations
                select new
                {
                    InwardItemId = allocations.Key,
                    Quantity = allocations.Sum(detail => detail.OutwardQty + (detail.ShortageQty ?? 0) + (detail.DamagedQty ?? 0))
                }).ToDictionaryAsync(allocation => allocation.InwardItemId, allocation => allocation.Quantity);

            foreach (var (itemId, quantity) in requested)
            {
                var alreadyOutward = priorOutwards.GetValueOrDefault(itemId);
                if (quantity < 0 || quantity + alreadyOutward > inwardItems[itemId].Quantity)
                {
                    throw new ArgumentException("Outward, shortage, and damaged quantities cannot exceed the available inward balance.");
                }

                var sourceItem = inwardItems[itemId];
                foreach (var detail in details.Where(detail => detail.Inward_Item_Id == itemId))
                {
                    detail.InwardQty = sourceItem.Quantity;
                    detail.Item_ID = sourceItem.Item_Id;
                    detail.Color_ID = sourceItem.Color_Id;
                    detail.Size_ID = sourceItem.Size_Id;
                }
            }
        }

        private static OutwardDetailDTO CreateDetail(
            OutwardDetailDTO detail,
            Guid outwardId,
            Guid inwardId,
            string createdBy,
            DateTime now)
        {
            return new OutwardDetailDTO
            {
                OutwardDetail_Id = Guid.NewGuid(),
                Outward_Id = outwardId,
                Inward_ID = inwardId,
                Inward_Item_Id = detail.Inward_Item_Id,
                Item_ID = detail.Item_ID,
                Color_ID = detail.Color_ID,
                Size_ID = detail.Size_ID,
                InwardQty = detail.InwardQty,
                OutwardQty = detail.OutwardQty,
                ExcessQty = detail.ExcessQty ?? 0,
                ShortageQty = detail.ShortageQty ?? 0,
                DamagedQty = detail.DamagedQty ?? 0,
                Remarks = detail.Remarks,
                CreatedBy = createdBy,
                CreatedAt = now
            };
        }

        private static void UpdateDetail(
            OutwardDetailDTO existingDetail,
            OutwardDetailDTO detail,
            Guid inwardId,
            string updatedBy,
            DateTime now)
        {
            existingDetail.Inward_ID = inwardId;
            existingDetail.Inward_Item_Id = detail.Inward_Item_Id;
            existingDetail.Item_ID = detail.Item_ID;
            existingDetail.Color_ID = detail.Color_ID;
            existingDetail.Size_ID = detail.Size_ID;
            existingDetail.InwardQty = detail.InwardQty;
            existingDetail.OutwardQty = detail.OutwardQty;
            existingDetail.ExcessQty = detail.ExcessQty ?? 0;
            existingDetail.ShortageQty = detail.ShortageQty ?? 0;
            existingDetail.DamagedQty = detail.DamagedQty ?? 0;
            existingDetail.Remarks = detail.Remarks;
            existingDetail.UpdatedBy = updatedBy;
            existingDetail.UpdatedAt = now;
        }
    }
}