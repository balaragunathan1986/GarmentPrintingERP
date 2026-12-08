using System.Data;
using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Repository.Data;
using Erp.Repository.Interfaces.Purchase;
using Microsoft.EntityFrameworkCore;

namespace Erp.Repository.Implementation.Purchase
{
    public class InternalMemoRepository(AppDBContext db) : IInternalMemoRepository
    {
        public Task<string> GenerateNumber() => GenerateNumber(lockForSave: false);

        private readonly AppDBContext _dbContext;



        private async Task<string> GenerateNumber(bool lockForSave)
        {
            var today = DateTime.Today;
            var year = today.Month <= 3 ? today.Year - 1 : today.Year;
            var prefix = $"IM-{year}-";
            var pattern = prefix + "%";
            var memos = lockForSave
                ? db.InternalMemoMaster.FromSqlInterpolated(
                    $"SELECT * FROM dbo.InternalMemo_Master WITH (UPDLOCK, HOLDLOCK) WHERE InternalMemo_Number LIKE {pattern}")
                : db.InternalMemoMaster.AsNoTracking().Where(x => x.InternalMemo_Number.StartsWith(prefix));
            var last = await memos.OrderByDescending(x => x.InternalMemo_Number)
                .Select(x => x.InternalMemo_Number).FirstOrDefaultAsync();
            var sequence = last == null ? 0 : int.Parse(last[prefix.Length..]);
            if (sequence >= 99999) throw new ArgumentException("Memo number limit reached for this financial year.");
            return $"{prefix}{sequence + 1:D5}";
        }

        public Task<List<InternalMemoListDTO>> GetMemos()
        {
            return (from memo in db.InternalMemoMaster.AsNoTracking()
                    join company in db.Company.AsNoTracking() on memo.Company_Id equals (int?)company.Id into companies
                    from company in companies.DefaultIfEmpty()
                    where !memo.IsDeleted
                    orderby memo.Id descending
                    select new InternalMemoListDTO
                    {
                        InternalMemo_Id = memo.InternalMemo_Id,
                        InternalMemo_Number = memo.InternalMemo_Number,
                        InternalMemo_Date = memo.InternalMemo_Date,
                        Reference_Number = memo.Reference_Number,
                        Unit_Or_Other = memo.Unit_Or_Other,
                        Return_Or_No = memo.Return_Or_No,
                        Company_Name = company == null ? null : company.Company_Name,
                        Supplier_Id = memo.Supplier_Id
                    }).ToListAsync();
        }

        public async Task<InternalMemoModel?> GetMemo(Guid id)
        {
            var master = await db.InternalMemoMaster.AsNoTracking()
                .FirstOrDefaultAsync(x => x.InternalMemo_Id == id && !x.IsDeleted);
            if (master == null) return null;

            var details = await db.InternalMemoDetails.AsNoTracking()
                .Where(x => x.InternalMemo_Id == id).OrderBy(x => x.Id).ToListAsync();
            return new InternalMemoModel { Master = master, Details = details };
        }

        public async Task<InternalMemoModel> Save(InternalMemoModel model, string username)
        {
            var userId = await db.Users.AsNoTracking().Where(x => x.User_Name == username)
                .Select(x => (int?)x.Id).FirstOrDefaultAsync();
            if (userId == null) throw new UnauthorizedAccessException("User not found.");

            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var now = DateTime.UtcNow;
            var number = await GenerateNumber(lockForSave: true);

            var master = model.Master!;
            master.Id = 0;
            master.InternalMemo_Id = Guid.NewGuid();
            master.InternalMemo_Number = number;
            master.Vehicle_No ??= "";
            if (master.Return_Or_No != "Y") master.Return_Date = null;
            master.CreatedBy = userId;
            master.CreatedAt = now;
            master.UpdatedBy = null;
            master.UpdatedAt = null;
            master.IsActive = true;
            master.IsDeleted = false;
            master.Supplier_Id ??= null;
            db.InternalMemoMaster.Add(master);
            await db.SaveChangesAsync();

            foreach (var detail in model.Details!)
            {
                detail.Id = 0;
                detail.InternalMemo_Details_Id = Guid.NewGuid();
                detail.InternalMemo_Id = master.InternalMemo_Id;
                detail.CreatedBy = username;
                detail.CreatedAt = now;
                detail.UpdatedBy = null;
                detail.UpdatedAt = null;
                db.InternalMemoDetails.Add(detail);
            }
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return model;
        }

