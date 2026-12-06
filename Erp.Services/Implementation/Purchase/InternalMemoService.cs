using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Repository.Interfaces.Purchase;
using Erp.Services.Interfaces.Purchase;

namespace Erp.Services.Implementation.Purchase
{
    public class InternalMemoService(IInternalMemoRepository repository) : IInternalMemoService
    {
        public Task<string> GenerateNumber() => repository.GenerateNumber();
        public Task<List<InternalMemoListDTO>> GetMemos() => repository.GetMemos();
        public Task<InternalMemoModel?> GetMemo(Guid id) => repository.GetMemo(id);
        public Task<InternalMemoModel> Save(InternalMemoModel model, string username) => repository.Save(model, username);
        public Task<bool> Update(Guid id, InternalMemoModel model, string username) => repository.Update(id, model, username);
        public Task<bool> Delete(Guid id, string username) => repository.Delete(id, username);
    }
}
