using System.Data;
using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Repository.Data;
using Erp.Repository.Interfaces.Purchase;
using Microsoft.EntityFrameworkCore;

namespace Erp.Repository.Implementation.Purchase
{
    public class InternalMemoReturnRepository(AppDBContext db) : IInternalMemoReturnRepository
    {
        public Task<string> GenerateNumber() => GenerateNumber(false);

        private async Task<string> GenerateNumber(bool lockForSave)
        {
            var today = DateTime.Today;
            var year = today.Month <= 3 ? today.Year - 1 : today.Year;
            var configuredPrefix = await DocumentNumberGenerator.GetPrefix(db, nameof(Utility.Costants.InternalMemoReturn));
            var prefix = $"{configuredPrefix}-{year}-";
            var pattern = prefix + "%";
            var rows = lockForSave
                ? db.InternalMemoReturnMaster.FromSqlInterpolated(
                    $"SELECT * FROM dbo.InternalMemoReturn_Master WITH (UPDLOCK, HOLDLOCK) WHERE InternalMemoReturn_Number LIKE {pattern}")
                : db.InternalMemoReturnMaster.AsNoTracking().Where(x => x.InternalMemoReturn_Number.StartsWith(prefix));
            var last = await rows.OrderByDescending(x => x.InternalMemoReturn_Number)
                .Select(x => x.InternalMemoReturn_Number).FirstOrDefaultAsync();
            var sequence = last == null ? 0 : int.Parse(last[prefix.Length..]);
            if (sequence >= 99999) throw new ArgumentException("Return number limit reached for this financial year.");
            return $"{prefix}{sequence + 1:D5}";
        }

        public Task<List<InternalMemoReturnListDTO>> List() =>
            (from memo in db.InternalMemoReturnMaster.AsNoTracking()
             join company in db.Company.AsNoTracking() on memo.Company_Id equals (int?)company.Id into companies
             from company in companies.DefaultIfEmpty()
             where !memo.IsDeleted
             orderby memo.Id descending
             select new InternalMemoReturnListDTO
             {
                 InternalMemoReturn_Id = memo.InternalMemoReturn_Id,
                 InternalMemoReturn_Number = memo.InternalMemoReturn_Number,
                 InternalMemoReturn_Date = memo.InternalMemoReturn_Date,
                 Reference_Number = memo.Reference_Number,
                 Unit_Or_Other = memo.Unit_Or_Other,
                 Company_Name = company == null ? null : company.Company_Name
             }).ToListAsync();

        public async Task<InternalMemoReturnModel?> Get(Guid id)
        {
            var master = await db.InternalMemoReturnMaster.AsNoTracking()
                .FirstOrDefaultAsync(x => x.InternalMemoReturn_Id == id && !x.IsDeleted);
            if (master == null) return null;
            var details = await db.InternalMemoReturnDetails.AsNoTracking()
                .Where(x => x.InternalMemoReturn_Id == id).OrderBy(x => x.Id).ToListAsync();
            return new InternalMemoReturnModel { Master = master, Details = details };
        }

        public async Task<InternalMemoReturnModel> Create(InternalMemoReturnModel model, string username)
        {
            var userId = await db.Users.AsNoTracking().Where(x => x.User_Name == username)
                .Select(x => (int?)x.Id).FirstOrDefaultAsync();
            if (userId == null) throw new UnauthorizedAccessException("User not found.");
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            await ValidateNewReturn(model);
            var now = DateTime.UtcNow;
            var master = model.Master!;
            master.Id = 0;
            master.InternalMemoReturn_Id = Guid.NewGuid();
            master.InternalMemoReturn_Number = await GenerateNumber(true);
            master.CreatedBy = userId;
            master.CreatedAt = now;
            master.UpdatedBy = null;
            master.UpdatedAt = null;
            master.IsActive = true;
            master.IsDeleted = false;
            db.InternalMemoReturnMaster.Add(master);
            await db.SaveChangesAsync();
            foreach (var detail in model.Details!)
            {
                detail.Id = 0;
                detail.InternalMemoReturn_Details_Id = Guid.NewGuid();
                detail.InternalMemoReturn_Id = master.InternalMemoReturn_Id;
                detail.CreatedBy = username;
                detail.CreatedAt = now;
                detail.UpdatedBy = null;
                detail.UpdatedAt = null;
                db.InternalMemoReturnDetails.Add(detail);
            }
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return model;
        }

