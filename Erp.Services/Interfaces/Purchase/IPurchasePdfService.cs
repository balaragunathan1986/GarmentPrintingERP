using Erp.Domain.DTO;
using Erp.Domain.Model.Purchase;

namespace Erp.Services.Interfaces.Purchase
{
    public interface IPurchasePdfService
    {
        byte[] GeneratePdf(PurchaseViewModel purchase, CompanyDTO? company, SupplierDTO? supplier,
            IReadOnlyCollection<ItemDTO> items, IReadOnlyCollection<UomDTO> units);
    }
}
