using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Libero.API;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Libero.API.Data;
using Libero.Shared.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("credentials", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddSingleton<Sessions>();
builder.Services.AddAuthentication("Bearer")
    .AddScheme<AuthenticationSchemeOptions, SessionAuthentication>("Bearer", _ => { });
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser().RequireRole("Customer", "Staff", "Admin").Build();
});
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Configure DefaultConnection or run dev.ps1 for local development.");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();

    if (app.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("SeedDemo"))
    {
        await DataSeeder.SeedBooksFromJsonAsync(dbContext, Path.Combine(AppContext.BaseDirectory, "Data", "books.json"));
        await DataSeeder.SeedUsersAsync(dbContext, scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>(),
            builder.Configuration["DemoPassword"] ?? throw new InvalidOperationException("Missing DemoPassword"));
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

await app.RunAsync();
