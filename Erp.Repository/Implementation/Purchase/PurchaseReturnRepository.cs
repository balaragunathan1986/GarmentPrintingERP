using System.Data;
using Erp.Domain.DTO;
using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Repository.Data;
using Microsoft.EntityFrameworkCore;

namespace Erp.Repository.Implementation.Purchase
{
    public class PurchaseReturnRepository(AppDBContext db)
    {
        public Task<string> GenerateNumber() => DocumentNumberGenerator.Generate(db, nameof(Utility.Costants.PurchaseReturn),
            db.PurchaseReturnMaster.Select(x => x.Return_No));

        public Task<List<PurchaseReturnMasterDTO>> List() =>
            (from item in db.PurchaseReturnMaster.AsNoTracking()
             join receipt in db.PurchaseReceiptMaster.AsNoTracking() on item.PurchaseReceipt_Id equals receipt.PurchaseReceipt_Id
             join company in db.Company.AsNoTracking() on item.Company_Id equals company.Company_Id
             join supplier in db.Supplier.AsNoTracking() on item.Supplier_Id equals supplier.Supplier_Id
             where item.DeletedAt == null
             orderby item.Id descending
             select new PurchaseReturnMasterDTO {
                 Id = item.Id, PurchaseReturn_Id = item.PurchaseReturn_Id, Return_No = item.Return_No,
                 Return_Date = item.Return_Date, Company_Id = item.Company_Id, Supplier_Id = item.Supplier_Id,
                 PurchaseReceipt_Id = item.PurchaseReceipt_Id, Reference_No = item.Reference_No,
                 Sub_Total = item.Sub_Total, Net_Amount = item.Net_Amount, Return_Reason = item.Return_Reason,
                 Remarks = item.Remarks, IsApproved = item.IsApproved, IsCancelled = item.IsCancelled,
                 Receipt_No = receipt.Receipt_No, Company_Name = company.Company_Name, Supplier_Name = supplier.Supplier_Name
             }).ToListAsync();

        public async Task<PurchaseReturnViewModel?> Get(Guid id)
        {
            var master = await db.PurchaseReturnMaster.AsNoTracking()
                .FirstOrDefaultAsync(x => x.PurchaseReturn_Id == id && x.DeletedAt == null);
            if (master == null) return null;
            var details = await db.PurchaseReturnDetails.AsNoTracking()
                .Where(x => x.PurchaseReturn_Id == id && x.DeletedAt == null).OrderBy(x => x.Id).ToListAsync();
            var charges = await db.PurchaseReturnCharges.AsNoTracking()
                .Where(x => x.PurchaseReturn_Id == id && x.DeletedAt == null).OrderBy(x => x.Id).ToListAsync();
            return new PurchaseReturnViewModel { Master = master, Details = details, Charges = charges };
        }

