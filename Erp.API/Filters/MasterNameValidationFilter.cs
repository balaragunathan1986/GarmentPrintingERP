using System.Data;
using Erp.Domain.DTO;
using Erp.Domain.Model;
using Erp.Repository.Data;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Erp.API.Filters;

public sealed class MasterNameValidationFilter(AppDBContext db, ILogger<MasterNameValidationFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.ActionDescriptor is not ControllerActionDescriptor action
            || action.ControllerTypeInfo.Namespace != "Erp.API.Controllers.v1.Master"
            || !(HttpMethods.IsPost(context.HttpContext.Request.Method) || HttpMethods.IsPut(context.HttpContext.Request.Method)))
        {
            await next();
            return;
        }

        var model = context.ActionArguments.Values.FirstOrDefault(value => value is CompanyDTO or SupplierDTO or ItemDTO
            or StyleDTO or ColorDTO or SizeDTO or UomDTO or PaymentModeDTO or DepartmentDTO or DesignationDTO
            or EmployeeDTO or ChargeDTO);
        if (model == null)
        {
            await next();
            return;
        }

        var updating = HttpMethods.IsPut(context.HttpContext.Request.Method);
        var cancellation = context.HttpContext.RequestAborted;
        ActionExecutedContext? executed = null;
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellation);
            var lockName = $"MasterName:{model.GetType().Name}";
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock @Resource = {lockName}, @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction', @LockTimeout = 10000;
                IF @result < 0 THROW 51000, 'Unable to acquire master name validation lock.', 1;
                """, cancellation);
            var label = await DuplicateNameAsync(model, updating, cancellation);
            if (label != null)
            {
                context.Result = new OkObjectResult(ApiResponse<string>.ErrorResponse(null, $"{label} already exists."));
                return;
            }

            executed = await next();
            if (executed.Exception == null
                && executed.Result is not IStatusCodeActionResult { StatusCode: >= 400 }
                && executed.Result is not ObjectResult { Value: IApiResponse { success: false } })
                await transaction.CommitAsync(cancellation);
        }
        catch (SqlException error)
        {
            logger.LogError(error, "Unable to verify or save the master name.");
            var result = new OkObjectResult(ApiResponse<string>.ErrorResponse(null, "Unable to verify or save the name. Please try again."));
            if (executed == null)
                context.Result = result;
            else
                executed.Result = result;
        }
    }

    private async Task<string?> DuplicateNameAsync(object model, bool updating, CancellationToken cancellation)
    {
        static string Normalize(string? name) => (name ?? string.Empty).Trim().ToUpperInvariant();
        switch (model)
        {
            case CompanyDTO m when Normalize(m.Company_Name) is var name && name.Length > 0:
                return await db.Company.AnyAsync(x => !x.IsDeleted && x.Id != (updating ? m.Id : 0) && x.Company_Name != null && x.Company_Name.Trim().ToUpper() == name, cancellation) ? "Company name" : null;
            case SupplierDTO m when Normalize(m.Supplier_Name) is var name && name.Length > 0:
                return await db.Supplier.AnyAsync(x => !x.IsDeleted && x.Id != (updating ? m.Id : 0) && x.Supplier_Name != null && x.Supplier_Name.Trim().ToUpper() == name, cancellation) ? "Supplier name" : null;
            case ItemDTO m when Normalize(m.Item_Name) is var name && name.Length > 0:
                return await db.Item.AnyAsync(x => x.DeletedAt == null && x.Id != (updating ? m.Id : 0) && x.Item_Name.Trim().ToUpper() == name, cancellation) ? "Item name" : null;
            case StyleDTO m when Normalize(m.Style) is var name && name.Length > 0:
                return await db.Style.AnyAsync(x => !x.IsDeleted && x.DeletedAt == null && x.Id != (updating ? m.Id : 0) && x.Style.Trim().ToUpper() == name, cancellation) ? "Style name" : null;
            case ColorDTO m when Normalize(m.Color_Name) is var name && name.Length > 0:
                return await db.Color.AnyAsync(x => !x.IsDeleted && x.Id != (updating ? m.Id : 0) && x.Color_Name != null && x.Color_Name.Trim().ToUpper() == name, cancellation) ? "Color name" : null;
            case SizeDTO m when Normalize(m.Size_Name) is var name && name.Length > 0:
                return await db.Size.AnyAsync(x => !x.IsDeleted && (!updating || x.Size_Id != m.Size_Id) && x.Size_Name != null && x.Size_Name.Trim().ToUpper() == name, cancellation) ? "Size name" : null;
            case UomDTO m when Normalize(m.Uom) is var name && name.Length > 0:
                return await db.Uom.AnyAsync(x => !x.IsDeleted && x.Id != (updating ? m.Id : 0) && x.Uom != null && x.Uom.Trim().ToUpper() == name, cancellation) ? "Unit of measurement" : null;
            case PaymentModeDTO m when Normalize(m.PaymentMode) is var name && name.Length > 0:
                return await db.PaymentMode.AnyAsync(x => !x.IsDeleted && x.Id != (updating ? m.Id : 0) && x.PaymentMode != null && x.PaymentMode.Trim().ToUpper() == name, cancellation) ? "Payment mode" : null;
            case DepartmentDTO m when Normalize(m.DepartmentName) is var name && name.Length > 0:
                return await db.Department.AnyAsync(x => !x.IsDeleted && x.Id != (updating ? m.Id : 0) && x.DepartmentName.Trim().ToUpper() == name, cancellation) ? "Department name" : null;
            case DesignationDTO m when Normalize(m.DesignationName) is var name && name.Length > 0:
                return await db.Designation.AnyAsync(x => !x.IsDeleted && x.Id != (updating ? m.Id : 0) && x.DesignationName.Trim().ToUpper() == name, cancellation) ? "Designation name" : null;
            case EmployeeDTO m when Normalize(m.DisplayName) is var name && name.Length > 0:
                return await db.Employee.AnyAsync(x => !x.IsDeleted && x.Id != (updating ? m.Id : 0) && x.DisplayName != null && x.DisplayName.Trim().ToUpper() == name, cancellation) ? "Employee display name" : null;
            case ChargeDTO m when Normalize(m.ChargeName) is var name && name.Length > 0:
                return await db.Charge.AnyAsync(x => !x.IsDeleted && x.Id != (updating ? m.Id : 0) && x.ChargeName != null && x.ChargeName.Trim().ToUpper() == name, cancellation) ? "Charge name" : null;
            default:
                return null;
        }
    }
}
