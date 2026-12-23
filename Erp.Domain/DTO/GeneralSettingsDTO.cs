using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Erp.Domain.DTO
{
    [Table("GeneralSettings")]
    public class GeneralSettingsDTO
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
        public bool EnableCuttingPercentage { get; set; }
        public bool? ShowQuotationRemarks { get; set; }
        public bool EnableOutwardGatePassOnFirstPrint { get; set; }
        public bool? AmendQuantityBeforeOutward { get; set; }
        public bool EnablePurchaseMail { get; set; }
        public bool EnablePurchaseInvoiceMail { get; set; }
        public bool EnableOutwardMail { get; set; }
        public bool EnableInvoiceMail { get; set; }
        [Column(TypeName = "decimal(5,2)")]
        public decimal PurchaseReceiptExcessPerQty { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal PurchaseReceiptExcessQty { get; set; }
    }
}
