using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Erp.Domain.Model.Account;

[Table("Email_Log", Schema = "dbo")]
public class EmailLog
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }
    public Guid Email_Id { get; set; }
    public int Company_Id { get; set; }
    [Required, StringLength(30)]
    public string Document_Type { get; set; } = string.Empty;
    public Guid Document_Id { get; set; }
    [Required, StringLength(30)]
    public string Document_Number { get; set; } = string.Empty;
    [Required, StringLength(250)]
    public string From_Email { get; set; } = string.Empty;
    [Required, StringLength(250)]
    public string To_Email { get; set; } = string.Empty;
    [StringLength(250)]
    public string? CC_Email { get; set; }
    [StringLength(250)]
    public string? BCC_Email { get; set; }
    [Required, StringLength(250)]
    public string Subject { get; set; } = string.Empty;
    [Column(TypeName = "nvarchar(max)")]
    public string? Email_Body { get; set; }
    public bool IsBodyHtml { get; set; }
    [StringLength(500)]
    public string? Attachment_Name { get; set; }
    [Required, StringLength(20)]
    public string Email_Status { get; set; } = "Pending";
    public DateTime? SentAt { get; set; }
    [StringLength(1000)]
    public string? Error_Message { get; set; }
    public int Retry_Count { get; set; }
    [Required, StringLength(100)]
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    [StringLength(100)]
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
