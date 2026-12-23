using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Erp.Domain.DTO.ProductionAndLogistics.Purchase
{
    [Table("PurchaseInvoice_Master")]
    public class PurchaseInvoiceMasterDTO
    {
        [Key] public int ID { get; set; }
        public Guid PurchaseInvoice_Id { get; set; }
        [MaxLength(30)] public string PurchaseInvoiceNo { get; set; } = string.Empty;
        public DateTime PurchaseInvoiceDate { get; set; }
        public Guid Supplier_ID { get; set; }
        public int? Company_Id { get; set; }
        [Column(TypeName = "decimal(18,3)")] public decimal SubTotal { get; set; }
        [Column(TypeName = "decimal(18,3)")] public decimal AddLessTotal { get; set; }
        [Column(TypeName = "decimal(18,3)")] public decimal NetAmount { get; set; }
        [MaxLength(500)] public string? Remarks { get; set; }
        public int? CreatedBy { get; set; }
        public DateTime CreatedDate { get; set; }
        public int? UpdatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public int? DeletedBy { get; set; }
        public DateTime? DeletedDate { get; set; }
        public int? ApprovedBy { get; set; }
        public DateTime? ApprovedDate { get; set; }
        [MaxLength(20)] public string ApprovalStatus { get; set; } = "Pending";
        [MaxLength(20)] public string PurchaseInvoice_Source { get; set; } = "Receipt";
        [NotMapped] public string? SupplierName { get; set; }
        [NotMapped] public string? CompanyName { get; set; }
        [NotMapped] public string? EmailStatus { get; set; }
        public string? supp_inv_no { get; set; }
        public DateTime? supp_inv_date { get; set; }
        public string? ref_no { get; set; }
        public string? PurchaseOrderTermsConditions { get; set; }
    }

    [Table("PurchaseInvoice_Detail")]
    public class PurchaseInvoiceDetailDTO
    {
        [Key] public int Id { get; set; }
        public Guid PurchaseInvoiceDetail_Id { get; set; }
        public Guid PurchaseInvoice_Id { get; set; }
        public Guid? PurchaseReceipt_Detail_Id { get; set; }
        public Guid Item_ID { get; set; }
        public Guid Color_ID { get; set; }
        public Guid Size_ID { get; set; }
        public Guid Uom_ID { get; set; }
        [Column(TypeName = "decimal(18,3)")] public decimal Received_Qty { get; set; }
        [Column(TypeName = "decimal(18,3)")] public decimal BalQty { get; set; }
        [Column(TypeName = "decimal(18,3)")] public decimal InvoiceQty { get; set; }
        [Column(TypeName = "decimal(18,3)")] public decimal DebitQty { get; set; }
        [Column(TypeName = "decimal(18,4)")] public decimal Rate { get; set; }
        [DatabaseGenerated(DatabaseGeneratedOption.Computed)] public decimal Amount { get; set; }
        [MaxLength(500)] public string? Remarks { get; set; }
        public string CreatedBy { get; set; } = string.Empty;
        public DateTime? CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedBy { get; set; }
        public DateTime? DeletedAt { get; set; }
        [NotMapped] public Guid? PurchaseReceipt_Id { get; set; }
    }

    [Table("PurchaseInvoice_Charge")]
    public class PurchaseInvoiceChargeDTO
    {
        [Key] public int Id { get; set; }
        public Guid PurchaseInvoice_Id { get; set; }
        public Guid Charge_Id { get; set; }
        public Guid Invoice_Id { get; set; }
        [MaxLength(1)] public string AddLessType { get; set; } = "+";
        [Column(TypeName = "numeric(5,2)")] public decimal Percentage { get; set; }
        [Column(TypeName = "numeric(12,2)")] public decimal Amount { get; set; }
        [MaxLength(1000)] public string? Remarks { get; set; }
        public string CreatedBy { get; set; } = string.Empty;
        public DateTime? CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedBy { get; set; }
        public DateTime? DeletedAt { get; set; }
    }

    public class PurchaseInvoiceViewModel
    {
        public PurchaseInvoiceMasterDTO? Master { get; set; }
        public List<PurchaseInvoiceDetailDTO> Details { get; set; } = new();
        public List<PurchaseInvoiceChargeDTO> Charges { get; set; } = new();
    }
}
