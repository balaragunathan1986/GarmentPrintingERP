using Erp.Repository.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace Erp.Repository.Implementation
{
    public class DocumentPrintRepository
    {
        private readonly AppDBContext _dbContext;

        public DocumentPrintRepository(AppDBContext dbContext) => _dbContext = dbContext;

        public async Task<int?> RecordAttempt(string type, Guid id)
        {
            var source = type switch
            {
                "purchase-receipt" => ("PurchaseReceipt_Master", "PurchaseReceipt_Id", "DeletedAt"),
                "purchase-return" => ("PurchaseReturn_Master", "PurchaseReturn_Id", "DeletedAt"),
                "purchase-invoice" => ("PurchaseInvoice_Master", "PurchaseInvoice_Id", "DeletedDate"),
                "job-order" => ("JobOrder_Master", "JobOrder_Id", "DeletedAt"),
                "inward" => ("Inward_Master", "Inward_Id", "DeletedAt"),
                "outward" => ("Outward", "Outward_Id", "DeletedAt"),
                "invoice" => ("Invoice_Master", "Invoice_Id", "DeletedDate"),
                "payment" => ("Payment_Master", "Payment_Id", "DeletedDate"),
                _ => throw new ArgumentException("Unsupported document type.", nameof(type))
            };
            var connection = _dbContext.Database.GetDbConnection();
            var shouldClose = connection.State != ConnectionState.Open;
            if (shouldClose) await _dbContext.Database.OpenConnectionAsync();
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = $@"DECLARE @attempts TABLE (Value int);
                    UPDATE dbo.[{source.Item1}] SET PrintAttempts = PrintAttempts + 1
                    OUTPUT INSERTED.PrintAttempts INTO @attempts
                    WHERE [{source.Item2}] = @id AND [{source.Item3}] IS NULL;
                    SELECT Value FROM @attempts;";
                var parameter = command.CreateParameter();
                parameter.ParameterName = "@id";
                parameter.DbType = DbType.Guid;
                parameter.Value = id;
                command.Parameters.Add(parameter);
                var result = await command.ExecuteScalarAsync();
                return result is int attempts ? attempts : null;
            }
            finally
            {
                if (shouldClose) await _dbContext.Database.CloseConnectionAsync();
            }
        }
    }
}
