using System;
using System.ComponentModel.DataAnnotations;

namespace ShopDongHo_Project.Models
{
    public class ProductImage
    {
        public int Id { get; set; }

        public int ProductId { get; set; }

        [Required]
        [StringLength(255)]
        public string ImageUrl { get; set; } = string.Empty;

        public bool IsMain { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public Product? Product { get; set; }
    }
}