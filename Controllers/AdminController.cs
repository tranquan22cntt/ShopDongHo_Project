using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ShopDongHo_Project.Models;

namespace ShopDongHo_Project.Controllers
{
    // ==========================================================
    // CLASS REQUEST MODELS
    // ==========================================================
    public class CartItemRequest
    {
        public int Id { get; set; }

        public string? Name { get; set; }

        public decimal Price { get; set; }

        public string? Img { get; set; }

        public int Quantity { get; set; } = 1;
    }

    public class OrderRequest
    {
        public List<CartItemRequest>? Cart { get; set; }

        public string? PaymentMethod { get; set; }

        public string? CouponCode { get; set; }
    }

    public class CouponValidateRequest
    {
        public string? Code { get; set; }

        public decimal Subtotal { get; set; }
    }

    public class GenerateCouponRequest
    {
        public string? CampaignType { get; set; }

        public int DurationDays { get; set; } = 7;

        public string? Note { get; set; }
    }

    public class CreateCouponRequest
    {
        public string? Code { get; set; }

        public int DiscountPercent { get; set; }

        public decimal DiscountAmount { get; set; }

        public DateTime? StartDate { get; set; }

        public DateTime? EndDate { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public class GenerateReviewReplyRequest
    {
        public string? ProductName { get; set; }

        public string? CustomerName { get; set; }

        public string? Comment { get; set; }

        public int Rating { get; set; }
    }

    public class InventoryAiSuggestion
    {
        public Product Product { get; set; } = new Product();

        public string Title { get; set; } = "";

        public string Message { get; set; } = "";

        public string ActionText { get; set; } = "";

        public string PriorityClass { get; set; } = "";

        public int SuggestedImportQuantity { get; set; }
    }

    // ==========================================================
    // ADMIN CONTROLLER CHÍNH
    // ==========================================================
    public class AdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly System.Net.Http.HttpClient _httpClient;

        public AdminController(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
            _httpClient = new System.Net.Http.HttpClient();
        }

        private bool IsAdmin()
        {
            return HttpContext.Session.GetString("UserRole") == "Admin";
        }

        // ==========================================================
        // 1. DASHBOARD ADMIN
        // ==========================================================
        [Route("Admin")]
        [Route("Admin/Index")]
        public async Task<IActionResult> Index(string revenueMode = "week", int offset = 0)
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Login", "Account");
            }

            if (string.IsNullOrWhiteSpace(revenueMode))
            {
                revenueMode = "week";
            }

            revenueMode = revenueMode.Trim().ToLower();

            var allowedModes = new[] { "week", "month", "year" };

            if (!allowedModes.Contains(revenueMode))
            {
                revenueMode = "week";
            }

            if (offset < 0)
            {
                offset = 0;
            }

            var successStatuses = new[]
            {
                "Đã giao thành công",
                "Đã thanh toán",
                "Đã giao"
            };

            var allOrders = await _context.Orders.ToListAsync();

            var successfulOrders = allOrders
                .Where(o => successStatuses.Contains(o.Status))
                .ToList();

            ViewBag.TotalOrders = allOrders.Count;
            ViewBag.TotalCustomers = await _context.Users.CountAsync(u => u.Role == "Customer");
            ViewBag.TotalProducts = await _context.Products.CountAsync();

            ViewBag.TotalSuccessfulOrders = successfulOrders.Count;
            ViewBag.TotalRevenue = successfulOrders.Sum(o => o.TotalPrice);

            ViewBag.PendingOrders = allOrders.Count(o => o.Status == "Chờ xử lý");
            ViewBag.WaitingConfirmOrders = allOrders.Count(o => o.Status == "Chờ xác nhận thanh toán");
            ViewBag.CancelledOrders = allOrders.Count(o => o.Status == "Đã hủy");

            var revenueChart = BuildRevenueChart(successfulOrders, revenueMode, offset);

            ViewBag.CurrentRevenueMode = revenueMode;
            ViewBag.CurrentOffset = offset;
            ViewBag.PreviousOffset = offset + 1;
            ViewBag.NextOffset = offset > 0 ? offset - 1 : 0;
            ViewBag.CanGoNext = offset > 0;

            ViewBag.RevenueChartTitle = revenueChart.Title;
            ViewBag.RevenuePeriodText = revenueChart.PeriodText;
            ViewBag.RevenueChartLabels = revenueChart.Items.Select(x => x.Label).ToList();
            ViewBag.RevenueChartData = revenueChart.Items.Select(x => x.Total).ToList();
            ViewBag.RevenuePeriodTotal = revenueChart.Items.Sum(x => x.Total);

            ViewBag.OrderStatusLabels = new List<string>
            {
                "Chờ xử lý",
                "Chờ xác nhận",
                "Thành công",
                "Đã hủy"
            };

            ViewBag.OrderStatusData = new List<int>
            {
                allOrders.Count(o => o.Status == "Chờ xử lý"),
                allOrders.Count(o => o.Status == "Chờ xác nhận thanh toán"),
                successfulOrders.Count,
                allOrders.Count(o => o.Status == "Đã hủy")
            };

            var recentOrders = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .OrderByDescending(o => o.OrderDate)
                .Take(6)
                .ToListAsync();

            return View(recentOrders);
        }

        // ==========================================================
        // HÀM TẠO DỮ LIỆU BIỂU ĐỒ DOANH THU
        // ==========================================================
        private RevenueChartResult BuildRevenueChart(
            List<Order> successfulOrders,
            string revenueMode,
            int offset)
        {
            DateTime today = DateTime.Today;

            if (revenueMode == "month")
            {
                return BuildMonthlyRevenueChart(successfulOrders, today, offset);
            }

            if (revenueMode == "year")
            {
                return BuildYearlyRevenueChart(successfulOrders, today, offset);
            }

            return BuildWeeklyRevenueChart(successfulOrders, today, offset);
        }

        private RevenueChartResult BuildWeeklyRevenueChart(
            List<Order> successfulOrders,
            DateTime today,
            int offset)
        {
            var result = new RevenueChartResult();

            int diff = (7 + (today.DayOfWeek - DayOfWeek.Monday)) % 7;

            DateTime startOfThisWeek = today.AddDays(-diff);
            DateTime startOfTargetWeek = startOfThisWeek.AddDays(-7 * offset);
            DateTime endOfTargetWeek = startOfTargetWeek.AddDays(6);

            result.Title = offset switch
            {
                0 => "Biểu đồ doanh thu tuần này",
                1 => "Biểu đồ doanh thu tuần trước",
                _ => $"Biểu đồ doanh thu {offset} tuần trước"
            };

            result.PeriodText = $"{startOfTargetWeek:dd/MM/yyyy} - {endOfTargetWeek:dd/MM/yyyy}";

            for (int i = 0; i < 7; i++)
            {
                DateTime day = startOfTargetWeek.AddDays(i);

                result.Items.Add(new RevenueChartItem
                {
                    Label = GetVietnameseDayName(day.DayOfWeek) + " " + day.ToString("dd/MM"),
                    Total = successfulOrders
                        .Where(o => o.OrderDate.Date == day.Date)
                        .Sum(o => o.TotalPrice)
                });
            }

            return result;
        }

        private RevenueChartResult BuildMonthlyRevenueChart(
            List<Order> successfulOrders,
            DateTime today,
            int offset)
        {
            var result = new RevenueChartResult();

            DateTime targetMonth = new DateTime(today.Year, today.Month, 1).AddMonths(-offset);
            int daysInMonth = DateTime.DaysInMonth(targetMonth.Year, targetMonth.Month);

            result.Title = offset switch
            {
                0 => "Biểu đồ doanh thu tháng này",
                1 => "Biểu đồ doanh thu tháng trước",
                _ => $"Biểu đồ doanh thu {offset} tháng trước"
            };

            result.PeriodText = $"Tháng {targetMonth.Month:00}/{targetMonth.Year}";

            for (int i = 0; i < daysInMonth; i++)
            {
                DateTime day = targetMonth.AddDays(i);

                result.Items.Add(new RevenueChartItem
                {
                    Label = day.ToString("dd/MM"),
                    Total = successfulOrders
                        .Where(o => o.OrderDate.Date == day.Date)
                        .Sum(o => o.TotalPrice)
                });
            }

            return result;
        }

        private RevenueChartResult BuildYearlyRevenueChart(
            List<Order> successfulOrders,
            DateTime today,
            int offset)
        {
            var result = new RevenueChartResult();

            int targetYear = today.Year - offset;

            result.Title = offset switch
            {
                0 => "Biểu đồ doanh thu năm nay",
                1 => "Biểu đồ doanh thu năm trước",
                _ => $"Biểu đồ doanh thu {offset} năm trước"
            };

            result.PeriodText = $"Năm {targetYear}";

            for (int month = 1; month <= 12; month++)
            {
                result.Items.Add(new RevenueChartItem
                {
                    Label = "Tháng " + month,
                    Total = successfulOrders
                        .Where(o => o.OrderDate.Year == targetYear &&
                                    o.OrderDate.Month == month)
                        .Sum(o => o.TotalPrice)
                });
            }

            return result;
        }