        public async Task<bool> Update(Guid id, InternalMemoReturnModel model, string username)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var master = await db.InternalMemoReturnMaster
                .FromSqlInterpolated($"SELECT * FROM dbo.InternalMemoReturn_Master WITH (UPDLOCK, HOLDLOCK) WHERE InternalMemoReturn_Id = {id}")
                .FirstOrDefaultAsync(x => !x.IsDeleted);
            if (master == null) return false;
            var existing = await db.InternalMemoReturnDetails.Where(x => x.InternalMemoReturn_Id == id).ToListAsync();
            var details = model.Details!;
            var incoming = details.Where(x => x.InternalMemoReturn_Details_Id != Guid.Empty)
                .Select(x => x.InternalMemoReturn_Details_Id).ToList();
            if (incoming.Count != incoming.Distinct().Count() ||
                incoming.Any(x => existing.All(y => y.InternalMemoReturn_Details_Id != x)))
                throw new ArgumentException("Invalid return detail identifiers.");
            var source = model.Master!;
            if (source.InternalMemo_Id != master.InternalMemo_Id)
                throw new ArgumentException("The original internal memo cannot be changed after saving.");
            if (master.InternalMemo_Id != null)
            {
                if (source.Supplier_Id != master.Supplier_Id)
                    throw new ArgumentException("The supplier cannot be changed on a linked return.");
                foreach (var detail in details)
                {
                    var original = existing.FirstOrDefault(x => x.InternalMemoReturn_Details_Id == detail.InternalMemoReturn_Details_Id);
                    if (original == null || detail.InternalMemo_Id != original.InternalMemo_Id ||
                        detail.InternalMemo_Details_Id != original.InternalMemo_Details_Id ||
                        detail.Item_Id != original.Item_Id || detail.Color_Id != original.Color_Id ||
                        detail.Size_Id != original.Size_Id || detail.UOM_Id != original.UOM_Id)
                        throw new ArgumentException("Return items must match the saved internal memo items.");
                }
            }
            var now = DateTime.UtcNow;
            master.InternalMemoReturn_Date = source.InternalMemoReturn_Date;
            master.Reference_Number = source.Reference_Number;
            master.Reference_Date = source.Reference_Date;
            master.Company_Id = source.Company_Id;
            master.Supplier_Id = source.Supplier_Id;
            master.Unit_Or_Other = source.Unit_Or_Other;
            master.Memo_Type = source.Memo_Type;
            master.Remarks = source.Remarks;
            master.Vehicle_No = source.Vehicle_No;
            master.UpdatedBy = username;
            master.UpdatedAt = now;
            db.InternalMemoReturnDetails.RemoveRange(existing.Where(x => !incoming.Contains(x.InternalMemoReturn_Details_Id)));
            foreach (var detail in details)
            {
                var target = existing.FirstOrDefault(x => x.InternalMemoReturn_Details_Id == detail.InternalMemoReturn_Details_Id);
                if (target == null)
                {
                    target = new InternalMemoReturnDetailDTO
                    {
                        InternalMemoReturn_Details_Id = Guid.NewGuid(), InternalMemoReturn_Id = id,
                        CreatedBy = username, CreatedAt = now
                    };
                    db.InternalMemoReturnDetails.Add(target);
                }
                else { target.UpdatedBy = username; target.UpdatedAt = now; }
                target.Item_Id = detail.Item_Id;
                target.Color_Id = detail.Color_Id;
                target.Size_Id = detail.Size_Id;
                target.UOM_Id = detail.UOM_Id;
                target.Quantity = detail.Quantity;
                target.Closed = detail.Closed;
            }
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return true;
        }

        public async Task<bool> Delete(Guid id)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var master = await db.InternalMemoReturnMaster
                .FromSqlInterpolated($"SELECT * FROM dbo.InternalMemoReturn_Master WITH (UPDLOCK, HOLDLOCK) WHERE InternalMemoReturn_Id = {id}")
                .FirstOrDefaultAsync(x => !x.IsDeleted);
            if (master == null) return false;
            var details = await db.InternalMemoReturnDetails.Where(x => x.InternalMemoReturn_Id == id).ToListAsync();
            db.InternalMemoReturnDetails.RemoveRange(details);
            db.InternalMemoReturnMaster.Remove(master);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return true;
        }

        private async Task ValidateNewReturn(InternalMemoReturnModel model)
        {
            var master = model.Master!;
            if (master.InternalMemo_Id == null || master.InternalMemo_Id == Guid.Empty)
                throw new ArgumentException("Select an internal memo for this return.");
            var memo = await db.InternalMemoMaster.AsNoTracking()
                .FirstOrDefaultAsync(x => x.InternalMemo_Id == master.InternalMemo_Id && !x.IsDeleted);
            if (memo == null || memo.Return_Or_No != "Y" || memo.Supplier_Id != master.Supplier_Id)
                throw new ArgumentException("The selected internal memo must belong to the supplier and be marked for return.");
            var originals = await db.InternalMemoDetails.AsNoTracking()
                .Where(x => x.InternalMemo_Id == master.InternalMemo_Id).ToListAsync();
            var details = model.Details!;
            if (details.Any(x => x.InternalMemo_Id != master.InternalMemo_Id || x.InternalMemo_Details_Id == null ||
                x.InternalMemo_Details_Id == Guid.Empty) ||
                details.Select(x => x.InternalMemo_Details_Id).Distinct().Count() != details.Count)
                throw new ArgumentException("Each return item must reference a different item on the selected internal memo.");
            foreach (var detail in details)
            {
                var original = originals.FirstOrDefault(x => x.InternalMemo_Details_Id == detail.InternalMemo_Details_Id);
                if (original == null || original.Item_Id != detail.Item_Id || original.Color_Id != detail.Color_Id ||
                    original.Size_Id != detail.Size_Id || original.UOM_Id != detail.UOM_Id)
                    throw new ArgumentException("Return items must match the selected internal memo.");
            }
        }
    }
}
