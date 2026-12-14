using Erp.Utility;
using Microsoft.EntityFrameworkCore;

namespace Erp.Repository.Data
{
    public static class DocumentNumberGenerator
    {
        public static async Task<string> Generate(AppDBContext db, string entryType, IQueryable<string?> numbers)
        {
            var prefix = await GetPrefix(db, entryType);

            var lastNumber = await OrderBySequence(numbers).FirstOrDefaultAsync();
            return CommonFunctions.GenerateDocumentNumber(prefix, CommonFunctions.GetTransactionNumber(lastNumber));
        }

        public static async Task<string> GetPrefix(AppDBContext db, string entryType)
        {
            var normalizedType = entryType.ToLowerInvariant();
            return await db.DocumentPrefixes.AsNoTracking()
                .Where(entry => entry.Document_Name.Replace(" ", "").ToLower() == normalizedType && entry.IsActive && !entry.IsDeleted)
                .Select(entry => entry.Prefix.Trim())
                .SingleAsync();
        }

        internal static IOrderedQueryable<string?> OrderBySequence(IQueryable<string?> numbers) =>
            numbers.Where(number => number != null)
                .OrderByDescending(number => number!.Substring(number.IndexOf("-") + 6).Length)
                .ThenByDescending(number => number!.Substring(number.IndexOf("-") + 6));
    }
}
