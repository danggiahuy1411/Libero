using System.ComponentModel.DataAnnotations;

namespace Libero.Shared.DTOs;

public record AdminUser(int Id, string Username, string FullName, string? Phone, string? Email,
    DateTime CreatedAt, string RoleName, bool IsActive, Guid AccessVersion);

public record CreateStaff([Required, MaxLength(50)] string Username,
    [Required, MaxLength(100)] string FullName, [Required, RegularExpression(ShopRules.PhonePattern)] string Phone,
    [Required, StringLength(128, MinimumLength = 8)] string Password);
public record ChangeAccess([Required] string RoleName, bool IsActive, Guid AccessVersion);
public record Taxon(int Id, string Name, int BookCount);
public record TermEdit([Required, MaxLength(100)] string Name, string? PreviousName);
public record ClassifiedBook(int Id, string Title, int CategoryId, int[] GenreIds, Guid Revision);
public record Classification(int CategoryId, [Required] int[] GenreIds, Guid Revision);
public record CatalogSetup(List<Taxon> Categories, List<Taxon> Genres, List<ClassifiedBook> Books);
public record Activity(DateTime CreatedAt, string Username, string Action);
public record SalesPoint(DateOnly Date, decimal Revenue, int Sales);
public record ProductSales(int BookId, string Title, long Units, decimal Revenue);
public record StaffSales(string Username, int Orders, decimal Revenue);
public record StockSummary(string Category, int Titles, long Units, int Low, int Empty, decimal RetailValue);
public record SalesReport(DateOnly From, DateOnly To, DateTime GeneratedAt, decimal Revenue,
    decimal PriorRevenue, int Completed, int Created, int Cancelled, int Customers, int Staff,
    int Admins, int Locked, List<SalesPoint> Trend, List<ProductSales> Products,
    List<StaffSales> ByStaff, List<StockSummary> Stock, List<Activity> Recent, int Returned = 0);
