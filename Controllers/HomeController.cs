using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopDongHo_Project.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using System.Linq;
using System.Threading.Tasks;

namespace ShopDongHo_Project.Controllers
{
    public class PersonalizedProductSuggestion
    {
        public Product Product { get; set; } = new Product();

        public string Reason { get; set; } = "";
    }

    public class HomeController : Controller
    {
        private readonly AppDbContext _context;

        public HomeController(AppDbContext context)
        {
            _context = context;
        }

        // 1. Trang chủ: Tìm kiếm, Lọc, Phân trang, AI gợi ý và KIỂM TRA KHÓA
        public async Task<IActionResult> Index(string searchTerm, string brand, int page = 1)
        {
            // --- CHỐT CHẶN: KIỂM TRA TÀI KHOẢN BỊ KHÓA ---
            var userEmail = HttpContext.Session.GetString("UserEmail");

            if (!string.IsNullOrEmpty(userEmail))
            {
                var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == userEmail);

                if (user != null && user.IsLocked)
                {
                    HttpContext.Session.Clear();
                    TempData["ErrorMessage"] = "Tài khoản của bạn đã bị khóa do vi phạm chính sách!";
                    return RedirectToAction("Login", "Account");
                }
            }

            // --- DANH SÁCH SẢN PHẨM CHÍNH ---
            var query = _context.Products.AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                query = query.Where(p => p.Name.Contains(searchTerm));
            }

            if (!string.IsNullOrWhiteSpace(brand))
            {
                query = query.Where(p => p.Name.Contains(brand));
            }

            int pageSize = 8;

            if (page < 1)
            {
                page = 1;
            }

            int totalProducts = await query.CountAsync();

            int totalPages = (int)Math.Ceiling(totalProducts / (double)pageSize);

            if (totalPages == 0)
            {
                totalPages = 1;
            }

            if (page > totalPages)
            {
                page = totalPages;
            }

            var danhSachDongHo = await query
                .OrderBy(p => p.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            // =====================================================
            // AI GỢI Ý HÔM NAY
            // Tiêu chí:
            // 1. Ưu tiên sản phẩm còn hàng
            // 2. Ưu tiên sản phẩm bán chạy SoldCount cao
            // 3. Nếu chưa có lượt bán thì ưu tiên sản phẩm giá dễ tiếp cận
            // 4. Lấy 4 sản phẩm để hiển thị ở trang chủ
            // =====================================================
            var aiSuggestedProducts = await _context.Products
                .Where(p => p.Stock > 0)
                .OrderByDescending(p => p.SoldCount)
                .ThenBy(p => p.Price)
                .Take(4)
                .ToListAsync();

            // Nếu chưa có sản phẩm còn hàng, lấy tạm 4 sản phẩm giá thấp để tránh trống giao diện
            if (!aiSuggestedProducts.Any())
            {
                aiSuggestedProducts = await _context.Products
                    .OrderBy(p => p.Price)
                    .Take(4)
                    .ToListAsync();
            }

            ViewBag.AiSuggestedProducts = aiSuggestedProducts;
            ViewBag.PersonalizedProducts = await BuildPersonalizedSuggestions(userEmail);

            ViewData["CurrentSearch"] = searchTerm;
            ViewData["CurrentBrand"] = brand;

            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalProducts = totalProducts;

            return View(danhSachDongHo);
        }

