using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace Erp.Domain.DTO.ProductionAndLogistics.Purchase
{
    [Table("InternalMemoReturn_Master")]
    public class InternalMemoReturnMasterDTO
    {
        [Key] public int Id { get; set; }
        public Guid InternalMemoReturn_Id { get; set; }
        [StringLength(20)] public string InternalMemoReturn_Number { get; set; } = "";
        public DateTime? InternalMemoReturn_Date { get; set; }
        [StringLength(20)] public string? Reference_Number { get; set; }
        public DateTime? Reference_Date { get; set; }
        public Guid? InternalMemo_Id { get; set; }
        public int? Company_Id { get; set; }
        public int? Unit_Id { get; set; }
        [StringLength(1)] public string? Unit_Or_Other { get; set; }
        public Guid? Supplier_Id { get; set; }
        [StringLength(20)] public string Memo_Type { get; set; } = "";
        [StringLength(1500)] public string? Remarks { get; set; }
        [StringLength(25)] public string? Vehicle_No { get; set; }
        public int? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        [StringLength(100)] public string? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsDeleted { get; set; }
    }

    [Table("InternalMemoReturn_Details")]
    public class InternalMemoReturnDetailDTO
    {
        [Key] public long Id { get; set; }
        public Guid InternalMemoReturn_Details_Id { get; set; }
        public Guid InternalMemoReturn_Id { get; set; }
        public Guid? InternalMemo_Id { get; set; }
        public Guid? InternalMemo_Details_Id { get; set; }
        public Guid? Item_Id { get; set; }
        public Guid? Color_Id { get; set; }
        public Guid? Size_Id { get; set; }
        [JsonPropertyName("uom_Id")] public Guid? UOM_Id { get; set; }
        [Column(TypeName = "decimal(18,3)")] public decimal Quantity { get; set; }
        [StringLength(1)] public string? Closed { get; set; } = "N";
        [StringLength(100)] public string CreatedBy { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        [StringLength(100)] public string? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class InternalMemoReturnModel
    {
        [Required] public InternalMemoReturnMasterDTO? Master { get; set; }
        [Required] public List<InternalMemoReturnDetailDTO>? Details { get; set; }
    }

    public class InternalMemoReturnListDTO
    {
        public Guid InternalMemoReturn_Id { get; set; }
        public string InternalMemoReturn_Number { get; set; } = "";
        public DateTime? InternalMemoReturn_Date { get; set; }
        public string? Company_Name { get; set; }
        public string? Reference_Number { get; set; }
        public string? Unit_Or_Other { get; set; }
    }
}
