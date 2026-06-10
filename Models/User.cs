using System;
using System.ComponentModel.DataAnnotations;

namespace ShopDongHo_Project.Models
{
    public class User
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập họ tên")]
        [StringLength(100)]
        [Display(Name = "Họ và Tên")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập Email")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        [StringLength(100)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
        [DataType(DataType.Password)]
        [StringLength(255)]
        [MinLength(6, ErrorMessage = "Mật khẩu phải từ 6 ký tự trở lên")]
        public string Password { get; set; } = string.Empty;

        [StringLength(20)]
        public string Role { get; set; } = "Customer";

        // --- QUẢN LÝ TRẠNG THÁI TÀI KHOẢN ---
        public bool IsLocked { get; set; } = false;

        [StringLength(255)]
        [Display(Name = "Lý do khóa")]
        public string? ReasonLocked { get; set; }

        [Display(Name = "Ngày tham gia")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [Display(Name = "Lần đăng nhập gần nhất")]
        public DateTime? LastLogin { get; set; }

        // --- THÔNG TIN CHI TIẾT ---
        [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
        [StringLength(15, ErrorMessage = "Số điện thoại không quá 15 số")]
        [Phone(ErrorMessage = "Số điện thoại không đúng định dạng")]
        [Display(Name = "Số điện thoại")]
        public string? Phone { get; set; }

        [StringLength(255, ErrorMessage = "Địa chỉ không quá 255 ký tự")]
        [Display(Name = "Địa chỉ")]
        public string? Address { get; set; }
    }
}