        private async Task<List<PersonalizedProductSuggestion>> BuildPersonalizedSuggestions(string? userEmail)
        {
            if (string.IsNullOrWhiteSpace(userEmail))
            {
                return new List<PersonalizedProductSuggestion>();
            }

            var successStatuses = new[]
            {
                "Đã giao thành công",
                "Đã thanh toán",
                "Đã giao"
            };

            var purchasedProducts = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .Where(o => o.User != null &&
                            o.User.Email == userEmail &&
                            successStatuses.Contains(o.Status))
                .SelectMany(o => o.OrderDetails)
                .Where(od => od.Product != null)
                .Select(od => od.Product!)
                .ToListAsync();

            if (!purchasedProducts.Any())
            {
                return new List<PersonalizedProductSuggestion>();
            }

            var purchasedProductIds = purchasedProducts.Select(p => p.Id).ToHashSet();
            var favoriteBrandIds = purchasedProducts
                .Where(p => p.BrandId.HasValue)
                .GroupBy(p => p.BrandId!.Value)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .Take(3)
                .ToHashSet();

            var favoriteCategoryIds = purchasedProducts
                .Where(p => p.CategoryId.HasValue)
                .GroupBy(p => p.CategoryId!.Value)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .Take(3)
                .ToHashSet();

            var favoriteStyles = BuildFavoriteWords(purchasedProducts.Select(p => p.Style));
            var favoriteMachineTypes = BuildFavoriteWords(purchasedProducts.Select(p => p.MachineType));
            var favoriteMaterials = BuildFavoriteWords(purchasedProducts.Select(p => p.Material));
            decimal averagePrice = purchasedProducts.Average(p => p.Price);
            decimal minPreferredPrice = averagePrice * 0.65m;
            decimal maxPreferredPrice = averagePrice * 1.45m;

            var candidates = await _context.Products
                .AsNoTracking()
                .Where(p => p.Stock > 0 && !purchasedProductIds.Contains(p.Id))
                .ToListAsync();

            return candidates
                .Select(p => new
                {
                    Product = p,
                    Score = CalculatePersonalizedScore(
                        p,
                        favoriteBrandIds,
                        favoriteCategoryIds,
                        favoriteStyles,
                        favoriteMachineTypes,
                        favoriteMaterials,
                        minPreferredPrice,
                        maxPreferredPrice),
                    Reason = BuildPersonalizedReason(
                        p,
                        favoriteBrandIds,
                        favoriteStyles,
                        favoriteMachineTypes,
                        favoriteMaterials,
                        minPreferredPrice,
                        maxPreferredPrice)
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.Product.SoldCount)
                .ThenBy(x => Math.Abs(x.Product.Price - averagePrice))
                .Take(4)
                .Select(x => new PersonalizedProductSuggestion
                {
                    Product = x.Product,
                    Reason = x.Reason
                })
                .ToList();
        }

        private HashSet<string> BuildFavoriteWords(IEnumerable<string?> values)
        {
            return values
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .SelectMany(v => NormalizeText(v!).Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Where(w => w.Length >= 3)
                .GroupBy(w => w)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .Take(8)
                .ToHashSet();
        }

        private int CalculatePersonalizedScore(
            Product product,
            HashSet<int> favoriteBrandIds,
            HashSet<int> favoriteCategoryIds,
            HashSet<string> favoriteStyles,
            HashSet<string> favoriteMachineTypes,
            HashSet<string> favoriteMaterials,
            decimal minPreferredPrice,
            decimal maxPreferredPrice)
        {
            int score = 0;

            if (product.BrandId.HasValue && favoriteBrandIds.Contains(product.BrandId.Value)) score += 30;
            if (product.CategoryId.HasValue && favoriteCategoryIds.Contains(product.CategoryId.Value)) score += 20;
            if (HasMatchingWords(product.Style, favoriteStyles)) score += 25;
            if (HasMatchingWords(product.MachineType, favoriteMachineTypes)) score += 18;
            if (HasMatchingWords(product.Material, favoriteMaterials)) score += 12;
            if (product.Price >= minPreferredPrice && product.Price <= maxPreferredPrice) score += 18;
            if (product.SoldCount > 0) score += Math.Min(product.SoldCount, 12);

            return score;
        }

        private string BuildPersonalizedReason(
            Product product,
            HashSet<int> favoriteBrandIds,
            HashSet<string> favoriteStyles,
            HashSet<string> favoriteMachineTypes,
            HashSet<string> favoriteMaterials,
            decimal minPreferredPrice,
            decimal maxPreferredPrice)
        {
            if (product.BrandId.HasValue && favoriteBrandIds.Contains(product.BrandId.Value))
            {
                return "Cùng thương hiệu với sản phẩm bạn từng mua.";
            }

            if (HasMatchingWords(product.Style, favoriteStyles))
            {
                return "Hợp với phong cách bạn đã chọn trước đây.";
            }

            if (HasMatchingWords(product.MachineType, favoriteMachineTypes))
            {
                return "Có loại máy giống gu mua sắm của bạn.";
            }

            if (HasMatchingWords(product.Material, favoriteMaterials))
            {
                return "Có chất liệu gần với sản phẩm bạn từng quan tâm.";
            }

            if (product.Price >= minPreferredPrice && product.Price <= maxPreferredPrice)
            {
                return "Nằm trong khoảng giá gần với lịch sử mua của bạn.";
            }

            return "Được AI chọn dựa trên lịch sử mua và sản phẩm còn hàng.";
        }

        private bool HasMatchingWords(string? value, HashSet<string> favoriteWords)
        {
            if (string.IsNullOrWhiteSpace(value) || !favoriteWords.Any())
            {
                return false;
            }

            var words = NormalizeText(value)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length >= 3)
                .ToHashSet();

            return words.Overlaps(favoriteWords);
        }

        private string NormalizeText(string text)
        {
            string normalizedString = text.Normalize(System.Text.NormalizationForm.FormD);
            var stringBuilder = new System.Text.StringBuilder();

            foreach (char c in normalizedString)
            {
                var unicodeCategory = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);

                if (unicodeCategory != System.Globalization.UnicodeCategory.NonSpacingMark)
                {
                    stringBuilder.Append(c);
                }
            }

            return stringBuilder
                .ToString()
                .Normalize(System.Text.NormalizationForm.FormC)
                .Replace("đ", "d")
                .Replace("Đ", "D")
                .ToLowerInvariant();
        }