        private string GetVietnameseDayName(DayOfWeek dayOfWeek)
        {
            return dayOfWeek switch
            {
                DayOfWeek.Monday => "T2",
                DayOfWeek.Tuesday => "T3",
                DayOfWeek.Wednesday => "T4",
                DayOfWeek.Thursday => "T5",
                DayOfWeek.Friday => "T6",
                DayOfWeek.Saturday => "T7",
                DayOfWeek.Sunday => "CN",
                _ => ""
            };
        }

        private class RevenueChartResult
        {
            public string Title { get; set; } = "";

            public string PeriodText { get; set; } = "";

            public List<RevenueChartItem> Items { get; set; } = new List<RevenueChartItem>();
        }

        private class RevenueChartItem
        {
            public string Label { get; set; } = "";

            public decimal Total { get; set; }
        }

        // ==========================================================
        // 2. TRANG DOANH THU
        // ==========================================================
        [Route("Admin/Revenue")]
        public async Task<IActionResult> Revenue(string revenueMode = "week", int offset = 0)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            if (string.IsNullOrWhiteSpace(revenueMode))
            {
                revenueMode = "week";
            }

            revenueMode = revenueMode.Trim().ToLower();

            var allowedModes = new[] { "week", "month", "year" };

            if (!allowedModes.Contains(revenueMode))
            {
                revenueMode = "week";
            }

            if (offset < 0)
            {
                offset = 0;
            }

            var successStatuses = new[]
            {
        "Đã giao thành công",
        "Đã thanh toán",
        "Đã giao"
    };

            var successfulOrders = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .Where(o => successStatuses.Contains(o.Status))
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            var allOrders = await _context.Orders.ToListAsync();

            ViewBag.TotalRevenue = successfulOrders.Sum(o => o.TotalPrice);
            ViewBag.TotalSuccessfulOrders = successfulOrders.Count;
            ViewBag.TotalOrders = allOrders.Count;
            ViewBag.PendingOrders = allOrders.Count(o => o.Status == "Chờ xử lý");
            ViewBag.WaitingConfirmOrders = allOrders.Count(o => o.Status == "Chờ xác nhận thanh toán");
            ViewBag.CancelledOrders = allOrders.Count(o => o.Status == "Đã hủy");

            var revenueChart = BuildRevenueChart(successfulOrders, revenueMode, offset);

            ViewBag.CurrentRevenueMode = revenueMode;
            ViewBag.CurrentOffset = offset;
            ViewBag.PreviousOffset = offset + 1;
            ViewBag.NextOffset = offset > 0 ? offset - 1 : 0;
            ViewBag.CanGoNext = offset > 0;

            ViewBag.RevenueChartTitle = revenueChart.Title;
            ViewBag.RevenuePeriodText = revenueChart.PeriodText;
            ViewBag.RevenueChartLabels = revenueChart.Items.Select(x => x.Label).ToList();
            ViewBag.RevenueChartData = revenueChart.Items.Select(x => x.Total).ToList();
            ViewBag.RevenuePeriodTotal = revenueChart.Items.Sum(x => x.Total);

