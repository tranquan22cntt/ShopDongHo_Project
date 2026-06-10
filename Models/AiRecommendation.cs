using System;
using System.ComponentModel.DataAnnotations;

namespace ShopDongHo_Project.Models
{
    public class AiRecommendation
    {
        public int Id { get; set; }

        public int? UserId { get; set; }

        public int ProductId { get; set; }

        public string? Question { get; set; }

        [StringLength(500)]
        public string? Reason { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public User? User { get; set; }

        public Product? Product { get; set; }
    }
}