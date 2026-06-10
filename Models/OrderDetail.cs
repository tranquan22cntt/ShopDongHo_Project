using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ShopDongHo_Project.Models
{
    [Table("OrderDetails")]
    public class OrderDetail
    {
        [Key]
        public int Id { get; set; }

        [Column("order_id")]
        public int OrderId { get; set; }

        [Column("product_id")]
        public int ProductId { get; set; }

        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Số lượng phải ít nhất là 1")]
        [Column("quantity")]
        public int Quantity { get; set; }

        [Required]
        [Column("price", TypeName = "decimal(18,2)")]
        public decimal Price { get; set; }

        // --- THUỘC TÍNH BỔ SUNG (KHÔNG LƯU VÀO DB) ---
        // Thuộc tính này giúp bạn gọi @item.SubTotal ở View để hiện (Giá * Số lượng) ngay lập tức
        [NotMapped]
        public decimal SubTotal => Quantity * Price;

        // --- LIÊN KẾT (NAVIGATION PROPERTIES) ---

        // Liên kết ngược lại bảng Order
        [ForeignKey("OrderId")]
        public virtual Order? Order { get; set; }

        // Liên kết với bảng Product để lấy tên/ảnh sản phẩm
        [ForeignKey("ProductId")]
        public virtual Product? Product { get; set; }
    }
}