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

builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.AddControllers();
if (!builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole();
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
}
builder.Services.AddMemoryCache();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("credentials", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddSingleton<Sessions>();
builder.Services.AddHostedService<PaymentExpiry>();
builder.Services.AddSingleton<CustomerMail>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<CustomerMail>());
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
// Leave PostgreSQL capacity for health checks, backups and administrative connections.
var database = new Npgsql.NpgsqlConnectionStringBuilder(connectionString);
if (!database.ShouldSerialize("Maximum Pool Size"))
    database.MaxPoolSize = 60;
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(database.ConnectionString));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();

    if (app.Environment.IsProduction() && !await dbContext.Users.AnyAsync())
    {
        var password = builder.Configuration["InitialAdminPassword"];
        if (string.IsNullOrWhiteSpace(password) || password.Length is < 16 or > 64)
            throw new InvalidOperationException("Set InitialAdminPassword (16-64 characters) for the first start.");
        var role = await dbContext.Roles.SingleAsync(r => r.RoleName == "Admin");
        var admin = new User { Username = "admin", FullName = "Quản trị viên", RoleId = role.Id, CreatedAt = DateTime.UtcNow };
        admin.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(admin, password);
        dbContext.Users.Add(admin);
        await dbContext.SaveChangesAsync();
    }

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

if (app.Configuration["GatewayIP"] is { Length: > 0 } gateway)
{
    var headers = new ForwardedHeadersOptions
    {
        ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
                           Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
        ForwardLimit = 1
    };
    headers.KnownProxies.Add(System.Net.IPAddress.Parse(gateway));
    app.UseForwardedHeaders(headers);
}
app.UseExceptionHandler();
if (!app.Environment.IsDevelopment() && !app.Configuration.GetValue<bool>("LocalProxy"))
    app.UseHttpsRedirection();

app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ready" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable)).AllowAnonymous();
app.UseRateLimiter();
app.UseAuthentication();

app.Use(async (context,next) =>
{
    var user = context.User;
    if (!(user.IsInRole("Admin") || user.IsInRole("Staff")) || context.Request.Method is "GET" or "HEAD" or "OPTIONS" ||
        context.GetEndpoint() == null)
    {
        await next(context);
        return;
    }
    var status = 500;
    try
    {
        await next(context);
        status = context.Response.StatusCode;
    }
    finally
    {
        // Isolate the audit write from uncommitted changes in a rejected request.
        await using var scope = app.Services.CreateAsyncScope();
        var audit = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
        var target = context.Request.RouteValues["id"];
        audit.AuditEntries.Add(new AuditEntry {
            ActorId = int.Parse(user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value),
            Role = user.IsInRole("Admin") ? "Admin" : "Staff",
            Action = $"{context.Request.Method} {route} {target}", Status = status
        });
        await audit.SaveChangesAsync();
    }
});
app.UseAuthorization();

app.MapControllers();

await app.RunAsync();
