using Libero.Shared.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Libero.API.Data;

public static class DataSeeder
{
    public static async Task SeedUsersAsync(AppDbContext db, IPasswordHasher<User> hasher, string password)
    {
        if (password.Length < 16) throw new InvalidOperationException("DemoPassword too short");
        foreach (var role in await db.Roles.ToListAsync())
        {
            var name = "demo." + role.RoleName.ToLowerInvariant();
            if (await db.Users.AnyAsync(u => u.Username == name)) continue;
            var user = new User { Username = name, FullName = name, RoleId = role.Id, CreatedAt = DateTime.UtcNow };
            user.PasswordHash = hasher.HashPassword(user, password);
            db.Users.Add(user);
        }
        await db.SaveChangesAsync();
    }

    private sealed class BookSeedItem
    {
        public int CategoryId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public string? Publisher { get; set; }
        public decimal Price { get; set; }
        public int StockQuantity { get; set; }
        public string? ImageUrl { get; set; }
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
    }

    public static async Task SeedBooksFromJsonAsync(AppDbContext context, string jsonFilePath)
    {
        var defaultCategory = await context.Categories.OrderBy(c => c.Id).FirstOrDefaultAsync();
        if (defaultCategory == null)
        {
            defaultCategory = new Category
            {
                CategoryName = "Sách tổng hợp",
                Description = "Danh mục mẫu"
            };
            context.Categories.Add(defaultCategory);
            await context.SaveChangesAsync();
        }

        if (await context.Books.AnyAsync()) return;

        var jsonString = await File.ReadAllTextAsync(jsonFilePath);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var seedItems = JsonSerializer.Deserialize<List<BookSeedItem>>(jsonString, options);

        if (seedItems == null || seedItems.Count == 0) return;

        var booksToInsert = new List<Book>();

        foreach (var item in seedItems)
        {
            if (string.IsNullOrWhiteSpace(item.Title)) continue;

            var cleanDesc = item.Description;
            if (!string.IsNullOrEmpty(cleanDesc))
            {
                var splitIdx = cleanDesc.IndexOf("#### Nội dung:", StringComparison.OrdinalIgnoreCase);
                if (splitIdx > 0)
                {
                    cleanDesc = cleanDesc[..splitIdx].Trim();
                }
            }

            var createdUtc = item.CreatedAt == default
                ? DateTime.UtcNow
                : item.CreatedAt.Kind == DateTimeKind.Utc
                    ? item.CreatedAt
                    : DateTime.SpecifyKind(item.CreatedAt, DateTimeKind.Utc);

            var publisher = string.IsNullOrWhiteSpace(item.Publisher)
                ? "Đang cập nhật"
                : item.Publisher.Trim();

            booksToInsert.Add(new Book
            {
                CategoryId = defaultCategory.Id,
                Title = item.Title.Trim(),
                Author = string.IsNullOrWhiteSpace(item.Author) ? "Đang cập nhật" : item.Author.Trim(),
                Publisher = publisher,
                Price = item.Price < 0 ? 0 : item.Price,
                StockQuantity = item.StockQuantity < 0 ? 0 : item.StockQuantity,
                ImageUrl = item.ImageUrl,
                Description = cleanDesc,
                IsActive = item.IsActive,
                CreatedAt = createdUtc
            });
        }

        if (booksToInsert.Count == 0) return;

        await context.Books.AddRangeAsync(booksToInsert);
        await context.SaveChangesAsync();
    }
}
