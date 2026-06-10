namespace ShopDongHo_Project.Models
{
    public class ErrorViewModel
    {
        // Mã định danh của yêu cầu lỗi
        public string? RequestId { get; set; }

        // Trả về true nếu có RequestId để hiển thị lên màn hình
        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
    }
}