        public async Task<List<ReturnableReceiptItem>> GetItems(Guid receiptId, Guid? excludeReturnId)
        {
            var receiptMaster = await db.PurchaseReceiptMaster.AsNoTracking()
                .Where(x => x.PurchaseReceipt_Id == receiptId && x.DeletedAt == null && !x.IsCancelled)
                .Select(x => new { x.Receipt_No, x.Company_Id, x.Supplier_Id })
                .FirstOrDefaultAsync() ?? throw new ArgumentException("Purchase receipt not found or cancelled.");
            if (receiptMaster.Receipt_No.Length < 3)
                throw new ArgumentException("Invalid receipt number.");
            var rejectedStockNo = "RG" + receiptMaster.Receipt_No.Substring(2);
            var itemRows = await (
                from receipt in db.PurchaseReceiptDetails.AsNoTracking()
                join purchase in db.PurchaseDetails.AsNoTracking() on receipt.Purchase_Detail_Id equals purchase.Purchase_Detail_Id
                join order in db.PurchaseMaster.AsNoTracking() on purchase.Purchase_Id equals order.Purchase_Id
                join item in db.Item.AsNoTracking() on purchase.Item_Id equals item.Item_Id
                where receipt.PurchaseReceipt_Id == receiptId && receipt.DeletedAt == null
                orderby receipt.Id
                select new {
                    purchase.Item_Id, purchase.Color_Id, purchase.Size_Id, Uom_Id = purchase.UOM_Id ?? item.Uom_Id,
                    Item = new ReturnableReceiptItem {
                        PurchaseReceipt_Detail_Id = receipt.PurchaseReceipt_Detail_Id,
                        Purchase_No = order.Purchase_No, Item_Name = item.Item_Name, Rate = receipt.Rate,
                        Accepted_Qty = receipt.Accepted_Qty, Rejected_Qty = receipt.Rejected_Qty
                    }
                }).ToListAsync();
            var stockRows = await db.StockDetails.AsNoTracking()
                .Where(x => (x.StockNo == receiptMaster.Receipt_No || x.StockNo == rejectedStockNo)
                    && x.Company_Id == receiptMaster.Company_Id
                    && x.SupplierId == receiptMaster.Supplier_Id && x.IsActive && !x.IsDeleted)
                .OrderBy(x => x.Id)
                .Select(x => new StockDetailDTO { Stock_Id = x.Stock_Id, ItemId = x.ItemId, ColorId = x.ColorId, SizeId = x.SizeId, Uom_Id = x.Uom_Id })
                .ToListAsync();
            var previous = await (
                from detail in db.PurchaseReturnDetails.AsNoTracking()
                join master in db.PurchaseReturnMaster.AsNoTracking() on detail.PurchaseReturn_Id equals master.PurchaseReturn_Id
                where master.PurchaseReceipt_Id == receiptId && master.DeletedAt == null && !master.IsCancelled
                    && detail.DeletedAt == null && (!excludeReturnId.HasValue || master.PurchaseReturn_Id != excludeReturnId.Value)
                group detail by new { detail.PurchaseReceipt_Detail_Id, detail.Return_Type } into groupItems
                select new { groupItems.Key.PurchaseReceipt_Detail_Id, groupItems.Key.Return_Type, Qty = groupItems.Sum(x => x.Return_Qty) }
            ).ToListAsync();
            foreach (var row in itemRows)
            {
                var item = row.Item;
                item.Accepted_Available = item.Accepted_Qty - previous.Where(x => x.PurchaseReceipt_Detail_Id == item.PurchaseReceipt_Detail_Id && x.Return_Type == "Accepted").Sum(x => x.Qty);
                item.Rejected_Available = item.Rejected_Qty - previous.Where(x => x.PurchaseReceipt_Detail_Id == item.PurchaseReceipt_Detail_Id && x.Return_Type == "Rejected").Sum(x => x.Qty);
                item.Stock_Ids = MatchingStock(stockRows, null, row.Item_Id, row.Color_Id, row.Size_Id, row.Uom_Id)
                    .Select(x => x.Stock_Id)
                    .ToList();
            }
            return itemRows.Select(x => x.Item).ToList();
        }

