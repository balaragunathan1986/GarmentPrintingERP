using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Repository.Interfaces.Purchase;
using Erp.Services.Interfaces.Purchase;

namespace Erp.Services.Implementation.Purchase
{
    public class InternalMemoReturnService(IInternalMemoReturnRepository repository) : IInternalMemoReturnService
    {
        public Task<string> GenerateNumber() => repository.GenerateNumber();
        public Task<List<InternalMemoReturnListDTO>> List() => repository.List();
        public Task<InternalMemoReturnModel?> Get(Guid id) => repository.Get(id);
        public Task<InternalMemoReturnModel> Create(InternalMemoReturnModel model, string username) => repository.Create(model, username);
        public Task<bool> Update(Guid id, InternalMemoReturnModel model, string username) => repository.Update(id, model, username);
        public Task<bool> Delete(Guid id) => repository.Delete(id);
    }
}
