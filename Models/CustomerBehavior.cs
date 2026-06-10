using System;
using System.ComponentModel.DataAnnotations;

namespace ShopDongHo_Project.Models
{
    public class CustomerBehavior
    {
        public int Id { get; set; }

        public int? UserId { get; set; }

        public int? ProductId { get; set; }

        [Required]
        [StringLength(50)]
        public string ActionType { get; set; } = string.Empty;

        [StringLength(255)]
        public string? Keyword { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public User? User { get; set; }

        public Product? Product { get; set; }
    }
}