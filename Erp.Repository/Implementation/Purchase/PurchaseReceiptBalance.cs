using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Repository.Data;
using Microsoft.EntityFrameworkCore;

namespace Erp.Repository.Implementation.Purchase
{
    internal static class PurchaseReceiptBalance
    {
        public static async Task Update(AppDBContext db, IReadOnlyCollection<PurchaseDetailDTO> purchases)
        {
            if (purchases.Count == 0) return;
            var legacy = await PurchaseReturnRepository.LegacyReturnPurchaseIds(db, purchases.Select(x => x.Purchase_Id).Distinct().ToList());
            var reconciledPurchases = purchases.Where(x => !legacy.Contains(x.Purchase_Id)).ToList();
            if (reconciledPurchases.Count == 0) return;

            var purchaseDetailIds = reconciledPurchases.Select(x => x.Purchase_Detail_Id).Distinct().ToList();
            var receivedRows = await db.PurchaseReceiptDetails
                .Where(x => purchaseDetailIds.Contains(x.Purchase_Detail_Id) && x.DeletedAt == null)
                .GroupBy(x => x.Purchase_Detail_Id)
                .Select(group => new
                {
                    PurchaseDetailId = group.Key,
                    GrossQuantity = group.Sum(x => x.Received_Qty),
                    NetQuantity = group.Sum(x => x.Received_Qty - (x.Receivable_Qty ?? 0m)),
                })
                .ToListAsync();
            var receivedQuantities = receivedRows.ToDictionary(
                x => x.PurchaseDetailId,
                x => (Gross: x.GrossQuantity, Net: x.NetQuantity));

            foreach (var purchase in reconciledPurchases)
            {
                var quantities = receivedQuantities.GetValueOrDefault(purchase.Purchase_Detail_Id);
                if (quantities.Net < 0 || quantities.Net > purchase.Quantity)
                    throw new ArgumentException("The total received quantity is outside the purchase order quantity.");
                purchase.Received_Qty = quantities.Gross;
            }

            var balances = reconciledPurchases
                .ToDictionary(
                    x => x.Purchase_Detail_Id,
                    x => decimal.Round(
                        x.Quantity - receivedQuantities.GetValueOrDefault(x.Purchase_Detail_Id).Net,
                        2,
                        MidpointRounding.AwayFromZero));
            var ids = balances.Keys.ToList();
            var receipts = await db.PurchaseReceiptDetails
                .Where(x => ids.Contains(x.Purchase_Detail_Id) && x.DeletedAt == null).ToListAsync();
            foreach (var receipt in receipts)
                receipt.Bal_Qty = balances[receipt.Purchase_Detail_Id];
            await db.SaveChangesAsync();
        }

        public static async Task<Dictionary<Guid, decimal>> GetNetReceivedQuantities(
            AppDBContext db,
            IReadOnlyCollection<Guid> purchaseDetailIds)
        {
            if (purchaseDetailIds.Count == 0) return new Dictionary<Guid, decimal>();

            var distinctIds = purchaseDetailIds.Distinct().ToList();
            return await db.PurchaseReceiptDetails
                .Where(x => distinctIds.Contains(x.Purchase_Detail_Id) && x.DeletedAt == null)
                .GroupBy(x => x.Purchase_Detail_Id)
                .Select(group => new
                {
                    PurchaseDetailId = group.Key,
                    Quantity = group.Sum(x => x.Received_Qty - (x.Receivable_Qty ?? 0m)),
                })
                .ToDictionaryAsync(x => x.PurchaseDetailId, x => x.Quantity);
        }
    }
}
