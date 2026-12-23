using Erp.Domain.DTO;
using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Domain.Model.Purchase;

namespace Erp.Services.Interfaces.Purchase
{
    public interface IPurchasePdfService
    {
        byte[] GeneratePdf(PurchaseViewModel purchase, CompanyDTO? company, SupplierDTO? supplier,
            IReadOnlyCollection<ItemDTO> items, IReadOnlyCollection<UomDTO> units);
        byte[] GenerateInvoicePdf(PurchaseInvoiceViewModel invoice, CompanyDTO company, SupplierDTO? supplier,
            IReadOnlyCollection<ItemDTO> items, IReadOnlyCollection<UomDTO> units, IReadOnlyCollection<ChargeDTO> charges,
            IReadOnlyDictionary<Guid, string> receiptReferences);
    }
}
