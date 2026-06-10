using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ShopDongHo_Project.Models
{
    [Table("ProductReviews")]
    public class ProductReview
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("product_id")]
        public int ProductId { get; set; }

        [Column("user_id")]
        public int UserId { get; set; }

        [Column("rating")]
        [Range(1, 5, ErrorMessage = "Số sao đánh giá phải từ 1 đến 5")]
        public int Rating { get; set; }

        [Column("comment")]
        [StringLength(1000, ErrorMessage = "Bình luận không được vượt quá 1000 ký tự")]
        public string? Comment { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // =====================================================
        // PHẦN TRẢ LỜI ĐÁNH GIÁ
        // ParentId = null: đây là đánh giá gốc
        // ParentId có giá trị: đây là phản hồi của admin/khách
        // =====================================================
        [Column("parent_id")]
        public int? ParentId { get; set; }

        [ForeignKey("ParentId")]
        public virtual ProductReview? Parent { get; set; }

        public virtual ICollection<ProductReview> Replies { get; set; } = new List<ProductReview>();

        // =====================================================
        // LIÊN KẾT BẢNG
        // =====================================================
        [ForeignKey("ProductId")]
        public virtual Product? Product { get; set; }

        [ForeignKey("UserId")]
        public virtual User? User { get; set; }
    }
}