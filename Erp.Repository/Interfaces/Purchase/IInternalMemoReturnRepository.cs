using Erp.Domain.DTO.ProductionAndLogistics.Purchase;

namespace Erp.Repository.Interfaces.Purchase
{
    public interface IInternalMemoReturnRepository
    {
        Task<string> GenerateNumber();
        Task<List<InternalMemoReturnListDTO>> List();
        Task<InternalMemoReturnModel?> Get(Guid id);
        Task<InternalMemoReturnModel> Create(InternalMemoReturnModel model, string username);
        Task<bool> Update(Guid id, InternalMemoReturnModel model, string username);
        Task<bool> Delete(Guid id);
    }
}
