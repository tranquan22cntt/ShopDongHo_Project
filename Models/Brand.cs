using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ShopDongHo_Project.Models
{
    public class Brand
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Country { get; set; }

        [StringLength(255)]
        public string? Description { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public List<Product>? Products { get; set; }
    }
}