        public async Task<PurchaseReturnViewModel> Save(PurchaseReturnViewModel model, string user, bool edit)
        {
            Validate(model);
            var source = model.Master!;
            var now = DateTime.UtcNow;
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var receipt = await db.PurchaseReceiptMaster.FromSqlRaw("SELECT * FROM dbo.PurchaseReceipt_Master WITH (UPDLOCK, HOLDLOCK)")
                .FirstOrDefaultAsync(x => x.PurchaseReceipt_Id == source.PurchaseReceipt_Id && x.DeletedAt == null && !x.IsCancelled)
                ?? throw new ArgumentException("Purchase receipt not found or cancelled.");
            if (receipt.Receipt_No.Length < 3)
                throw new ArgumentException("Invalid receipt number.");
            var rejectedStockNo = "RG" + receipt.Receipt_No.Substring(2);
            PurchaseReturnMasterDTO master;
            if (edit)
            {
                master = await db.PurchaseReturnMaster.FromSqlRaw("SELECT * FROM dbo.PurchaseReturn_Master WITH (UPDLOCK, HOLDLOCK)")
                    .FirstOrDefaultAsync(x => x.PurchaseReturn_Id == source.PurchaseReturn_Id && x.DeletedAt == null)
                    ?? throw new KeyNotFoundException("Purchase return not found.");
                if (master.IsApproved || master.IsCancelled) throw new ArgumentException("Approved or cancelled returns cannot be edited.");
                if (!master.UsesAllocationAccounting) throw new ArgumentException("This return uses legacy accounting and cannot be edited until it is reconciled.");
                if (master.PurchaseReceipt_Id != source.PurchaseReceipt_Id) throw new ArgumentException("The purchase receipt cannot be changed.");
                var receiptPurchaseDetailIds = await db.PurchaseReceiptDetails
                    .Where(x => x.PurchaseReceipt_Id == receipt.PurchaseReceipt_Id && x.DeletedAt == null)
                    .Select(x => x.Purchase_Detail_Id)
                    .Distinct()
                    .ToListAsync();
                var receiptPurchases = await db.PurchaseDetails
                    .FromSqlRaw("SELECT * FROM dbo.Purchase_Detail WITH (UPDLOCK, HOLDLOCK)")
                    .Where(x => receiptPurchaseDetailIds.Contains(x.Purchase_Detail_Id) && x.DeletedAt == null)
                    .ToListAsync();
                if (receiptPurchases.Count != receiptPurchaseDetailIds.Count)
                    throw new ArgumentException("A linked purchase item is unavailable.");
                await PurchaseReceiptBalance.Update(db, receiptPurchases);
                await Reverse(master.PurchaseReturn_Id, user, now, retireDetails: true);
                master.UpdatedBy = user;
                master.UpdatedAt = now;
                await db.SaveChangesAsync();
                await PurchaseReceiptBalance.Update(db, receiptPurchases);
            }
            else
            {
                master = new PurchaseReturnMasterDTO {
                    PurchaseReturn_Id = Guid.NewGuid(), Return_No = await GenerateNumber(),
                    PurchaseReceipt_Id = source.PurchaseReceipt_Id, UsesAllocationAccounting = true, CreatedBy = user, CreatedAt = now
                };
                db.PurchaseReturnMaster.Add(master);
            }

            if (!edit)
            {
                master.Company_Id = receipt.Company_Id;
                master.Supplier_Id = receipt.Supplier_Id;
                master.Return_Date = source.Return_Date;
                await db.SaveChangesAsync();
            }
            var available = await GetItems(receipt.PurchaseReceipt_Id, edit ? master.PurchaseReturn_Id : null);
            var selected = model.Details.Select(x => x.PurchaseReceipt_Detail_Id).Distinct().ToList();
            var receiptDetails = await db.PurchaseReceiptDetails.Where(x => selected.Contains(x.PurchaseReceipt_Detail_Id) && x.PurchaseReceipt_Id == receipt.PurchaseReceipt_Id && x.DeletedAt == null).ToListAsync();
            if (receiptDetails.Count != selected.Count) throw new ArgumentException("All return items must belong to the selected receipt.");
            var purchaseIds = receiptDetails.Select(x => x.Purchase_Detail_Id).Distinct().ToList();
            var purchases = await db.PurchaseDetails.FromSqlRaw("SELECT * FROM dbo.Purchase_Detail WITH (UPDLOCK, HOLDLOCK)")
                .Where(x => purchaseIds.Contains(x.Purchase_Detail_Id) && x.DeletedAt == null).ToDictionaryAsync(x => x.Purchase_Detail_Id);
            if (purchases.Count != purchaseIds.Count) throw new ArgumentException("A linked purchase item is unavailable.");
            await EnsureNoLegacyReturns(db, purchases.Values.Select(x => x.Purchase_Id).Distinct().ToList());
            if (!edit)
                await PurchaseReceiptBalance.Update(db, purchases.Values.ToList());
            var netReceivedByPurchase = await PurchaseReceiptBalance.GetNetReceivedQuantities(
                db,
                purchases.Keys.ToList());
            var itemIds = purchases.Values.Select(x => x.Item_Id).Distinct().ToList();
            var itemUoms = await db.Item.Where(x => itemIds.Contains(x.Item_Id)).ToDictionaryAsync(x => x.Item_Id, x => x.Uom_Id);
            var stockRows = await db.StockDetails.FromSqlRaw("SELECT * FROM dbo.StockDetail WITH (UPDLOCK, HOLDLOCK)")
                .Where(x => (x.StockNo == receipt.Receipt_No || x.StockNo == rejectedStockNo)
                    && x.Company_Id == receipt.Company_Id
                    && x.SupplierId == receipt.Supplier_Id && x.IsActive && !x.IsDeleted)
                .OrderBy(x => x.Id).ToListAsync();

            foreach (var line in model.Details)
            {
                var item = available.Single(x => x.PurchaseReceipt_Detail_Id == line.PurchaseReceipt_Detail_Id);
                var limit = line.Return_Type == "Accepted" ? item.Accepted_Available : item.Rejected_Available;
                if (line.Return_Qty > limit)
                    throw new ArgumentException($"{item.Item_Name}: return quantity exceeds the available {line.Return_Type.ToLowerInvariant()} quantity.");
                var receiptDetail = receiptDetails.Single(x => x.PurchaseReceipt_Detail_Id == line.PurchaseReceipt_Detail_Id);
                var purchase = purchases[receiptDetail.Purchase_Detail_Id];
                var stockNo = line.Return_Type == "Accepted" ? receipt.Receipt_No : rejectedStockNo;
                var matching = MatchingStock(stockRows, stockNo, purchase.Item_Id, purchase.Color_Id, purchase.Size_Id,
                    purchase.UOM_Id ?? itemUoms.GetValueOrDefault(purchase.Item_Id)).ToList();
                if (matching.Sum(x => x.BalQty ?? x.Qty) < line.Return_Qty)
                    throw new ArgumentException($"{item.Item_Name}: insufficient available stock for this return.");
                var receivable = line.Receivable_Qty ?? 0m;
                var debit = line.Debit_Qty ?? 0m;
                if ((receiptDetail.Invoiced_Qty ?? 0m) + (receiptDetail.Debit_Qty ?? 0m) + debit > receiptDetail.Received_Qty)
                    throw new ArgumentException($"{item.Item_Name}: the debit return exceeds the quantity not yet invoiced.");
                var netReceivedQty = netReceivedByPurchase.GetValueOrDefault(purchase.Purchase_Detail_Id);
                if (netReceivedQty < receivable) throw new ArgumentException($"{item.Item_Name}: purchase received quantity is insufficient.");
                netReceivedByPurchase[purchase.Purchase_Detail_Id] = netReceivedQty - receivable;
                purchase.UpdatedBy = user;
                purchase.UpdatedAt = now;
                receiptDetail.Return_Qty = (receiptDetail.Return_Qty ?? 0m) + line.Return_Qty;
                receiptDetail.Receivable_Qty = (receiptDetail.Receivable_Qty ?? 0m) + receivable;
                receiptDetail.Debit_Qty = (receiptDetail.Debit_Qty ?? 0m) + debit;
                receiptDetail.UpdatedBy = user;
                receiptDetail.UpdatedAt = now;
                var detail = new PurchaseReturnDetailDTO {
                    PurchaseReturn_Detail_Id = Guid.NewGuid(), PurchaseReturn_Id = master.PurchaseReturn_Id,
                    PurchaseReceipt_Detail_Id = line.PurchaseReceipt_Detail_Id, Return_Type = line.Return_Type,
                    Return_Qty = line.Return_Qty, Receivable_Qty = line.Receivable_Qty, Debit_Qty = line.Debit_Qty,
                    Rate = line.Rate, Amount = Money(line.Return_Qty * line.Rate),
                    Return_Reason = line.Return_Reason, Item_Remarks = line.Item_Remarks, CreatedBy = user, CreatedAt = now
                };
                db.PurchaseReturnDetails.Add(detail);
                await db.SaveChangesAsync();
                var remaining = line.Return_Qty;
                foreach (var stock in matching)
                {
                    var used = Math.Min(remaining, stock.BalQty ?? stock.Qty);
                    if (used <= 0) continue;
                    stock.BalQty = (stock.BalQty ?? stock.Qty) - used;
                    stock.AllotedQty = (stock.AllotedQty ?? 0) + used;
                    stock.UpdatedBy = user;
                    stock.UpdatedAt = now;
                    db.PurchaseReturnStockAllocations.Add(new PurchaseReturnStockAllocationDTO {
                        PurchaseReturn_Detail_Id = detail.PurchaseReturn_Detail_Id, Stock_Id = stock.Stock_Id, Quantity = used
                    });
                    remaining -= used;
                    if (remaining == 0) break;
                }
            }
            master.Return_Date = source.Return_Date;
            master.Company_Id = receipt.Company_Id;
            master.Supplier_Id = receipt.Supplier_Id;
            master.Reference_No = source.Reference_No;
            master.Return_Reason = source.Return_Reason;
            master.Remarks = source.Remarks;
            master.Sub_Total = model.Details.Sum(x => Money(x.Return_Qty * x.Rate));
            master.Net_Amount = master.Sub_Total + model.Charges.Sum(x => x.AddLessType == "+" ? x.Amount : -x.Amount);
            if (master.Net_Amount < 0) throw new ArgumentException("Deductions cannot exceed the return amount.");
            if (netReceivedByPurchase.Any(x => x.Value > purchases[x.Key].Quantity))
                throw new ArgumentException("The return cannot be reduced because replacement goods have already been received.");
            foreach (var charge in model.Charges)
                db.PurchaseReturnCharges.Add(new PurchaseReturnChargeDTO {
                    PurchaseReturn_Charge_Id = Guid.NewGuid(), PurchaseReturn_Id = master.PurchaseReturn_Id,
                    Charge_Id = charge.Charge_Id, AddLessType = charge.AddLessType, Percentage = charge.Percentage,
                    Amount = charge.Amount, Remarks = charge.Remarks, CreatedBy = user, CreatedAt = now
                });
            await db.SaveChangesAsync();
            await PurchaseReceiptBalance.Update(db, db.ChangeTracker.Entries<PurchaseDetailDTO>().Select(x => x.Entity).ToList());
            await tx.CommitAsync();
            return (await Get(master.PurchaseReturn_Id))!;
        }