        // 2. Trang Giỏ hàng
        public IActionResult Cart()
        {
            return View();
        }

        // ==========================================================
        // 3. XỬ LÝ LỊCH SỬ MUA HÀNG
        // ==========================================================

        public async Task<IActionResult> MyOrders()
        {
            var userEmail = HttpContext.Session.GetString("UserEmail");

            if (string.IsNullOrEmpty(userEmail))
            {
                return RedirectToAction("Login", "Account");
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == userEmail);

            if (user != null && user.IsLocked)
            {
                HttpContext.Session.Clear();
                return RedirectToAction("Login", "Account");
            }

            var orders = await _context.Orders
                .Include(o => o.OrderDetails!)
                    .ThenInclude(od => od.Product)
                .Where(o => o.User != null && o.User.Email == userEmail)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }

        // Hàm xử lý Hủy đơn hàng
        [HttpPost]
        public async Task<IActionResult> CancelOrder(int id)
        {
            var userEmail = HttpContext.Session.GetString("UserEmail");

            if (string.IsNullOrWhiteSpace(userEmail))
            {
                return Json(new
                {
                    success = false,
                    message = "Vui lòng đăng nhập để hủy đơn hàng."
                });
            }

            var order = await _context.Orders
                .Include(o => o.User)
                .FirstOrDefaultAsync(o => o.Id == id &&
                                          o.User != null &&
                                          o.User.Email == userEmail);

            if (order == null)
            {
                return Json(new
                {
                    success = false,
                    message = "Không tìm thấy đơn hàng của bạn."
                });
            }

            if (order.Status == "Chờ xử lý")
            {
                order.Status = "Đã hủy";
                await _context.SaveChangesAsync();

                var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == userEmail);

                int cancelCount = await _context.Orders
                    .CountAsync(o => o.User != null &&
                                     o.User.Email == userEmail &&
                                     o.Status == "Đã hủy");

                if (cancelCount >= 5 && user != null)
                {
                    user.IsLocked = true;
                    await _context.SaveChangesAsync();

                    return Json(new
                    {
                        success = true,
                        isLocked = true
                    });
                }

                return Json(new
                {
                    success = true
                });
            }

            return Json(new
            {
                success = false,
                message = "Không thể hủy đơn hàng ở trạng thái này!"
            });
        }

        // ==========================================================

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }
    }
}
