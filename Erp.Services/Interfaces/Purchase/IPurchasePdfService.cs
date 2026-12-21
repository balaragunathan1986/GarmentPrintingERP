using Erp.Domain.DTO;
using Erp.Domain.Model.Purchase;

namespace Erp.Services.Interfaces.Purchase
{
    public interface IPurchasePdfService
    {
        byte[] GeneratePdf(PurchaseViewModel purchase, CompanyDTO? company, Erp.Domain.DTO.SupplierDTO? supplier);
    }
}