        public async Task<bool> Delete(Guid id, string user)
        {
            await using var tx = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

            try
            {
                // 1. Get return master
                var master = await db.PurchaseReturnMaster
                    .FromSqlRaw(
                        "SELECT * FROM dbo.PurchaseReturn_Master WITH (UPDLOCK, HOLDLOCK)")
                    .FirstOrDefaultAsync(x =>
                        x.PurchaseReturn_Id == id && x.DeletedAt == null);

                if (master == null)
                    return false;

                if (master.IsApproved || master.IsCancelled)
                    throw new ArgumentException(
                        "Approved or cancelled returns cannot be deleted.");

                if (!master.UsesAllocationAccounting)
                    throw new ArgumentException(
                        "This return uses legacy accounting and cannot be deleted until it is reconciled.");

                var now = DateTime.UtcNow;

                // 2. Get return details
                var details = await db.PurchaseReturnDetails
                    .Where(x => x.PurchaseReturn_Id == id)
                    .ToListAsync();

                var detailIds = details
                    .Select(x => x.PurchaseReturn_Detail_Id)
                    .ToList();

                // 3. Get receipt details
                var receiptIds = details
                    .Select(x => x.PurchaseReceipt_Detail_Id)
                    .Distinct()
                    .ToList();

                var receiptDetails = await db.PurchaseReceiptDetails
                    .Where(x => receiptIds.Contains(x.PurchaseReceipt_Detail_Id))
                    .ToListAsync();

                var purchaseIds = receiptDetails
                    .Select(x => x.Purchase_Detail_Id)
                    .Distinct()
                    .ToList();

                // 4. Lock purchase details
                var purchases = await db.PurchaseDetails
                    .FromSqlRaw(
                        "SELECT * FROM dbo.Purchase_Detail WITH (UPDLOCK, HOLDLOCK)")
                    .Where(x => purchaseIds.Contains(x.Purchase_Detail_Id))
                    .ToListAsync();
                await PurchaseReceiptBalance.Update(db, purchases);
                var netReceivedByPurchase = await PurchaseReceiptBalance.GetNetReceivedQuantities(
                    db,
                    purchaseIds);

                // 5. Validate replacement goods
                var receivableByPurchase = (
                    from detail in details.Where(x => x.DeletedAt == null)
                    join receipt in receiptDetails
                        on detail.PurchaseReceipt_Detail_Id
                        equals receipt.PurchaseReceipt_Detail_Id
                    group detail by receipt.Purchase_Detail_Id into g
                    select new
                    {
                        PurchaseId = g.Key,
                        ReceivableQty = g.Sum(x => x.Receivable_Qty ?? 0m)
                    }
                ).ToDictionary(x => x.PurchaseId, x => x.ReceivableQty);

                foreach (var purchase in purchases)
                {
                    var receivable = receivableByPurchase
                        .GetValueOrDefault(purchase.Purchase_Detail_Id);

                    if (netReceivedByPurchase.GetValueOrDefault(purchase.Purchase_Detail_Id) + receivable
                        > purchase.Quantity)
                    {
                        throw new ArgumentException(
                            "This return cannot be deleted because replacement goods have already been received.");
                    }
                }

                // 6. Reverse stock, receipt and purchase quantities
                await Reverse(id, user, now, retireDetails: false);

                // Save restored quantities
                await db.SaveChangesAsync();
                await PurchaseReceiptBalance.Update(db, purchases);

                // 7. Permanently delete stock allocations
                await db.PurchaseReturnStockAllocations
                    .Where(x => detailIds.Contains(x.PurchaseReturn_Detail_Id))
                    .ExecuteDeleteAsync();

                // 8. Permanently delete charges
                await db.PurchaseReturnCharges
                    .Where(x => x.PurchaseReturn_Id == id)
                    .ExecuteDeleteAsync();

                // 9. Permanently delete return details
                await db.PurchaseReturnDetails
                    .Where(x => x.PurchaseReturn_Id == id)
                    .ExecuteDeleteAsync();

                // 10. Permanently delete return master
                await db.PurchaseReturnMaster
                    .Where(x => x.PurchaseReturn_Id == id)
                    .ExecuteDeleteAsync();

                // 11. Commit
                await tx.CommitAsync();

                return true;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }


        private async Task Reverse(Guid id, string user, DateTime now, bool retireDetails)
        {
            var details = await db.PurchaseReturnDetails.Where(x => x.PurchaseReturn_Id == id && x.DeletedAt == null).ToListAsync();
            var detailIds = details.Select(x => x.PurchaseReturn_Detail_Id).ToList();
            var allocations = await db.PurchaseReturnStockAllocations.Where(x => detailIds.Contains(x.PurchaseReturn_Detail_Id)).ToListAsync();
            var stockIds = allocations.Select(x => x.Stock_Id).Distinct().ToList();
            var stocks = await db.StockDetails.FromSqlRaw("SELECT * FROM dbo.StockDetail WITH (UPDLOCK, HOLDLOCK)")
                .Where(x => stockIds.Contains(x.Stock_Id) && x.IsActive && !x.IsDeleted).ToDictionaryAsync(x => x.Stock_Id);
            foreach (var allocation in allocations)
            {
                if (!stocks.TryGetValue(allocation.Stock_Id, out var stock) || (stock.AllotedQty ?? 0) < allocation.Quantity)
                    throw new ArgumentException("The stock allocation for this return is unavailable.");
                stock.AllotedQty = (stock.AllotedQty ?? 0) - allocation.Quantity;
                stock.BalQty = (stock.BalQty ?? stock.Qty) + allocation.Quantity;
                if (stock.BalQty > stock.Qty) throw new ArgumentException("The return stock balance cannot be restored.");
                stock.UpdatedBy = user;
                stock.UpdatedAt = now;
            }
            var receiptIds = details.Select(x => x.PurchaseReceipt_Detail_Id).Distinct().ToList();
            var receiptDetails = await db.PurchaseReceiptDetails.Where(x => receiptIds.Contains(x.PurchaseReceipt_Detail_Id))
                .ToDictionaryAsync(x => x.PurchaseReceipt_Detail_Id);
            foreach (var detail in details)
            {
                var receiptDetail = receiptDetails[detail.PurchaseReceipt_Detail_Id];
                var receivable = detail.Receivable_Qty ?? 0m;
                var debit = detail.Debit_Qty ?? 0m;
                if ((receiptDetail.Return_Qty ?? 0m) < detail.Return_Qty || (receiptDetail.Receivable_Qty ?? 0m) < receivable
                    || (receiptDetail.Debit_Qty ?? 0m) < debit)
                    throw new ArgumentException("The receipt return quantities cannot be restored.");
                receiptDetail.Return_Qty = (receiptDetail.Return_Qty ?? 0m) - detail.Return_Qty;
                receiptDetail.Receivable_Qty = (receiptDetail.Receivable_Qty ?? 0m) - receivable;
                receiptDetail.Debit_Qty = (receiptDetail.Debit_Qty ?? 0m) - debit;
                receiptDetail.UpdatedBy = user;
                receiptDetail.UpdatedAt = now;
                if (retireDetails)
                {
                    detail.DeletedAt = now;
                    detail.DeletedBy = user;
                }
            }

            var charges1 = await db.PurchaseReturnCharges
                        .Where(x => x.PurchaseReturn_Id == id && x.DeletedAt == null)
                        .ToListAsync();

            foreach (var charge in charges1)
            {
                charge.DeletedAt = now;
                charge.DeletedBy = user;
            }

            var charges = await db.PurchaseReturnCharges.Where(x => x.PurchaseReturn_Id == id && x.DeletedAt == null).ToListAsync();
            foreach (var charge in charges) { charge.DeletedAt = now; charge.DeletedBy = user; }
            db.PurchaseReturnStockAllocations.RemoveRange(allocations);
        }

        private static decimal Money(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

        internal static async Task<HashSet<Guid>> LegacyReturnPurchaseIds(AppDBContext context, List<Guid> purchaseIds)
        {
            var legacyIds = await (
                from master in context.PurchaseReturnMaster
                join detail in context.PurchaseReturnDetails on master.PurchaseReturn_Id equals detail.PurchaseReturn_Id
                join receipt in context.PurchaseReceiptDetails on detail.PurchaseReceipt_Detail_Id equals receipt.PurchaseReceipt_Detail_Id
                join purchase in context.PurchaseDetails on receipt.Purchase_Detail_Id equals purchase.Purchase_Detail_Id
                where !master.UsesAllocationAccounting && purchaseIds.Contains(purchase.Purchase_Id)
                select purchase.Purchase_Id
            ).Distinct().ToListAsync();
            return legacyIds.ToHashSet();
        }

        internal static async Task EnsureNoLegacyReturns(AppDBContext context, List<Guid> purchaseIds)
        {
            if ((await LegacyReturnPurchaseIds(context, purchaseIds)).Count > 0)
                throw new ArgumentException("A selected purchase has legacy returns and cannot be used until its return history is reconciled.");
        }

        private static IEnumerable<StockDetailDTO> MatchingStock(
            IEnumerable<StockDetailDTO> stocks,
            string? stockNo,
            Guid itemId,
            Guid? colorId,
            Guid? sizeId,
            Guid? uomId) =>
            stocks.Where(x => (stockNo == null || x.StockNo == stockNo)
                && x.ItemId == itemId
                && x.ColorId == colorId
                && x.SizeId == sizeId
                && x.Uom_Id == uomId);

        private static void Validate(PurchaseReturnViewModel model)
        {
            if (model.Master == null || model.Master.PurchaseReceipt_Id == Guid.Empty || model.Master.Return_Date == default)
                throw new ArgumentException("Receipt and return date are required.");
            if (model.Details == null || model.Details.Count == 0 || model.Details.Any(x =>
                x.PurchaseReceipt_Detail_Id == Guid.Empty || (x.Return_Type != "Accepted" && x.Return_Type != "Rejected")
                || x.Return_Qty <= 0 || decimal.Round(x.Return_Qty, 2) != x.Return_Qty
                || (x.Receivable_Qty ?? 0m) < 0 || (x.Receivable_Qty ?? 0m) > 9999999999999.99m
                || decimal.Round(x.Receivable_Qty ?? 0m, 2) != (x.Receivable_Qty ?? 0m)
                || (x.Debit_Qty ?? 0m) < 0 || (x.Debit_Qty ?? 0m) > 9999999999999.99m
                || decimal.Round(x.Debit_Qty ?? 0m, 2) != (x.Debit_Qty ?? 0m)
                || x.Rate < 0 || decimal.Round(x.Rate, 5) != x.Rate))
                throw new ArgumentException("Return items require a valid type, a positive return quantity, a non-negative rate and non-negative receivable and debit quantities. Quantities must have at most two decimal places.");
            if (model.Details.Any(x => !(
                ((x.Receivable_Qty ?? 0m) == x.Return_Qty && (x.Debit_Qty ?? 0m) == 0m)
                || ((x.Debit_Qty ?? 0m) == x.Return_Qty && (x.Receivable_Qty ?? 0m) == 0m))))
                throw new ArgumentException("Enter either receivable quantity or debit quantity equal to the return quantity, not both.");
            if (string.IsNullOrWhiteSpace(model.Master.Reference_No))
                throw new ArgumentException("Reference number is required.");
            if (model.Details.Any(x => string.IsNullOrWhiteSpace(x.Return_Reason)))
                throw new ArgumentException("Reason is required for each returned item.");
            if (model.Details.GroupBy(x => new { x.PurchaseReceipt_Detail_Id, x.Return_Type }).Any(x => x.Count() > 1))
                throw new ArgumentException("A receipt item and return type can appear only once.");
            if (model.Charges == null || model.Charges.Any(x => x.Charge_Id == Guid.Empty || (x.AddLessType != "+" && x.AddLessType != "-")
                || x.Percentage < 0 || x.Percentage > 999.99m || decimal.Round(x.Percentage, 2) != x.Percentage
                || x.Amount < 0 || decimal.Round(x.Amount, 2) != x.Amount))
                throw new ArgumentException("Charges require a valid charge, type, percentage and amount.");
        }

        public class ReturnableReceiptItem
        {
            public Guid PurchaseReceipt_Detail_Id { get; set; }
            public string Purchase_No { get; set; } = string.Empty;
            public string Item_Name { get; set; } = string.Empty;
            public decimal Rate { get; set; }
            public decimal Accepted_Qty { get; set; }
            public decimal Rejected_Qty { get; set; }
            public decimal Accepted_Available { get; set; }
            public decimal Rejected_Available { get; set; }
            public List<Guid> Stock_Ids { get; set; } = new();
        }
    }
}
