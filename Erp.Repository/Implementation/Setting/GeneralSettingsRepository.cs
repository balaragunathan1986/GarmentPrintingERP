using Erp.Domain.DTO;
using Erp.Repository.Data;
using Erp.Repository.Interfaces.Setting;
using Microsoft.EntityFrameworkCore;

namespace Erp.Repository.Implementation.Setting
{
    public class GeneralSettingsRepository : IGeneralSettingsRepository
    {
        private readonly AppDBContext _dbcontext;

        public GeneralSettingsRepository(AppDBContext context)
        {
            _dbcontext = context;
        }

        public async Task<List<GeneralSettingsDTO>> GetGeneralSettings()
        {
            return await _dbcontext.GeneralSettings.AsNoTracking().ToListAsync();
        }

        public async Task<GeneralSettingsDTO?> GetGeneralSettings(int id)
        {
            return await _dbcontext.GeneralSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<GeneralSettingsDTO> Save(GeneralSettingsDTO settings)
        {
            ValidateExcessSettings(settings);
            var current = await _dbcontext.GeneralSettings.OrderBy(x => x.Id).FirstOrDefaultAsync();
            if (current != null)
            {
                current.EnableCuttingPercentage = settings.EnableCuttingPercentage;
                current.ShowQuotationRemarks = settings.ShowQuotationRemarks;
                current.EnableOutwardGatePassOnFirstPrint = settings.EnableOutwardGatePassOnFirstPrint;
                current.EnablePurchaseMail = settings.EnablePurchaseMail;
                current.EnablePurchaseInvoiceMail = settings.EnablePurchaseInvoiceMail;
                current.EnableOutwardMail = settings.EnableOutwardMail;
                current.EnableInvoiceMail = settings.EnableInvoiceMail;
                if (settings.AmendQuantityBeforeOutward.HasValue)
                    current.AmendQuantityBeforeOutward = settings.AmendQuantityBeforeOutward;
                current.PurchaseReceiptExcessPerQty = settings.PurchaseReceiptExcessPerQty;
                current.PurchaseReceiptExcessQty = settings.PurchaseReceiptExcessQty;
                await _dbcontext.SaveChangesAsync();
                return current;
            }

            settings.Id = 0;
            await _dbcontext.GeneralSettings.AddAsync(settings);
            await _dbcontext.SaveChangesAsync();
            return settings;
        }

        public async Task<GeneralSettingsDTO?> Update(GeneralSettingsDTO settings)
        {
            ValidateExcessSettings(settings);
            var existing = await _dbcontext.GeneralSettings.FirstOrDefaultAsync(x => x.Id == settings.Id)
                ?? await _dbcontext.GeneralSettings.OrderBy(x => x.Id).FirstOrDefaultAsync();
            if (existing == null)
                return null;

            existing.EnableCuttingPercentage = settings.EnableCuttingPercentage;
            existing.ShowQuotationRemarks = settings.ShowQuotationRemarks;
            existing.EnableOutwardGatePassOnFirstPrint = settings.EnableOutwardGatePassOnFirstPrint;
            existing.EnablePurchaseMail = settings.EnablePurchaseMail;
            existing.EnablePurchaseInvoiceMail = settings.EnablePurchaseInvoiceMail;
            existing.EnableOutwardMail = settings.EnableOutwardMail;
            existing.EnableInvoiceMail = settings.EnableInvoiceMail;
            if (settings.AmendQuantityBeforeOutward.HasValue)
                existing.AmendQuantityBeforeOutward = settings.AmendQuantityBeforeOutward;
            existing.PurchaseReceiptExcessPerQty = settings.PurchaseReceiptExcessPerQty;
            existing.PurchaseReceiptExcessQty = settings.PurchaseReceiptExcessQty;
            await _dbcontext.SaveChangesAsync();
            return existing;
        }

        public async Task<bool> Delete(int id)
        {
            var existing = await _dbcontext.GeneralSettings.FirstOrDefaultAsync(x => x.Id == id);
            if (existing == null)
                return false;

            _dbcontext.GeneralSettings.Remove(existing);
            await _dbcontext.SaveChangesAsync();
            return true;
        }

        private static void ValidateExcessSettings(GeneralSettingsDTO settings)
        {
            if (settings.PurchaseReceiptExcessPerQty < 0 || settings.PurchaseReceiptExcessPerQty > 999.99m
                || settings.PurchaseReceiptExcessQty < 0 || settings.PurchaseReceiptExcessQty > 9999999999999999.99m
                || decimal.Round(settings.PurchaseReceiptExcessPerQty, 2) != settings.PurchaseReceiptExcessPerQty
                || decimal.Round(settings.PurchaseReceiptExcessQty, 2) != settings.PurchaseReceiptExcessQty)
                throw new ArgumentException("Purchase receipt excess settings must be non-negative and have at most two decimal places.");
            if (settings.PurchaseReceiptExcessPerQty > 0 && settings.PurchaseReceiptExcessQty > 0)
                throw new ArgumentException("Set either purchase receipt excess percentage or quantity, not both.");
        }
    }
}
