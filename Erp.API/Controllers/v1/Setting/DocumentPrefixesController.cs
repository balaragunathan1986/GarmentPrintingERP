using System.Data;
using System.Text.RegularExpressions;
using Erp.Domain.DTO;
using Erp.Domain.Model;
using Erp.Repository.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Erp.API.Controllers.v1.Setting
{
    [Route("api/v1/settings/[controller]")]
    [ApiController]
    [Authorize]
    public class DocumentPrefixesController(AppDBContext db, ILogger<DocumentPrefixesController> logger) : ControllerBase
    {
        [HttpGet]
        public async Task<IActionResult> Get()
        {
            if (!await CanManagePrefixes()) return Forbid();
            var entries = await db.DocumentPrefixes.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted)
                .OrderBy(x => x.Document_Name).ToListAsync();
            return Ok(ApiResponse<object>.SuccessResponse(ToResponse(entries), "Prefixes fetched successfully."));
        }

        [HttpPut]
        public async Task<IActionResult> Put([FromBody] List<DocumentPrefixUpdate> updates)
        {
            if (!await CanManagePrefixes()) return Forbid();
            if (updates == null || updates.Any(x => x == null
                || string.IsNullOrWhiteSpace(x.EntryType)
                || string.IsNullOrWhiteSpace(x.Prefix)
                || !Regex.IsMatch(x.Prefix.Trim(), "^[A-Za-z]{2,3}$")))
                return BadRequest(ApiResponse<string>.ErrorResponse(null, "Each prefix must contain 2 or 3 letters."));

            var normalized = updates.Select(x => new { x.EntryType, Prefix = x.Prefix.Trim().ToUpperInvariant() }).ToList();
            if (normalized.Select(x => x.EntryType).Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalized.Count
                || normalized.Select(x => x.Prefix).Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalized.Count)
                return BadRequest(ApiResponse<string>.ErrorResponse(null, "Entry types and prefixes must be unique."));

            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var entries = await db.DocumentPrefixes.Where(x => x.IsActive && !x.IsDeleted).ToListAsync();
                if (entries.Count != normalized.Count || entries.Any(entry =>
                    !normalized.Any(update => string.Equals(update.EntryType, entry.Document_Name.Replace(" ", ""), StringComparison.OrdinalIgnoreCase))))
                    return BadRequest(ApiResponse<string>.ErrorResponse(null, "The complete list of entry types is required."));

                foreach (var entry in entries)
                {
                    var prefix = normalized.Single(update => string.Equals(update.EntryType, entry.Document_Name.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)).Prefix;
                    if (entry.Prefix.Trim() != prefix)
                    {
                        entry.Prefix = prefix;
                        entry.UpdatedBy = User.Identity?.Name;
                        entry.UpdatedAt = DateTime.UtcNow;
                    }
                }
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                return Ok(ApiResponse<object>.SuccessResponse(ToResponse(entries), "Prefixes saved successfully."));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error saving document prefixes.");
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to save document prefixes."));
            }
        }

        private static object ToResponse(IEnumerable<DocumentPrefixDTO> entries) => entries
            .OrderBy(entry => entry.Document_Name)
            .Select(entry => new
            {
                entryType = entry.Document_Name.Replace(" ", ""),
                entryName = Regex.Replace(entry.Document_Name, "(?<!^)(?<!\\s)([A-Z])", " $1"),
                prefix = entry.Prefix.Trim()
            }).ToList();

        private Task<bool> CanManagePrefixes()
        {
            var userName = User.Identity?.Name;
            if (string.IsNullOrEmpty(userName)) return Task.FromResult(false);
            return (from user in db.Users.AsNoTracking()
                    join role in db.Roles.AsNoTracking() on user.Role_Id equals role.role_Id
                    where user.User_Name == userName && user.IsDeleted != true
                    select role.role_Name.ToLower() == "administrator"
                        || db.UserPermissions.Any(permission => permission.Role_Id == role.role_Id
                            && permission.Menu_Name == "menuPrefix" && permission.isEnable))
                .AnyAsync(allowed => allowed);
        }

        public class DocumentPrefixUpdate
        {
            public string EntryType { get; set; } = string.Empty;
            public string Prefix { get; set; } = string.Empty;
        }
    }
}
