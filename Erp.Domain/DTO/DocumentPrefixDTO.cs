using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Erp.Domain.DTO
{
    [Table("DocumentPrefix_Master")]
    public class DocumentPrefixDTO
    {
        [Key]
        public int Id { get; set; }
        [MaxLength(100)]
        public string Document_Name { get; set; } = string.Empty;
        [MaxLength(3), Column(TypeName = "char(3)")]
        public string Prefix { get; set; } = string.Empty;
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public bool IsActive { get; set; }
        public bool IsDeleted { get; set; }
    }
}
