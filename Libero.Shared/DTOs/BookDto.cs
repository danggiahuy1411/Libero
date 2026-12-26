using System;
using System.Collections.Generic;
using System.Text;

namespace Libero.Shared.DTOs
{
    public class BookDto
    {
        public bool IsFavorite { get; set; }
        public long Sold { get; set; }
        public int ReviewCount { get; set; }
        public double Rating { get; set; }
        public string Popularity => ReviewCount == 0 ? $"Đã bán {Sold:N0}" : $"★ {Rating:0.0} ({ReviewCount})   ·   Đã bán {Sold:N0}";
        public string FavoriteLabel => IsFavorite ? "♥ Đã lưu" : "♡ Yêu thích";
        public int Id { get; set; }
        public int CategoryId { get; set; }
        public string Category { get; set; } = string.Empty;
        public string[] Genres { get; set; } = [];
        public string GenreText => string.Join(", ", Genres);
        public string Title { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public string Publisher { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int StockQuantity { get; set; }
        public string? ImageUrl { get; set; }
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
