using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ShopDongHo_Project.Models
{
    [Table("Orders")]
    public class Order
    {
        [Key]
        public int Id { get; set; }

        [Column("user_id")]
        public int UserId { get; set; }

        [Column("order_date")]
        public DateTime OrderDate { get; set; } = DateTime.Now;

        [Column("total_price")]
        public decimal TotalPrice { get; set; }

        [Column("status")]
        public string Status { get; set; } = "Chờ xử lý";

        // Thông tin khách nhập khi thanh toán thủ công
        [Column("payment_name")]
        public string? PaymentName { get; set; }

        [Column("payment_phone")]
        public string? PaymentPhone { get; set; }

        [Column("payment_note")]
        public string? PaymentNote { get; set; }

        [Column("payment_method")]
        public string? PaymentMethod { get; set; }

        [ForeignKey("UserId")]
        public virtual User? User { get; set; }

        public virtual ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();
    }
}