using Erp.Domain.DTO.ProductionAndLogistics.Purchase;

namespace Erp.Services.Interfaces.Purchase
{
    public interface IInternalMemoService
    {
        Task<string> GenerateNumber();
        Task<List<InternalMemoListDTO>> GetMemos();
        Task<InternalMemoModel?> GetMemo(Guid id);
        Task<InternalMemoModel> Save(InternalMemoModel model, string username);
        Task<bool> Update(Guid id, InternalMemoModel model, string username);
        Task<bool> Delete(Guid id, string username);
    }
}
