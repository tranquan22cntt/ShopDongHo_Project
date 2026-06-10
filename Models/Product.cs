using System.Collections.Generic;

namespace ShopDongHo_Project.Models
{
    public class Product
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public decimal Price { get; set; }

        public string? Description { get; set; }

        public string? ImageUrl { get; set; }

        // ===== THÔNG TIN PHỤC VỤ AI TƯ VẤN =====

        public int? BrandId { get; set; }

        public int? CategoryId { get; set; }

        public string? Style { get; set; }

        public string? Material { get; set; }

        public string? MachineType { get; set; }

        public int Stock { get; set; } = 0;

        public int SoldCount { get; set; } = 0;

        // ===== LIÊN KẾT BẢNG =====

        public Brand? Brand { get; set; }

        public Category? Category { get; set; }

        public List<ProductImage>? ProductImages { get; set; }

        public List<AiRecommendation>? AiRecommendations { get; set; }

        public List<CustomerBehavior>? CustomerBehaviors { get; set; }

        public List<Wishlist>? Wishlists { get; set; }
    }
}