using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace Erp.Domain.DTO.ProductionAndLogistics.Purchase
{
    [Table("InternalMemo_Master")]
    public class InternalMemoMasterDTO
    {
        [Key] public int Id { get; set; }
        public Guid InternalMemo_Id { get; set; }
        [StringLength(20)] public string InternalMemo_Number { get; set; } = "";
        public DateTime? InternalMemo_Date { get; set; }
        [StringLength(50)] public string? Reference_Number { get; set; }
        public DateTime? Reference_Date { get; set; }
        public int? Company_Id { get; set; }
        [StringLength(1)] public string? Unit_Or_Other { get; set; }
        [StringLength(1500)] public string? Remarks { get; set; }
        [StringLength(25)] public string Vehicle_No { get; set; } = "";
        [StringLength(1)] public string? Return_Or_No { get; set; }
        public DateTime? Return_Date { get; set; }
        public int? Requester_Id { get; set; }
        public int? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        [StringLength(100)] public string? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsDeleted { get; set; }
        public Guid? Supplier_Id { get; set; }
    }

    [Table("InternalMemo_Details")]
    public class InternalMemoDetailDTO
    {
        [Key] public long Id { get; set; }
        public Guid InternalMemo_Details_Id { get; set; }
        public Guid InternalMemo_Id { get; set; }
        public Guid? Item_Id { get; set; }
        public Guid? Color_Id { get; set; }
        public Guid? Size_Id { get; set; }
        [JsonPropertyName("uom_Id")] public Guid? UOM_Id { get; set; }
        [Column(TypeName = "decimal(18,3)")] public decimal? Quantity { get; set; }
        [StringLength(100)] public string? Item_Remarks { get; set; }
        [StringLength(100)] public string CreatedBy { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        [StringLength(100)] public string? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class InternalMemoModel
    {
        [Required] public InternalMemoMasterDTO? Master { get; set; }
        [Required] public List<InternalMemoDetailDTO>? Details { get; set; }
    }

    public class InternalMemoListDTO
    {
        public Guid InternalMemo_Id { get; set; }
        public string InternalMemo_Number { get; set; } = "";
        public DateTime? InternalMemo_Date { get; set; }
        public string? Company_Name { get; set; }
        public string? Reference_Number { get; set; }
        public string? Unit_Or_Other { get; set; }
        public string? Return_Or_No { get; set; }
        public Guid? Supplier_Id { get; set; }


    }
}
