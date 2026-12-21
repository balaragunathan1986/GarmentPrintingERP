using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Erp.Domain.Model.Account
{
    [Table("Email_Settings", Schema = "dbo")]
    public class EmailSettings
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("Email_Settings_Id")]
        public Guid EmailSettingsId { get; set; } = Guid.NewGuid();

        public int Company_Id { get; set; }

        [Required, StringLength(100)]
        public string Email_Name { get; set; } = string.Empty;

        [Required, StringLength(150)]
        public string From_Name { get; set; } = string.Empty;

        [Required, StringLength(250)]
        public string From_Email { get; set; } = string.Empty;

        [StringLength(150)]
        public string? ReplyTo_Name { get; set; }

        [StringLength(250)]
        public string? ReplyTo_Email { get; set; }

        [Required, StringLength(250)]
        public string SMTP_Host { get; set; } = string.Empty;

        public int SMTP_Port { get; set; } = 465;

        [Required, StringLength(250)]
        public string SMTP_Username { get; set; } = string.Empty;

        [Column(TypeName = "nvarchar(max)")]
        public string SMTP_Password { get; set; } = string.Empty;

        [Required, StringLength(20)]
        public string SMTP_Encryption { get; set; } = "SSL";

        [StringLength(250)]
        public string? IMAP_Host { get; set; }

        public int? IMAP_Port { get; set; } = 993;

        [StringLength(250)]
        public string? IMAP_Username { get; set; }

        [Column(TypeName = "nvarchar(max)")]
        public string? IMAP_Password { get; set; }

        [StringLength(20)]
        public string? IMAP_Encryption { get; set; } = "SSL";

        public bool EnableOutgoingEmail { get; set; } = true;
        public bool EnableIncomingEmail { get; set; }
        public bool IsDefault { get; set; }
        public bool IsActive { get; set; } = true;

        [Required, StringLength(100)]
        public string CreatedBy { get; set; } = string.Empty;

        public DateTime? CreatedAt { get; set; }

        [StringLength(100)]
        public string? UpdatedBy { get; set; }

        public DateTime? UpdatedAt { get; set; }

        [StringLength(100)]
        public string? DeletedBy { get; set; }

        public DateTime? DeletedAt { get; set; }
    }
}
