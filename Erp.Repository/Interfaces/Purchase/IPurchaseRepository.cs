using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Domain.Model.Purchase;

namespace Erp.Repository.Interfaces.Purchase
{
    public interface IPurchaseRepository
    {
        Task<string> GenerateNumber();
        Task<List<PurchaseMasterListDTO>> GetPurchases(string? searchText, DateTime? fromDate, DateTime? toDate);
        Task<PurchaseViewModel?> GetPurchase(Guid purchaseId);
        Task<bool?> RecordPrintAttempt(Guid purchaseId);
        Task<PurchaseViewModel> Save(PurchaseViewModel purchase);
        Task<PurchaseViewModel> Update(PurchaseViewModel purchase);
        Task<bool> Delete(Guid purchaseId, string? deletedBy);
    }
}