            return View(successfulOrders);
        }

        // ==========================================================
        // 3. QUẢN LÝ KHÁCH HÀNG
        // ==========================================================
        [Route("Admin/Customers")]
        public async Task<IActionResult> Customers()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var customers = await _context.Users
                .Where(u => u.Role == "Customer")
                .OrderByDescending(u => u.Id)
                .ToListAsync();

            return View(customers);
        }

        // ==========================================================
        // KHÓA / MỞ KHÓA TÀI KHOẢN KHÁCH HÀNG
        // ==========================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("Admin/ToggleLock/{id}")]
        public async Task<IActionResult> ToggleLock(int id)
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Login", "Account");
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == id);

            if (user == null)
            {
                TempData["Error"] = "Không tìm thấy tài khoản khách hàng.";
                return RedirectToAction("Customers");
            }

            if (user.Role == "Admin")
            {
                TempData["Error"] = "Không thể khóa tài khoản Admin.";
                return RedirectToAction("Customers");
            }

            user.IsLocked = !user.IsLocked;

            if (user.IsLocked)
            {
                user.ReasonLocked = "Tài khoản bị khóa bởi quản trị viên.";
                TempData["Success"] = "Đã khóa tài khoản khách hàng.";
            }
            else
            {
                user.ReasonLocked = null;
                TempData["Success"] = "Đã mở khóa tài khoản khách hàng.";
            }

            _context.Users.Update(user);
            await _context.SaveChangesAsync();

            return RedirectToAction("Customers");
        }

        // ==========================================================
        // 4. QUẢN LÝ ĐƠN HÀNG
        // ==========================================================
        [Route("Admin/Orders")]
        public async Task<IActionResult> Orders()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var orders = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }

        // ==========================================================
        // 5. CHI TIẾT ĐƠN HÀNG
        // ==========================================================
        [Route("Admin/OrderDetails/{id}")]
        public async Task<IActionResult> OrderDetails(int id)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var order = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        // ==========================================================
        // 6. CẬP NHẬT TRẠNG THÁI ĐƠN HÀNG
        // ==========================================================
        [HttpPost]
        [Route("Admin/UpdateOrderStatus")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> UpdateOrderStatus(int orderId, string status)
        {
            if (!IsAdmin())
            {
                return RedirectToAction("Login", "Account");
            }

            if (orderId <= 0)
            {
                TempData["Error"] = "Mã đơn hàng không hợp lệ.";
                return RedirectToAction("Orders");
            }

            if (string.IsNullOrWhiteSpace(status))
            {
                TempData["Error"] = "Bạn chưa chọn trạng thái đơn hàng.";
                return RedirectToAction("OrderDetails", new { id = orderId });
            }

            status = status.Trim();

            if (status == "Đã giao thành công")
            {
                status = "Đã thanh toán";
            }

            var allowedStatuses = new[]
            {
                "Chờ xử lý",
                "Chờ xác nhận thanh toán",
                "Đã thanh toán",
                "Đã giao thành công",
                "Đã hủy"
            };

            if (!allowedStatuses.Contains(status))
            {
                TempData["Error"] = "Trạng thái không hợp lệ: " + status;
                return RedirectToAction("OrderDetails", new { id = orderId });
            }

            var order = await _context.Orders
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null)
            {
                TempData["Error"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction("Orders");
            }

            order.Status = status;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật trạng thái đơn hàng thành công.";

            return RedirectToAction("OrderDetails", new { id = orderId });
        }

        // ==========================================================
        // 7. ADMIN XÁC NHẬN THANH TOÁN + GỬI HÓA ĐƠN MAIL
        // ==========================================================
        [HttpPost]
        [Route("Admin/ConfirmPayment")]
        public async Task<IActionResult> ConfirmPayment(int orderId)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var order = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null)
            {
                TempData["Error"] = "Không tìm thấy đơn hàng cần xác nhận.";
                return RedirectToAction("Orders");
            }

            if (order.Status != "Chờ xác nhận thanh toán")
            {
                TempData["Error"] = "Chỉ xác nhận được đơn hàng đang chờ xác nhận thanh toán.";
                return RedirectToAction("Orders");
            }

            order.Status = "Đã thanh toán";

            _context.Orders.Update(order);
            await _context.SaveChangesAsync();

            try
            {
                await SendInvoiceEmail(order);
                TempData["Success"] = "Đã xác nhận thanh toán thành công và gửi hóa đơn qua email.";
            }
            catch (Exception ex)
            {
                TempData["Success"] = "Đã xác nhận thanh toán thành công.";
                TempData["Error"] = "Nhưng gửi email thất bại: " + ex.Message;
            }

            return RedirectToAction("Orders");
        }

        // ==========================================================
        // 8. KIỂM TRA MÃ GIẢM GIÁ
        // ==========================================================
        [HttpPost]
        [Route("Admin/ValidateCoupon")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> ValidateCoupon([FromBody] CouponValidateRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Code))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Vui lòng nhập mã giảm giá."
                });
            }

            if (request.Subtotal <= 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Giỏ hàng không hợp lệ."
                });
            }

            string code = request.Code.Trim().ToUpper();

            var coupon = await _context.Coupons
                .FirstOrDefaultAsync(c => c.Code.ToUpper() == code);

            if (coupon == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã giảm giá không tồn tại."
                });
            }

            if (!coupon.IsActive)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã giảm giá hiện đã bị tắt."
                });
            }

            DateTime today = DateTime.Today;

            if (coupon.StartDate.HasValue && coupon.StartDate.Value.Date > today)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã giảm giá chưa đến ngày sử dụng."
                });
            }

            if (coupon.EndDate.HasValue && coupon.EndDate.Value.Date < today)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã giảm giá đã hết hạn."
                });
            }

            decimal discountAmount = CalculateCouponDiscount(coupon, request.Subtotal);

            if (discountAmount <= 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã giảm giá chưa có giá trị giảm."
                });
            }

            decimal finalTotal = request.Subtotal - discountAmount;

            return Ok(new
            {
                success = true,
                code = coupon.Code,
                discountAmount = discountAmount,
                finalTotal = finalTotal,
                message = $"Áp dụng mã {coupon.Code} thành công. Bạn được giảm {discountAmount:#,##0} VNĐ."
            });
        }

        [HttpGet]
        [Route("Admin/AvailableCoupons")]
        public async Task<IActionResult> AvailableCoupons()
        {
            DateTime today = DateTime.Today;

            var coupons = await _context.Coupons
                .Where(c => c.IsActive &&
                            (!c.EndDate.HasValue || c.EndDate.Value.Date >= today))
                .OrderBy(c => c.StartDate ?? DateTime.MinValue)
                .ThenBy(c => c.Code)
                .ToListAsync();

            var result = coupons.Select(c =>
            {
                bool isUsable = (!c.StartDate.HasValue || c.StartDate.Value.Date <= today) &&
                                (!c.EndDate.HasValue || c.EndDate.Value.Date >= today);

                string discountText = c.DiscountPercent > 0
                    ? $"Giảm {c.DiscountPercent}%"
                    : $"Giảm {c.DiscountAmount:#,##0} VNĐ";

                return new
                {
                    code = c.Code,
                    discountText,
                    discountPercent = c.DiscountPercent,
                    discountAmount = c.DiscountAmount,
                    startDate = c.StartDate,
                    endDate = c.EndDate,
                    isUsable,
                    statusText = isUsable ? "Đang dùng được" : "Sắp diễn ra"
                };
            });

            return Ok(new
            {
                success = true,
                coupons = result
            });
        }

        private decimal CalculateCouponDiscount(Coupon coupon, decimal subtotal)
        {
            decimal discountAmount = 0;

            if (coupon.DiscountPercent > 0)
            {
                discountAmount = subtotal * coupon.DiscountPercent / 100;
            }
            else if (coupon.DiscountAmount > 0)
            {
                discountAmount = coupon.DiscountAmount;
            }

            if (discountAmount > subtotal)
            {
                discountAmount = subtotal;
            }

            if (discountAmount < 0)
            {
                discountAmount = 0;
            }

            return discountAmount;
        }

        private bool IsCouponValid(Coupon coupon, out string errorMessage)
        {
            errorMessage = "";

            if (!coupon.IsActive)
            {
                errorMessage = "Mã giảm giá đã bị tắt.";
                return false;
            }

            DateTime today = DateTime.Today;

            if (coupon.StartDate.HasValue && coupon.StartDate.Value.Date > today)
            {
                errorMessage = "Mã giảm giá chưa đến ngày sử dụng.";
                return false;
            }

            if (coupon.EndDate.HasValue && coupon.EndDate.Value.Date < today)
            {
                errorMessage = "Mã giảm giá đã hết hạn.";
                return false;
            }

            return true;
        }

        // ==========================================================
        // 9. XỬ LÝ ĐẶT HÀNG + TRỪ TỒN KHO + ÁP DỤNG MÃ GIẢM GIÁ
        // ==========================================================
        [HttpPost]
        [Route("Admin/PlaceOrder")]
        public async Task<IActionResult> PlaceOrder([FromBody] OrderRequest request)
        {
            var userEmail = HttpContext.Session.GetString("UserEmail");

            if (string.IsNullOrEmpty(userEmail))
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Vui lòng đăng nhập để đặt hàng."
                });
            }

            if (request == null || request.Cart == null || !request.Cart.Any())
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Giỏ hàng trống."
                });
            }

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    var user = await _context.Users
                        .FirstOrDefaultAsync(u => u.Email == userEmail);

                    if (user == null)
                    {
                        await transaction.RollbackAsync();

                        return Unauthorized(new
                        {
                            success = false,
                            message = "Không tìm thấy tài khoản khách hàng."
                        });
                    }

                    var cartGroups = request.Cart
                        .GroupBy(i => i.Id)
                        .Select(g => new
                        {
                            ProductId = g.Key,
                            Quantity = g.Sum(x => x.Quantity <= 0 ? 1 : x.Quantity)
                        })
                        .ToList();

                    var productIds = cartGroups.Select(x => x.ProductId).ToList();

                    var products = await _context.Products
                        .Where(p => productIds.Contains(p.Id))
                        .ToListAsync();

                    foreach (var item in cartGroups)
                    {
                        var product = products.FirstOrDefault(p => p.Id == item.ProductId);

                        if (product == null)
                        {
                            await transaction.RollbackAsync();

                            return BadRequest(new
                            {
                                success = false,
                                message = $"Không tìm thấy sản phẩm ID {item.ProductId}."
                            });
                        }

                        if (product.Stock <= 0)
                        {
                            await transaction.RollbackAsync();

                            return BadRequest(new
                            {
                                success = false,
                                message = $"Sản phẩm {product.Name} đã hết hàng."
                            });
                        }

                        if (product.Stock < item.Quantity)
                        {
                            await transaction.RollbackAsync();

                            return BadRequest(new
                            {
                                success = false,
                                message = $"Sản phẩm {product.Name} chỉ còn {product.Stock} sản phẩm trong kho."
                            });
                        }
                    }

                    decimal subtotalPrice = cartGroups.Sum(item =>
                    {
                        var product = products.First(p => p.Id == item.ProductId);
                        return product.Price * item.Quantity;
                    });

                    decimal discountAmount = 0;
                    string? appliedCouponCode = null;

                    if (!string.IsNullOrWhiteSpace(request.CouponCode))
                    {
                        string code = request.CouponCode.Trim().ToUpper();

                        var coupon = await _context.Coupons
                            .FirstOrDefaultAsync(c => c.Code.ToUpper() == code);

                        if (coupon == null)
                        {
                            await transaction.RollbackAsync();

                            return BadRequest(new
                            {
                                success = false,
                                message = "Mã giảm giá không tồn tại."
                            });
                        }

                        if (!IsCouponValid(coupon, out string couponError))
                        {
                            await transaction.RollbackAsync();

                            return BadRequest(new
                            {
                                success = false,
                                message = couponError
                            });
                        }

                        discountAmount = CalculateCouponDiscount(coupon, subtotalPrice);

                        if (discountAmount <= 0)
                        {
                            await transaction.RollbackAsync();

                            return BadRequest(new
                            {
                                success = false,
                                message = "Mã giảm giá chưa có giá trị giảm."
                            });
                        }

                        appliedCouponCode = coupon.Code;
                    }

                    decimal totalPrice = subtotalPrice - discountAmount;

                    string paymentMethod = request.PaymentMethod ?? "COD";

                    string orderStatus = paymentMethod == "BANK_TRANSFER"
                        ? "Chờ xử lý"
                        : "Đã thanh toán";

                    var order = new Order
                    {
                        UserId = user.Id,
                        OrderDate = DateTime.Now,
                        Status = orderStatus,
                        TotalPrice = totalPrice,
                        PaymentMethod = paymentMethod
                    };

                    _context.Orders.Add(order);
                    await _context.SaveChangesAsync();

                    foreach (var item in cartGroups)
                    {
                        var product = products.First(p => p.Id == item.ProductId);

                        product.Stock -= item.Quantity;
                        product.SoldCount += item.Quantity;

                        _context.Products.Update(product);

                        var orderDetail = new OrderDetail
                        {
                            OrderId = order.Id,
                            ProductId = product.Id,
                            Quantity = item.Quantity,
                            Price = product.Price
                        };

                        _context.OrderDetails.Add(orderDetail);
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    // Nếu thanh toán bằng tiền mặt thì xác nhận thành công và gửi mail ngay
                    if (request.PaymentMethod != "BANK_TRANSFER")
                    {
                        try
                        {
                            var createdOrder = await _context.Orders
                                .Include(o => o.User)
                                .Include(o => o.OrderDetails)
                                    .ThenInclude(od => od.Product)
                                .FirstOrDefaultAsync(o => o.Id == order.Id);

                            if (createdOrder != null)
                            {
                                await SendOrderConfirmationEmail(
                                    createdOrder,
                                    subtotalPrice,
                                    discountAmount,
                                    appliedCouponCode,
                                    "Thanh toán bằng tiền mặt"
                                );
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine("Gửi email thanh toán tiền mặt thất bại: " + ex.Message);
                        }
                    }

                    string? redirectUrl;
                    string message;

                    if (request.PaymentMethod == "BANK_TRANSFER")
                    {
                        redirectUrl = Url.Action("ManualPayment", "Products", new { orderId = order.Id });
                        message = appliedCouponCode == null
                            ? "Đặt hàng thành công! Đang chuyển sang trang thanh toán chuyển khoản."
                            : $"Đặt hàng thành công! Đã áp dụng mã {appliedCouponCode}, giảm {discountAmount:#,##0} VNĐ.";
                    }
                    else
                    {
                        redirectUrl = Url.Action("MyOrders", "Home");
                        message = appliedCouponCode == null
                            ? "Đặt hàng thành công! Đơn hàng đã được xác nhận thanh toán bằng tiền mặt."
                            : $"Đặt hàng thành công! Đã áp dụng mã {appliedCouponCode}, giảm {discountAmount:#,##0} VNĐ. Đơn hàng đã được xác nhận thanh toán bằng tiền mặt.";
                    }

                    return Ok(new
                    {
                        success = true,
                        message = message,
                        orderId = order.Id,
                        subtotalPrice = subtotalPrice,
                        discountAmount = discountAmount,
                        totalPrice = totalPrice,
                        couponCode = appliedCouponCode,
                        redirectUrl = redirectUrl
                    });
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();

                    return BadRequest(new
                    {
                        success = false,
                        message = "Lỗi khi đặt hàng: " + ex.Message
                    });
                }
            }
        }

        // ==========================================================
        // 10. AI PHÂN TÍCH DOANH THU - API TRẢ JSON
        // ==========================================================
        [HttpPost]
        [Route("Admin/AnalyzeRevenue")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> AnalyzeRevenue()
        {
            if (!IsAdmin())
            {
                return Json(new
                {
                    success = false,
                    message = "Bạn không có quyền sử dụng chức năng này."
                });
            }

            var successStatuses = new[]
            {
                "Đã giao thành công",
                "Đã thanh toán",
                "Đã giao"
            };

            var allOrders = await _context.Orders.ToListAsync();

            var successfulOrders = allOrders
                .Where(o => successStatuses.Contains(o.Status))
                .ToList();

            decimal totalRevenue = successfulOrders.Sum(o => o.TotalPrice);
            int totalOrders = allOrders.Count;
            int successOrders = successfulOrders.Count;
            int pendingOrders = allOrders.Count(o => o.Status == "Chờ xử lý");
            int waitingConfirmOrders = allOrders.Count(o => o.Status == "Chờ xác nhận thanh toán");
            int cancelledOrders = allOrders.Count(o => o.Status == "Đã hủy");

            decimal cancelRate = totalOrders > 0
                ? Math.Round((decimal)cancelledOrders / totalOrders * 100, 1)
                : 0;

            decimal successRate = totalOrders > 0
                ? Math.Round((decimal)successOrders / totalOrders * 100, 1)
                : 0;

            string analysis = BuildLocalRevenueAnalysis(
                totalRevenue,
                totalOrders,
                successOrders,
                pendingOrders,
                waitingConfirmOrders,
                cancelledOrders,
                successRate,
                cancelRate
            );

            return Json(new
            {
                success = true,
                analysis = analysis,
                note = "Đang dùng phân tích nội bộ."
            });
        }

        private string BuildLocalRevenueAnalysis(
            decimal totalRevenue,
            int totalOrders,
            int successOrders,
            int pendingOrders,
            int waitingConfirmOrders,
            int cancelledOrders,
            decimal successRate,
            decimal cancelRate)
        {
            var sb = new StringBuilder();

            sb.AppendLine($"Doanh thu hiện tại của cửa hàng là {totalRevenue:#,##0} VNĐ, được tính từ {successOrders} đơn hàng thành công.");
            sb.AppendLine($"Tổng số đơn trong hệ thống là {totalOrders}, trong đó tỷ lệ đơn thành công đạt khoảng {successRate}%.");

            if (cancelledOrders > 0)
            {
                sb.AppendLine($"Hiện có {cancelledOrders} đơn đã hủy, chiếm khoảng {cancelRate}% tổng số đơn. Bạn nên kiểm tra lý do khách hủy đơn để giảm thất thoát doanh thu.");
            }
            else
            {
                sb.AppendLine("Hiện chưa có đơn bị hủy, đây là tín hiệu khá tốt cho hoạt động bán hàng.");
            }

            if (pendingOrders > 0 || waitingConfirmOrders > 0)
            {
                sb.AppendLine($"Cửa hàng còn {pendingOrders} đơn chờ xử lý và {waitingConfirmOrders} đơn chờ xác nhận thanh toán. Bạn nên xử lý sớm để tăng tỷ lệ hoàn tất đơn.");
            }

            sb.AppendLine("Gợi ý cải thiện: nhắc khách thanh toán sớm hơn, kiểm tra các đơn chờ xác nhận mỗi ngày, và theo dõi nhóm sản phẩm bán chạy để tập trung quảng bá.");

            return sb.ToString();
        }

        // ==========================================================
        // 11. TRANG TỒN KHO
        // ==========================================================
        [Route("Admin/Inventory")]
        public async Task<IActionResult> Inventory()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var products = await _context.Products
                .OrderBy(p => p.Stock)
                .ThenByDescending(p => p.SoldCount)
                .ToListAsync();

            ViewBag.TotalStock = products.Sum(p => p.Stock);
            ViewBag.OutOfStock = products.Count(p => p.Stock <= 0);
            ViewBag.LowStock = products.Count(p => p.Stock > 0 && p.Stock <= 5);
            ViewBag.BestSelling = products
                .OrderByDescending(p => p.SoldCount)
                .FirstOrDefault();
            ViewBag.InventoryAiSuggestions = BuildInventoryAiSuggestions(products);
            ViewBag.SlowMovingProducts = products
                .Where(p => p.Stock >= 20 && p.SoldCount <= 2)
                .OrderByDescending(p => p.Stock)
                .Take(5)
                .ToList();
            ViewBag.RestockProducts = products
                .Where(p => p.Stock <= 5 && p.SoldCount >= 3)
                .OrderBy(p => p.Stock)
                .ThenByDescending(p => p.SoldCount)
                .Take(5)
                .ToList();

            return View(products);
        }

        private List<InventoryAiSuggestion> BuildInventoryAiSuggestions(List<Product> products)
        {
            var suggestions = new List<InventoryAiSuggestion>();

            foreach (var product in products)
            {
                if (product.Stock <= 0)
                {
                    suggestions.Add(new InventoryAiSuggestion
                    {
                        Product = product,
                        Title = "Cảnh báo hết hàng",
                        Message = $"{product.Name} hiện đã hết hàng. Nếu đây là mẫu còn nhu cầu, nên nhập lại sớm để tránh mất khách.",
                        ActionText = "Ưu tiên nhập lại ngay",
                        PriorityClass = "danger",
                        SuggestedImportQuantity = CalculateSuggestedImportQuantity(product)
                    });

                    continue;
                }

                if (product.Stock <= 5 && product.SoldCount >= 3)
                {
                    suggestions.Add(new InventoryAiSuggestion
                    {
                        Product = product,
                        Title = "Nên nhập thêm",
                        Message = $"{product.Name} chỉ còn {product.Stock} sản phẩm nhưng đã bán {product.SoldCount}. Đây là tín hiệu bán tốt, nên nhập thêm để giữ doanh thu.",
                        ActionText = "Đề xuất nhập thêm",
                        PriorityClass = "warning",
                        SuggestedImportQuantity = CalculateSuggestedImportQuantity(product)
                    });

                    continue;
                }

                if (product.Stock <= 5)
                {
                    suggestions.Add(new InventoryAiSuggestion
                    {
                        Product = product,
                        Title = "Sắp hết hàng",
                        Message = $"{product.Name} còn {product.Stock} sản phẩm. Nên theo dõi sát trong vài ngày tới.",
                        ActionText = "Theo dõi tồn kho",
                        PriorityClass = "info",
                        SuggestedImportQuantity = Math.Max(5, 10 - product.Stock)
                    });

                    continue;
                }

                if (product.Stock >= 20 && product.SoldCount <= 2)
                {
                    suggestions.Add(new InventoryAiSuggestion
                    {
                        Product = product,
                        Title = "Tồn kho cao, bán chậm",
                        Message = $"{product.Name} còn {product.Stock} sản phẩm nhưng mới bán {product.SoldCount}. Nên cân nhắc tạo mã giảm giá hoặc đưa vào khu gợi ý.",
                        ActionText = "Không nên nhập thêm",
                        PriorityClass = "slow",
                        SuggestedImportQuantity = 0
                    });
                }
            }

            return suggestions
                .OrderBy(s => s.PriorityClass == "danger" ? 0 :
                              s.PriorityClass == "warning" ? 1 :
                              s.PriorityClass == "info" ? 2 : 3)
                .ThenBy(s => s.Product.Stock)
                .ThenByDescending(s => s.Product.SoldCount)
                .Take(8)
                .ToList();
        }

        private int CalculateSuggestedImportQuantity(Product product)
        {
            if (product.SoldCount >= 20)
            {
                return Math.Max(20, product.SoldCount - product.Stock);
            }

            if (product.SoldCount >= 10)
            {
                return Math.Max(12, product.SoldCount - product.Stock);
            }

            if (product.SoldCount >= 3)
            {
                return Math.Max(8, 10 - product.Stock);
            }

            return Math.Max(5, 8 - product.Stock);
        }

        // ==========================================================
        // 12. TRANG MÃ GIẢM GIÁ
        // ==========================================================
        [Route("Admin/Coupons")]
        public async Task<IActionResult> Coupons()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var coupons = await _context.Coupons
                .OrderByDescending(c => c.Id)
                .ToListAsync();

            ViewBag.TotalCoupons = coupons.Count;
            ViewBag.ActiveCoupons = coupons.Count(c => c.IsActive);
            ViewBag.InactiveCoupons = coupons.Count(c => !c.IsActive);

            return View(coupons);
        }

        [HttpPost]
        [Route("Admin/GenerateCoupon")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> GenerateCoupon([FromBody] GenerateCouponRequest request)
        {
            if (!IsAdmin())
            {
                return Json(new
                {
                    success = false,
                    message = "Bạn không có quyền sử dụng chức năng này."
                });
            }

            string campaignType = string.IsNullOrWhiteSpace(request?.CampaignType)
                ? "flash-sale"
                : request.CampaignType.Trim();

            int durationDays = Math.Clamp(request?.DurationDays ?? 7, 1, 60);
            string note = request?.Note?.Trim() ?? "";

            string apiKey = _configuration["Gemini:ApiKey"] ?? _configuration["GeminiSettings:ApiKey"] ?? "";
            string model = _configuration["Gemini:Model"] ?? _configuration["GeminiSettings:Model"] ?? "gemini-2.0-flash";

            var localSuggestion = await BuildLocalCouponSuggestion(campaignType, durationDays, note);

            if (string.IsNullOrWhiteSpace(apiKey) || apiKey == "DAN_GEMINI_API_KEY_CUA_BAN_VAO_DAY")
            {
                return Json(new
                {
                    success = true,
                    coupon = localSuggestion,
                    note = "Đang dùng AI nội bộ vì chưa cấu hình Gemini API key."
                });
            }

            try
            {
                string prompt = $@"
Bạn là trợ lý marketing cho cửa hàng đồng hồ Royal Timepieces.

Hãy tạo 1 mã giảm giá phù hợp cho chiến dịch Admin chọn.

Thông tin:
- Loại chiến dịch: {campaignType}
- Số ngày chạy: {durationDays}
- Ghi chú thêm: {note}

Yêu cầu:
- Trả về JSON thuần, không markdown.
- code chỉ gồm chữ in hoa và số, tối đa 18 ký tự.
- Chọn một trong hai kiểu giảm: discountPercent hoặc discountAmount.
- Nếu dùng phần trăm, discountPercent từ 5 đến 30.
- Nếu dùng tiền, discountAmount từ 100000 đến 3000000.
- startDate và endDate dùng định dạng yyyy-MM-dd.
- reason là lý do ngắn bằng tiếng Việt.

Mẫu JSON:
{{
  ""code"": ""ROYALSALE10"",
  ""discountPercent"": 10,
  ""discountAmount"": 0,
  ""startDate"": ""2026-06-05"",
  ""endDate"": ""2026-06-12"",
  ""reason"": ""Phù hợp để kích thích mua hàng trong tuần.""
}}
";

                var requestBody = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new[]
                            {
                                new { text = prompt }
                            }
                        }
                    },
                    generationConfig = new
                    {
                        temperature = 0.7,
                        maxOutputTokens = 320
                    }
                };

                string url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";
                string json = System.Text.Json.JsonSerializer.Serialize(requestBody);

                using var httpRequest = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, url);
                httpRequest.Headers.Add("x-goog-api-key", apiKey);
                httpRequest.Content = new System.Net.Http.StringContent(json, Encoding.UTF8, "application/json");

                var response = await _httpClient.SendAsync(httpRequest);
                string responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    return Json(new
                    {
                        success = true,
                        coupon = localSuggestion,
                        note = "Gemini AI đang lỗi, nên hệ thống dùng AI nội bộ."
                    });
                }

                string aiText = ExtractGeminiText(responseContent);
                var aiSuggestion = await TryBuildCouponSuggestionFromAi(aiText, localSuggestion);

                return Json(new
                {
                    success = true,
                    coupon = aiSuggestion
                });
            }
            catch
            {
                return Json(new
                {
                    success = true,
                    coupon = localSuggestion,
                    note = "Gemini AI đang lỗi kết nối, nên hệ thống dùng AI nội bộ."
                });
            }
        }

        [HttpPost]
        [Route("Admin/CreateCoupon")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> CreateCoupon([FromBody] CreateCouponRequest request)
        {
            if (!IsAdmin())
            {
                return Json(new
                {
                    success = false,
                    message = "Bạn không có quyền tạo mã giảm giá."
                });
            }

            if (request == null || string.IsNullOrWhiteSpace(request.Code))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Vui lòng nhập mã giảm giá."
                });
            }

            string code = NormalizeCouponCode(request.Code);

            if (string.IsNullOrWhiteSpace(code))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã giảm giá chỉ được gồm chữ và số."
                });
            }

            bool isDuplicate = await _context.Coupons.AnyAsync(c => c.Code.ToUpper() == code);

            if (isDuplicate)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã giảm giá này đã tồn tại."
                });
            }

            int discountPercent = Math.Clamp(request.DiscountPercent, 0, 90);
            decimal discountAmount = Math.Max(0, request.DiscountAmount);

            if (discountPercent <= 0 && discountAmount <= 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã giảm giá cần có phần trăm giảm hoặc số tiền giảm."
                });
            }

            if (discountPercent > 0)
            {
                discountAmount = 0;
            }

            DateTime? startDate = request.StartDate?.Date;
            DateTime? endDate = request.EndDate?.Date;

            if (startDate.HasValue && endDate.HasValue && endDate.Value < startDate.Value)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Ngày kết thúc phải sau hoặc bằng ngày bắt đầu."
                });
            }

            var coupon = new Coupon
            {
                Code = code,
                DiscountPercent = discountPercent,
                DiscountAmount = discountAmount,
                StartDate = startDate,
                EndDate = endDate,
                IsActive = request.IsActive,
                CreatedAt = DateTime.Now
            };

            _context.Coupons.Add(coupon);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                message = $"Đã tạo mã giảm giá {code} thành công."
            });
        }

        private async Task<object> BuildLocalCouponSuggestion(string campaignType, int durationDays, string note)
        {
            DateTime startDate = DateTime.Today;
            DateTime endDate = startDate.AddDays(durationDays);
            string prefix = campaignType.ToLower() switch
            {
                "clear-stock" => "XAKHO",
                "vip" => "VIPROYAL",
                "new-customer" => "WELCOME",
                "weekend" => "WEEKEND",
                _ => "ROYAL"
            };

            string code = await GenerateUniqueCouponCode(prefix);
            int discountPercent = 0;
            decimal discountAmount = 0;
            string reason;

            switch (campaignType.ToLower())
            {
                case "clear-stock":
                    discountPercent = 20;
                    reason = "Phù hợp để đẩy nhanh các mẫu tồn kho và tạo cảm giác ưu đãi mạnh.";
                    break;
                case "vip":
                    discountAmount = 1000000;
                    reason = "Phù hợp cho khách hàng thân thiết vì giá trị giảm trực tiếp dễ tạo thiện cảm.";
                    break;
                case "new-customer":
                    discountPercent = 10;
                    reason = "Mức giảm vừa phải để khuyến khích khách mới đặt đơn đầu tiên.";
                    break;
                case "weekend":
                    discountPercent = 15;
                    reason = "Phù hợp cho khuyến mãi ngắn ngày cuối tuần, dễ thúc đẩy quyết định mua nhanh.";
                    break;
                default:
                    discountPercent = 12;
                    reason = "Mức giảm cân bằng, phù hợp cho chiến dịch bán hàng ngắn hạn.";
                    break;
            }

            if (!string.IsNullOrWhiteSpace(note))
            {
                reason += " Ghi chú Admin: " + note;
            }

            return new
            {
                code,
                discountPercent,
                discountAmount,
                startDate = startDate.ToString("yyyy-MM-dd"),
                endDate = endDate.ToString("yyyy-MM-dd"),
                reason
            };
        }

        private async Task<object> TryBuildCouponSuggestionFromAi(string aiText, object fallback)
        {
            try
            {
                string json = ExtractJsonObject(aiText);

                using var doc = System.Text.Json.JsonDocument.Parse(json);
                var root = doc.RootElement;

                string rawCode = root.TryGetProperty("code", out var codeElement)
                    ? codeElement.GetString() ?? ""
                    : "";

                string code = NormalizeCouponCode(rawCode);

                if (string.IsNullOrWhiteSpace(code))
                {
                    code = await GenerateUniqueCouponCode("ROYALAI");
                }
                else if (await _context.Coupons.AnyAsync(c => c.Code.ToUpper() == code))
                {
                    code = await GenerateUniqueCouponCode(code.Length > 10 ? code[..10] : code);
                }

                int discountPercent = root.TryGetProperty("discountPercent", out var percentElement)
                    ? Math.Clamp(percentElement.GetInt32(), 0, 90)
                    : 0;

                decimal discountAmount = root.TryGetProperty("discountAmount", out var amountElement)
                    ? Math.Max(0, amountElement.GetDecimal())
                    : 0;

                if (discountPercent > 0)
                {
                    discountAmount = 0;
                }

                if (discountPercent <= 0 && discountAmount <= 0)
                {
                    discountPercent = 10;
                }

                DateTime startDate = DateTime.Today;
                DateTime endDate = startDate.AddDays(7);

                if (root.TryGetProperty("startDate", out var startElement) &&
                    DateTime.TryParse(startElement.GetString(), out var parsedStart))
                {
                    startDate = parsedStart.Date;
                }

                if (root.TryGetProperty("endDate", out var endElement) &&
                    DateTime.TryParse(endElement.GetString(), out var parsedEnd))
                {
                    endDate = parsedEnd.Date;
                }

                if (endDate < startDate)
                {
                    endDate = startDate.AddDays(7);
                }

                string reason = root.TryGetProperty("reason", out var reasonElement)
                    ? reasonElement.GetString() ?? "AI đã gợi ý mã giảm giá phù hợp cho chiến dịch."
                    : "AI đã gợi ý mã giảm giá phù hợp cho chiến dịch.";

                return new
                {
                    code,
                    discountPercent,
                    discountAmount,
                    startDate = startDate.ToString("yyyy-MM-dd"),
                    endDate = endDate.ToString("yyyy-MM-dd"),
                    reason
                };
            }
            catch
            {
                return fallback;
            }
        }

        private async Task<string> GenerateUniqueCouponCode(string prefix)
        {
            string cleanPrefix = NormalizeCouponCode(prefix);

            if (string.IsNullOrWhiteSpace(cleanPrefix))
            {
                cleanPrefix = "ROYAL";
            }

            cleanPrefix = cleanPrefix.Length > 10 ? cleanPrefix[..10] : cleanPrefix;

            for (int i = 0; i < 50; i++)
            {
                string code = $"{cleanPrefix}{DateTime.Now:MMdd}{Random.Shared.Next(100, 999)}";

                bool exists = await _context.Coupons.AnyAsync(c => c.Code.ToUpper() == code);

                if (!exists)
                {
                    return code;
                }
            }

            return $"{cleanPrefix}{Guid.NewGuid().ToString("N")[..6].ToUpper()}";
        }

        private string NormalizeCouponCode(string? code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return "";
            }

            var chars = code
                .Trim()
                .ToUpper()
                .Where(char.IsLetterOrDigit)
                .Take(18)
                .ToArray();

            return new string(chars);
        }

        private string ExtractJsonObject(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return "{}";
            }

            int start = text.IndexOf('{');
            int end = text.LastIndexOf('}');

            if (start >= 0 && end > start)
            {
                return text.Substring(start, end - start + 1);
            }

            return text;
        }

        // ==========================================================
        // 13. TRANG ĐÁNH GIÁ SẢN PHẨM
        // ==========================================================
        [Route("Admin/Reviews")]
        public async Task<IActionResult> Reviews()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var reviews = await _context.ProductReviews
                .Include(r => r.Product)
                .Include(r => r.User)
                .Include(r => r.Replies)
                    .ThenInclude(reply => reply.User)
                .Where(r => r.ParentId == null)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            ViewBag.TotalReviews = reviews.Count;

            return View(reviews);
        }

        [HttpPost]
        [Route("Admin/GenerateReviewReply")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> GenerateReviewReply([FromBody] GenerateReviewReplyRequest request)
        {
            if (!IsAdmin())
            {
                return Json(new
                {
                    success = false,
                    message = "Bạn không có quyền sử dụng chức năng này."
                });
            }

            if (request == null || string.IsNullOrWhiteSpace(request.Comment))
            {
                return Json(new
                {
                    success = false,
                    message = "Đánh giá chưa có nội dung để AI phản hồi."
                });
            }

            string productName = request.ProductName?.Trim() ?? "sản phẩm";
            string customerName = request.CustomerName?.Trim() ?? "quý khách";
            string comment = request.Comment.Trim();
            int rating = Math.Clamp(request.Rating, 1, 5);

            string apiKey = _configuration["Gemini:ApiKey"] ?? _configuration["GeminiSettings:ApiKey"] ?? "";
            string model = _configuration["Gemini:Model"] ?? _configuration["GeminiSettings:Model"] ?? "gemini-2.0-flash";

            if (string.IsNullOrWhiteSpace(apiKey) || apiKey == "DAN_GEMINI_API_KEY_CUA_BAN_VAO_DAY")
            {
                return Json(new
                {
                    success = true,
                    reply = BuildLocalReviewReply(productName, customerName, comment, rating),
                    note = "Đang dùng phản hồi nội bộ vì chưa cấu hình Gemini API key."
                });
            }

            try
            {
                string prompt = $@"
Bạn là nhân viên chăm sóc khách hàng của Royal Timepieces.

Hãy viết một phản hồi ngắn bằng tiếng Việt cho đánh giá sản phẩm.

Thông tin:
- Tên khách hàng: {customerName}
- Sản phẩm: {productName}
- Số sao: {rating}/5
- Nội dung đánh giá: {comment}

Yêu cầu:
- Giọng văn lịch sự, ấm áp, chuyên nghiệp.
- Nếu đánh giá tốt, cảm ơn và khuyến khích khách tiếp tục ủng hộ.
- Nếu đánh giá chưa tốt, xin lỗi nhẹ nhàng, thể hiện sẽ ghi nhận và hỗ trợ.
- Không quá 70 từ.
- Không dùng markdown, không dùng gạch đầu dòng.
";

                var requestBody = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new[]
                            {
                                new { text = prompt }
                            }
                        }
                    },
                    generationConfig = new
                    {
                        temperature = 0.65,
                        maxOutputTokens = 220
                    }
                };

                string url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";
                string json = System.Text.Json.JsonSerializer.Serialize(requestBody);

                using var httpRequest = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, url);
                httpRequest.Headers.Add("x-goog-api-key", apiKey);
                httpRequest.Content = new System.Net.Http.StringContent(json, Encoding.UTF8, "application/json");

                var response = await _httpClient.SendAsync(httpRequest);
                string responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    return Json(new
                    {
                        success = true,
                        reply = BuildLocalReviewReply(productName, customerName, comment, rating),
                        note = "Gemini AI đang lỗi, nên hệ thống dùng phản hồi nội bộ."
                    });
                }

                string reply = ExtractGeminiText(responseContent);

                if (string.IsNullOrWhiteSpace(reply))
                {
                    reply = BuildLocalReviewReply(productName, customerName, comment, rating);
                }

                return Json(new
                {
                    success = true,
                    reply = reply.Trim()
                });
            }
            catch
            {
                return Json(new
                {
                    success = true,
                    reply = BuildLocalReviewReply(productName, customerName, comment, rating),
                    note = "Gemini AI đang lỗi kết nối, nên hệ thống dùng phản hồi nội bộ."
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("Admin/ReplyReview")]
        public async Task<IActionResult> ReplyReview(int reviewId, string reply)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            if (reviewId <= 0 || string.IsNullOrWhiteSpace(reply))
            {
                TempData["Error"] = "Vui lòng nhập nội dung phản hồi.";
                return RedirectToAction("Reviews");
            }

            var parentReview = await _context.ProductReviews.FirstOrDefaultAsync(r => r.Id == reviewId);

            if (parentReview == null)
            {
                TempData["Error"] = "Không tìm thấy đánh giá cần phản hồi.";
                return RedirectToAction("Reviews");
            }

            string? adminEmail = HttpContext.Session.GetString("UserEmail");
            var admin = string.IsNullOrWhiteSpace(adminEmail)
                ? null
                : await _context.Users.FirstOrDefaultAsync(u => u.Email == adminEmail && u.Role == "Admin");

            if (admin == null)
            {
                TempData["Error"] = "Không tìm thấy tài khoản Admin đang đăng nhập.";
                return RedirectToAction("Reviews");
            }

            var reviewReply = new ProductReview
            {
                ProductId = parentReview.ProductId,
                UserId = admin.Id,
                Rating = 5,
                Comment = reply.Trim(),
                ParentId = parentReview.Id,
                CreatedAt = DateTime.Now
            };

            _context.ProductReviews.Add(reviewReply);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã gửi phản hồi đánh giá.";
            return RedirectToAction("Reviews");
        }

        private string BuildLocalReviewReply(string productName, string customerName, string comment, int rating)
        {
            if (rating >= 4)
            {
                return $"Royal Timepieces cảm ơn {customerName} đã tin tưởng và đánh giá tốt về {productName}. Cửa hàng rất vui khi sản phẩm mang lại trải nghiệm hài lòng cho bạn. Hy vọng sẽ tiếp tục được đồng hành cùng bạn trong những lựa chọn sắp tới.";
            }

            if (rating == 3)
            {
                return $"Royal Timepieces cảm ơn {customerName} đã chia sẻ cảm nhận về {productName}. Cửa hàng ghi nhận góp ý của bạn để cải thiện chất lượng sản phẩm và dịch vụ tốt hơn. Nếu cần hỗ trợ thêm, bạn có thể liên hệ với cửa hàng bất cứ lúc nào.";
            }

            return $"Royal Timepieces xin lỗi {customerName} vì trải nghiệm với {productName} chưa như mong đợi. Cửa hàng đã ghi nhận phản hồi của bạn và sẽ kiểm tra lại để hỗ trợ tốt hơn. Mong bạn cho Royal Timepieces cơ hội được cải thiện dịch vụ.";
        }

        private string ExtractGeminiText(string json)
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (!root.TryGetProperty("candidates", out var candidates))
                {
                    return "";
                }

                foreach (var candidate in candidates.EnumerateArray())
                {
                    if (candidate.TryGetProperty("content", out var content) &&
                        content.TryGetProperty("parts", out var parts))
                    {
                        foreach (var part in parts.EnumerateArray())
                        {
                            if (part.TryGetProperty("text", out var text))
                            {
                                return text.GetString() ?? "";
                            }
                        }
                    }
                }

                return "";
            }
            catch
            {
                return "";
            }
        }

        // ==========================================================
        // 14. TRANG AI PHÂN TÍCH
        // ==========================================================
        [Route("Admin/AiAnalysis")]
        public async Task<IActionResult> AiAnalysis()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var successStatuses = new[]
            {
                "Đã giao thành công",
                "Đã thanh toán",
                "Đã giao"
            };

            var allOrders = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .ToListAsync();

            var successfulOrders = allOrders
                .Where(o => successStatuses.Contains(o.Status))
                .ToList();

            var products = await _context.Products.ToListAsync();

            decimal totalRevenue = successfulOrders.Sum(o => o.TotalPrice);
            int totalOrders = allOrders.Count;
            int successOrders = successfulOrders.Count;
            int cancelledOrders = allOrders.Count(o => o.Status == "Đã hủy");
            int pendingOrders = allOrders.Count(o => o.Status == "Chờ xử lý");
            int waitingConfirmOrders = allOrders.Count(o => o.Status == "Chờ xác nhận thanh toán");

            decimal successRate = totalOrders > 0
                ? Math.Round((decimal)successOrders / totalOrders * 100, 1)
                : 0;

            decimal cancelRate = totalOrders > 0
                ? Math.Round((decimal)cancelledOrders / totalOrders * 100, 1)
                : 0;

            var bestSellingProducts = products
                .OrderByDescending(p => p.SoldCount)
                .Take(5)
                .ToList();

            var lowStockProducts = products
                .Where(p => p.Stock > 0 && p.Stock <= 5)
                .OrderBy(p => p.Stock)
                .Take(5)
                .ToList();

            var outOfStockProducts = products
                .Where(p => p.Stock <= 0)
                .OrderBy(p => p.Name)
                .Take(5)
                .ToList();

            var highStockProducts = products
                .Where(p => p.Stock >= 20 && p.SoldCount <= 2)
                .OrderByDescending(p => p.Stock)
                .Take(5)
                .ToList();

            string aiSummary = BuildLocalRevenueAnalysis(
                totalRevenue,
                totalOrders,
                successOrders,
                pendingOrders,
                waitingConfirmOrders,
                cancelledOrders,
                successRate,
                cancelRate
            );

            if (lowStockProducts.Any())
            {
                aiSummary += "\nMột số sản phẩm sắp hết hàng, nên cân nhắc nhập thêm để tránh mất đơn.";
            }

            if (highStockProducts.Any())
            {
                aiSummary += "\nCó một số sản phẩm tồn kho cao nhưng bán chậm, nên tạo mã giảm giá hoặc đưa vào khu vực gợi ý.";
            }

            ViewBag.TotalRevenue = totalRevenue;
            ViewBag.TotalOrders = totalOrders;
            ViewBag.SuccessOrders = successOrders;
            ViewBag.CancelledOrders = cancelledOrders;
            ViewBag.PendingOrders = pendingOrders;
            ViewBag.WaitingConfirmOrders = waitingConfirmOrders;
            ViewBag.SuccessRate = successRate;
            ViewBag.CancelRate = cancelRate;

            ViewBag.BestSellingProducts = bestSellingProducts;
            ViewBag.LowStockProducts = lowStockProducts;
            ViewBag.OutOfStockProducts = outOfStockProducts;
            ViewBag.HighStockProducts = highStockProducts;
            ViewBag.AiSummary = aiSummary;

            return View();
        }

        // ==========================================================
        // 15. GỬI HÓA ĐƠN QUA EMAIL
        // ==========================================================

        private async Task SendOrderConfirmationEmail(
    Order order,
    decimal subtotalPrice,
    decimal discountAmount,
    string? couponCode)
        {
            if (order.User == null || string.IsNullOrEmpty(order.User.Email))
            {
                return;
            }

            var smtpHost = _configuration["EmailSettings:SmtpHost"];
            var smtpPort = int.Parse(_configuration["EmailSettings:SmtpPort"] ?? "587");
            var smtpUser = _configuration["EmailSettings:SmtpUser"];
            var smtpPass = _configuration["EmailSettings:SmtpPass"];
            var fromEmail = _configuration["EmailSettings:FromEmail"];
            var fromName = _configuration["EmailSettings:FromName"] ?? "Royal Timepieces";

            if (string.IsNullOrEmpty(smtpHost) ||
                string.IsNullOrEmpty(smtpUser) ||
                string.IsNullOrEmpty(smtpPass) ||
                string.IsNullOrEmpty(fromEmail))
            {
                throw new Exception("Chưa cấu hình EmailSettings trong appsettings.json.");
            }

            var productRows = new StringBuilder();

            foreach (var item in order.OrderDetails)
            {
                productRows.Append($@"
            <tr>
                <td style='padding:10px;border:1px solid #ddd;'>{item.Product?.Name}</td>
                <td style='padding:10px;border:1px solid #ddd;text-align:center;'>{item.Quantity}</td>
                <td style='padding:10px;border:1px solid #ddd;text-align:right;'>{item.Price:#,##0} VNĐ</td>
                <td style='padding:10px;border:1px solid #ddd;text-align:right;'>{item.SubTotal:#,##0} VNĐ</td>
            </tr>
        ");
            }

            string couponText = string.IsNullOrWhiteSpace(couponCode)
                ? "Không sử dụng"
                : couponCode;

            var body = $@"
        <div style='font-family:Arial, sans-serif; color:#222; max-width:800px; margin:auto;'>
            <div style='background:#1a1a1a; padding:20px; border-radius:12px 12px 0 0;'>
                <h2 style='color:#b8860b; margin:0;'>ROYAL TIMEPIECES</h2>
                <p style='color:#fff; margin:6px 0 0;'>Xác nhận đặt hàng thành công</p>
            </div>

            <div style='border:1px solid #eee; border-top:none; padding:22px; border-radius:0 0 12px 12px;'>
                <p>Xin chào <strong>{order.User.FullName}</strong>,</p>

                <p>
                    Cảm ơn bạn đã đặt hàng tại <strong>Royal Timepieces</strong>.
                    Đơn hàng <strong>#{order.Id}</strong> của bạn đã được ghi nhận thành công.
                </p>

                <h3 style='color:#b8860b;'>Thông tin đơn hàng</h3>

                <p><strong>Mã đơn hàng:</strong> #{order.Id}</p>
                <p><strong>Ngày đặt:</strong> {order.OrderDate:dd/MM/yyyy HH:mm}</p>
                <p><strong>Trạng thái:</strong> {order.Status}</p>
                <p><strong>Mã giảm giá:</strong> {couponText}</p>

                <table style='border-collapse:collapse;width:100%;max-width:750px;'>
                    <thead>
                        <tr style='background:#f2f2f2;'>
                            <th style='padding:10px;border:1px solid #ddd;text-align:left;'>Sản phẩm</th>
                            <th style='padding:10px;border:1px solid #ddd;'>Số lượng</th>
                            <th style='padding:10px;border:1px solid #ddd;text-align:right;'>Đơn giá</th>
                            <th style='padding:10px;border:1px solid #ddd;text-align:right;'>Thành tiền</th>
                        </tr>
                    </thead>
                    <tbody>
                        {productRows}
                    </tbody>
                </table>

                <div style='margin-top:18px;text-align:right;'>
                    <p><strong>Tạm tính:</strong> {subtotalPrice:#,##0} VNĐ</p>
                    <p><strong>Giảm giá:</strong> -{discountAmount:#,##0} VNĐ</p>
                    <h3 style='color:#dc3545;'>Tổng thanh toán: {order.TotalPrice:#,##0} VNĐ</h3>
                </div>

                <p>
                    Cửa hàng sẽ xử lý đơn hàng của bạn trong thời gian sớm nhất.
                    Bạn có thể theo dõi trạng thái đơn hàng trong mục lịch sử đơn hàng.
                </p>

                <p>Cảm ơn bạn đã tin tưởng và mua hàng tại <strong>Royal Timepieces</strong>.</p>
            </div>
        </div>
    ";

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(smtpUser, smtpPass)
            };

            var mail = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName),
                Subject = $"Xác nhận đơn hàng #{order.Id} - Royal Timepieces",
                Body = body,
                IsBodyHtml = true
            };

            mail.To.Add(order.User.Email);

            await client.SendMailAsync(mail);
        }

        private async Task SendInvoiceEmail(Order order)
        {
            if (order.User == null || string.IsNullOrEmpty(order.User.Email))
            {
                return;
            }

            var smtpHost = _configuration["EmailSettings:SmtpHost"];
            var smtpPort = int.Parse(_configuration["EmailSettings:SmtpPort"] ?? "587");
            var smtpUser = _configuration["EmailSettings:SmtpUser"];
            var smtpPass = _configuration["EmailSettings:SmtpPass"];
            var fromEmail = _configuration["EmailSettings:FromEmail"];
            var fromName = _configuration["EmailSettings:FromName"] ?? "Royal Timepieces";

            if (string.IsNullOrEmpty(smtpHost) ||
                string.IsNullOrEmpty(smtpUser) ||
                string.IsNullOrEmpty(smtpPass) ||
                string.IsNullOrEmpty(fromEmail))
            {
                throw new Exception("Chưa cấu hình EmailSettings trong appsettings.json.");
            }

            var productRows = new StringBuilder();

            foreach (var item in order.OrderDetails)
            {
                productRows.Append($@"
                    <tr>
                        <td style='padding:10px;border:1px solid #ddd;'>{item.Product?.Name}</td>
                        <td style='padding:10px;border:1px solid #ddd;text-align:center;'>{item.Quantity}</td>
                        <td style='padding:10px;border:1px solid #ddd;text-align:right;'>{item.Price:#,##0} VNĐ</td>
                        <td style='padding:10px;border:1px solid #ddd;text-align:right;'>{item.SubTotal:#,##0} VNĐ</td>
                    </tr>
                ");
            }

            var body = $@"
                <div style='font-family:Arial, sans-serif; color:#222; max-width:800px; margin:auto;'>
                    <div style='background:#1a1a1a; padding:20px; border-radius:12px 12px 0 0;'>
                        <h2 style='color:#b8860b; margin:0;'>ROYAL TIMEPIECES</h2>
                        <p style='color:#fff; margin:6px 0 0;'>Hóa đơn thanh toán đơn hàng</p>
                    </div>

                    <div style='border:1px solid #eee; border-top:none; padding:22px; border-radius:0 0 12px 12px;'>
                        <p>Xin chào <strong>{order.User.FullName}</strong>,</p>
                        <p>Đơn hàng <strong>#{order.Id}</strong> của bạn đã được xác nhận thanh toán thành công.</p>

                        <h3 style='color:#b8860b;'>Thông tin đơn hàng</h3>
                        <p><strong>Ngày đặt:</strong> {order.OrderDate:dd/MM/yyyy HH:mm}</p>
                        <p><strong>Trạng thái:</strong> {order.Status}</p>

                        <table style='border-collapse:collapse;width:100%;max-width:750px;'>
                            <thead>
                                <tr style='background:#f2f2f2;'>
                                    <th style='padding:10px;border:1px solid #ddd;text-align:left;'>Sản phẩm</th>
                                    <th style='padding:10px;border:1px solid #ddd;'>Số lượng</th>
                                    <th style='padding:10px;border:1px solid #ddd;text-align:right;'>Đơn giá</th>
                                    <th style='padding:10px;border:1px solid #ddd;text-align:right;'>Thành tiền</th>
                                </tr>
                            </thead>
                            <tbody>
                                {productRows}
                            </tbody>
                        </table>

                        <h3 style='color:#dc3545; text-align:right;'>Tổng tiền: {order.TotalPrice:#,##0} VNĐ</h3>

                        <p>Cảm ơn bạn đã mua hàng tại <strong>Royal Timepieces</strong>.</p>
                    </div>
                </div>
            ";

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(smtpUser, smtpPass)
            };

            var mail = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName),
                Subject = $"Hóa đơn đơn hàng #{order.Id} - Royal Timepieces",
                Body = body,
                IsBodyHtml = true
            };

            mail.To.Add(order.User.Email);

            await client.SendMailAsync(mail);
        }


        private async Task SendOrderConfirmationEmail(
        Order order,
        decimal subtotalPrice,
        decimal discountAmount,
        string? couponCode,
        string paymentMethod)
        {
            if (order.User == null || string.IsNullOrEmpty(order.User.Email))
            {
                return;
            }

            var smtpHost = _configuration["EmailSettings:SmtpHost"];
            var smtpPort = int.Parse(_configuration["EmailSettings:SmtpPort"] ?? "587");
            var smtpUser = _configuration["EmailSettings:SmtpUser"];
            var smtpPass = _configuration["EmailSettings:SmtpPass"];
            var fromEmail = _configuration["EmailSettings:FromEmail"];
            var fromName = _configuration["EmailSettings:FromName"] ?? "Royal Timepieces";

            if (string.IsNullOrEmpty(smtpHost) ||
                string.IsNullOrEmpty(smtpUser) ||
                string.IsNullOrEmpty(smtpPass) ||
                string.IsNullOrEmpty(fromEmail))
            {
                throw new Exception("Chưa cấu hình EmailSettings trong appsettings.json.");
            }

            var productRows = new StringBuilder();

            foreach (var item in order.OrderDetails)
            {
                productRows.Append($@"
            <tr>
                <td style='padding:10px;border:1px solid #ddd;'>{item.Product?.Name}</td>
                <td style='padding:10px;border:1px solid #ddd;text-align:center;'>{item.Quantity}</td>
                <td style='padding:10px;border:1px solid #ddd;text-align:right;'>{item.Price:#,##0} VNĐ</td>
                <td style='padding:10px;border:1px solid #ddd;text-align:right;'>{item.SubTotal:#,##0} VNĐ</td>
            </tr>
        ");
            }

            string couponText = string.IsNullOrWhiteSpace(couponCode)
                ? "Không sử dụng"
                : couponCode;

            var body = $@"
        <div style='font-family:Arial, sans-serif; color:#222; max-width:800px; margin:auto;'>
            <div style='background:#1a1a1a; padding:20px; border-radius:12px 12px 0 0;'>
                <h2 style='color:#b8860b; margin:0;'>ROYAL TIMEPIECES</h2>
                <p style='color:#fff; margin:6px 0 0;'>Xác nhận đặt hàng thành công</p>
            </div>

            <div style='border:1px solid #eee; border-top:none; padding:22px; border-radius:0 0 12px 12px;'>
                <p>Xin chào <strong>{order.User.FullName}</strong>,</p>

                <p>
                    Đơn hàng <strong>#{order.Id}</strong> của bạn đã được ghi nhận thành công.
                </p>

                <h3 style='color:#b8860b;'>Thông tin đơn hàng</h3>

                <p><strong>Mã đơn hàng:</strong> #{order.Id}</p>
                <p><strong>Ngày đặt:</strong> {order.OrderDate:dd/MM/yyyy HH:mm}</p>
                <p><strong>Trạng thái:</strong> {order.Status}</p>
                <p><strong>Phương thức thanh toán:</strong> {paymentMethod}</p>
                <p><strong>Mã giảm giá:</strong> {couponText}</p>

                <table style='border-collapse:collapse;width:100%;max-width:750px;'>
                    <thead>
                        <tr style='background:#f2f2f2;'>
                            <th style='padding:10px;border:1px solid #ddd;text-align:left;'>Sản phẩm</th>
                            <th style='padding:10px;border:1px solid #ddd;'>Số lượng</th>
                            <th style='padding:10px;border:1px solid #ddd;text-align:right;'>Đơn giá</th>
                            <th style='padding:10px;border:1px solid #ddd;text-align:right;'>Thành tiền</th>
                        </tr>
                    </thead>
                    <tbody>
                        {productRows}
                    </tbody>
                </table>

                <div style='margin-top:18px;text-align:right;'>
                    <p><strong>Tạm tính:</strong> {subtotalPrice:#,##0} VNĐ</p>
                    <p><strong>Giảm giá:</strong> -{discountAmount:#,##0} VNĐ</p>
                    <h3 style='color:#dc3545;'>Tổng thanh toán: {order.TotalPrice:#,##0} VNĐ</h3>
                </div>

                <p>
                    Cửa hàng sẽ xử lý đơn hàng của bạn trong thời gian sớm nhất.
                    Bạn có thể theo dõi trạng thái đơn hàng trong mục lịch sử đơn hàng.
                </p>

                <p>Cảm ơn bạn đã mua hàng tại <strong>Royal Timepieces</strong>.</p>
            </div>
        </div>
    ";

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(smtpUser, smtpPass)
            };

            var mail = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName),
                Subject = $"Xác nhận đơn hàng #{order.Id} - Royal Timepieces",
                Body = body,
                IsBodyHtml = true
            };

            mail.To.Add(order.User.Email);

            await client.SendMailAsync(mail);
        }
    }
}