        public async Task<bool> Update(Guid id, InternalMemoModel model, string username)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var master = await db.InternalMemoMaster
                .FromSqlInterpolated($"SELECT * FROM dbo.InternalMemo_Master WITH (UPDLOCK, HOLDLOCK) WHERE InternalMemo_Id = {id}")
                .FirstOrDefaultAsync(x => !x.IsDeleted);
            if (master == null) return false;

            var existing = await db.InternalMemoDetails.Where(x => x.InternalMemo_Id == id).ToListAsync();
            var details = model.Details!;
            var incomingIds = details.Where(x => x.InternalMemo_Details_Id != Guid.Empty)
                .Select(x => x.InternalMemo_Details_Id).ToList();
            if (incomingIds.Count != incomingIds.Distinct().Count()
                || incomingIds.Any(x => existing.All(y => y.InternalMemo_Details_Id != x)))
                throw new ArgumentException("Invalid memo detail identifiers.");
            var removedIds = existing.Where(x => !incomingIds.Contains(x.InternalMemo_Details_Id))
                .Select(x => x.InternalMemo_Details_Id).ToList();
            if (removedIds.Count > 0 && await db.InternalMemoReturnDetails
                .AnyAsync(x => x.InternalMemo_Details_Id != null && removedIds.Contains(x.InternalMemo_Details_Id.Value)))
                throw new ArgumentException("Items referenced by a memo return cannot be removed.");

            var source = model.Master!;
            var now = DateTime.UtcNow;
            master.InternalMemo_Date = source.InternalMemo_Date;
            master.Reference_Number = source.Reference_Number;
            master.Reference_Date = source.Reference_Date;
            master.Company_Id = source.Company_Id;
            master.Unit_Or_Other = source.Unit_Or_Other;
            master.Remarks = source.Remarks;
            master.Vehicle_No = source.Vehicle_No ?? "";
            master.Return_Or_No = source.Return_Or_No;
            master.Return_Date = source.Return_Or_No == "Y" ? source.Return_Date : null;
            master.Requester_Id = source.Requester_Id;
            master.UpdatedBy = username;
            master.UpdatedAt = now;
            master.Supplier_Id = source.Supplier_Id ?? null;

            db.InternalMemoDetails.RemoveRange(existing.Where(x => !incomingIds.Contains(x.InternalMemo_Details_Id)));
            foreach (var detail in details)
            {
                var target = existing.FirstOrDefault(x => x.InternalMemo_Details_Id == detail.InternalMemo_Details_Id);
                if (target == null)
                {
                    target = new InternalMemoDetailDTO
                    {
                        InternalMemo_Details_Id = Guid.NewGuid(), InternalMemo_Id = id,
                        CreatedBy = username, CreatedAt = now
                    };
                    db.InternalMemoDetails.Add(target);
                }
                else
                {
                    target.UpdatedBy = username;
                    target.UpdatedAt = now;
                }
                target.Item_Id = detail.Item_Id;
                target.Color_Id = detail.Color_Id;
                target.Size_Id = detail.Size_Id;
                target.UOM_Id = detail.UOM_Id;
                target.Quantity = detail.Quantity;
                target.Item_Remarks = detail.Item_Remarks;
            }
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return true;
        }


        public async Task<bool> Delete(Guid id, string username)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            try
            {
                var memo = await db.InternalMemoMaster
                    .FromSqlInterpolated($"SELECT * FROM dbo.InternalMemo_Master WITH (UPDLOCK, HOLDLOCK) WHERE InternalMemo_Id = {id}")
                    .FirstOrDefaultAsync();

                if (memo == null)
                    return false;
                if (await db.InternalMemoReturnMaster.AnyAsync(x => x.InternalMemo_Id == id) ||
                    await db.InternalMemoReturnDetails.AnyAsync(x => x.InternalMemo_Id == id ||
                        db.InternalMemoDetails.Any(detail => detail.InternalMemo_Id == id &&
                            detail.InternalMemo_Details_Id == x.InternalMemo_Details_Id)))
                    throw new ArgumentException("An internal memo referenced by a return cannot be deleted.");

                // Delete Internal Memo Details first
                var details = await db.InternalMemoDetails
                    .Where(x => x.InternalMemo_Id == memo.InternalMemo_Id)
                    .ToListAsync();

                if (details.Any())
                {
                    db.InternalMemoDetails.RemoveRange(details);
                }

                // Delete Internal Memo Master
                db.InternalMemoMaster.Remove(memo);

                await db.SaveChangesAsync();

                await transaction.CommitAsync();

                return true;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

    }
}
