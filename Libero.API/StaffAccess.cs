using System.Security.Claims;
using Libero.API.Data;
using Libero.Shared.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace Libero.API;

// Ownership and role policies still run before this finer-grained staff check.
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class StaffAccessAttribute(Capability any) : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        if (!http.User.IsInRole("Staff")) return;
        var actor = int.Parse(http.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var db = http.RequestServices.GetRequiredService<AppDbContext>();
        var rights = await db.Users.Where(u => u.Id == actor && u.IsActive)
            .Select(u => u.Rights).SingleOrDefaultAsync(http.RequestAborted);
        if ((rights & any) == 0) context.Result = new ForbidResult();
    }
}