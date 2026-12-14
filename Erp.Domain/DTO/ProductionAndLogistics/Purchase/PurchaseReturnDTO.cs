using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Erp.Domain.Model;

namespace Erp.Domain.DTO.ProductionAndLogistics.Purchase
{
    [Table("PurchaseReturn_Master")]
    public class PurchaseReturnMasterDTO : AuditFields
    {
        [Key] public int Id { get; set; }
        public Guid PurchaseReturn_Id { get; set; }
        [MaxLength(30)] public string Return_No { get; set; } = string.Empty;
        public DateTime Return_Date { get; set; }
        public Guid Company_Id { get; set; }
        public Guid Supplier_Id { get; set; }
        public Guid PurchaseReceipt_Id { get; set; }
        [MaxLength(50)] public string? Reference_No { get; set; }
        [Column(TypeName = "numeric(15,2)")] public decimal Sub_Total { get; set; }
        [Column(TypeName = "numeric(15,2)")] public decimal Net_Amount { get; set; }
        [MaxLength(1000)] public string? Return_Reason { get; set; }
        [MaxLength(1000)] public string? Remarks { get; set; }
        public bool IsApproved { get; set; }
        public Guid? ApprovedBy { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public bool IsCancelled { get; set; }
        public bool UsesAllocationAccounting { get; set; }
        [NotMapped] public string? Receipt_No { get; set; }
        [NotMapped] public string? Company_Name { get; set; }
        [NotMapped] public string? Supplier_Name { get; set; }
    }

    [Table("PurchaseReturn_Detail")]
    public class PurchaseReturnDetailDTO : AuditFields
    {
        [Key] public int Id { get; set; }
        public Guid PurchaseReturn_Detail_Id { get; set; }
        public Guid PurchaseReturn_Id { get; set; }
        public Guid PurchaseReceipt_Detail_Id { get; set; }
        [MaxLength(20)] public string Return_Type { get; set; } = string.Empty;
        [Column(TypeName = "numeric(15,3)")] public decimal Return_Qty { get; set; }
        [Column(TypeName = "numeric(15,2)")] public decimal? Receivable_Qty { get; set; }
        [Column(TypeName = "numeric(15,2)")] public decimal? Debit_Qty { get; set; }
        [Column(TypeName = "numeric(15,5)")] public decimal Rate { get; set; }
        [Column(TypeName = "numeric(15,2)")] public decimal Amount { get; set; }
        [MaxLength(500)] public string? Return_Reason { get; set; }
        [MaxLength(500)] public string? Item_Remarks { get; set; }
        [NotMapped] public string? Item_Name { get; set; }
        [NotMapped] public string? Purchase_No { get; set; }
    }

    [Table("PurchaseReturn_Charge")]
    public class PurchaseReturnChargeDTO : AuditFields
    {
        [Key] public int Id { get; set; }
        public Guid PurchaseReturn_Charge_Id { get; set; }
        public Guid PurchaseReturn_Id { get; set; }
        public Guid Charge_Id { get; set; }
        [MaxLength(1)] public string AddLessType { get; set; } = "+";
        [Column(TypeName = "numeric(5,2)")] public decimal Percentage { get; set; }
        [Column(TypeName = "numeric(15,2)")] public decimal Amount { get; set; }
        [MaxLength(1000)] public string? Remarks { get; set; }
        [NotMapped] public string? Charge_Name { get; set; }
    }

    [Table("PurchaseReturn_StockAllocation")]
    public class PurchaseReturnStockAllocationDTO
    {
        [Key] public int Id { get; set; }
        public Guid PurchaseReturn_Detail_Id { get; set; }
        public Guid Stock_Id { get; set; }
        [Column(TypeName = "numeric(15,3)")] public decimal Quantity { get; set; }
    }

    public class PurchaseReturnViewModel
    {
        public PurchaseReturnMasterDTO? Master { get; set; }
        public List<PurchaseReturnDetailDTO> Details { get; set; } = new();
        public List<PurchaseReturnChargeDTO> Charges { get; set; } = new();
    }
}
