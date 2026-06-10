using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ShopDongHo_Project.Models;

namespace ShopDongHo_Project.Controllers
{
    public class ProductsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;

        public ProductsController(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
            _httpClient = new HttpClient();
        }

        private bool IsAdmin()
        {
            return HttpContext.Session.GetString("UserRole") == "Admin";
        }

        public async Task<IActionResult> Index()
        {
            if (!IsAdmin()) return RedirectToAction("Index", "Home");

            var products = await _context.Products
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .OrderByDescending(p => p.Id)
                .ToListAsync();

            return View(products);
        }

        // Xem chi tiết và nạp bình luận phân cấp
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var product = await _context.Products
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (product == null) return NotFound();

            ViewBag.SimilarProducts = await FindSimilarProducts(product);

            var reviews = await _context.ProductReviews
                .Where(r => r.ProductId == id && r.ParentId == null)
                .Include(r => r.User)
                .Include(r => r.Replies)
                    .ThenInclude(reply => reply.User)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            ViewBag.Reviews = reviews;

            return View(product);
        }

        private async Task<List<Product>> FindSimilarProducts(Product product)
        {
            var minPrice = product.Price * 0.65m;
            var maxPrice = product.Price * 1.35m;

            var candidates = await _context.Products
                .AsNoTracking()
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .Where(p => p.Id != product.Id && p.Stock > 0)
                .ToListAsync();

            return candidates
                .Select(p => new
                {
                    Product = p,
                    Score = CalculateSimilarityScore(product, p, minPrice, maxPrice)
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.Product.SoldCount)
                .ThenBy(x => Math.Abs(x.Product.Price - product.Price))
                .Take(4)
                .Select(x => x.Product)
                .ToList();
        }

        private int CalculateSimilarityScore(Product current, Product candidate, decimal minPrice, decimal maxPrice)
        {
            int score = 0;

            if (current.BrandId.HasValue && current.BrandId == candidate.BrandId) score += 35;
            if (current.CategoryId.HasValue && current.CategoryId == candidate.CategoryId) score += 20;
            if (IsSimilarText(current.Style, candidate.Style)) score += 20;
            if (IsSimilarText(current.MachineType, candidate.MachineType)) score += 15;
            if (IsSimilarText(current.Material, candidate.Material)) score += 10;
            if (candidate.Price >= minPrice && candidate.Price <= maxPrice) score += 20;
            if (candidate.SoldCount > 0) score += Math.Min(candidate.SoldCount, 10);

            return score;
        }

        private bool IsSimilarText(string? first, string? second)
        {
            if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(second))
            {
                return false;
            }

            var firstWords = NormalizeSearchText(first)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length >= 3)
                .ToHashSet();

            var secondWords = NormalizeSearchText(second)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length >= 3)
                .ToHashSet();

            return firstWords.Overlaps(secondWords);
        }

        private string NormalizeSearchText(string text)
        {
            string normalizedString = text.Normalize(NormalizationForm.FormD);
            var stringBuilder = new StringBuilder();

            foreach (char c in normalizedString)
            {
                System.Globalization.UnicodeCategory unicodeCategory = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);

                if (unicodeCategory != System.Globalization.UnicodeCategory.NonSpacingMark)
                {
                    stringBuilder.Append(c);
                }
            }

            return stringBuilder
                .ToString()
                .Normalize(NormalizationForm.FormC)
                .Replace("đ", "d")
                .Replace("Đ", "D")
                .ToLowerInvariant();
        }

        // Lưu đánh giá hoặc phản hồi
        [HttpPost]
        public async Task<IActionResult> AddReview(int ProductId, int Rating, string Comment, int? ParentId)
        {
            var sessionUser = HttpContext.Session.GetString("UserName");

            if (string.IsNullOrEmpty(sessionUser))
            {
                return RedirectToAction("Login", "Account");
            }

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Email == sessionUser || u.FullName == sessionUser);

            if (user == null) return NotFound();

            var review = new ProductReview
            {
                ProductId = ProductId,
                UserId = user.Id,
                Rating = Rating,
                Comment = Comment,
                ParentId = ParentId,
                CreatedAt = DateTime.Now
            };

            _context.ProductReviews.Add(review);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Details), new { id = ProductId });
        }

        // =========================
        // THANH TOÁN CHUYỂN KHOẢN
        // =========================

        public IActionResult ManualPayment(int orderId)
        {
            var userEmail = HttpContext.Session.GetString("UserEmail");

            if (string.IsNullOrWhiteSpace(userEmail))
            {
                return RedirectToAction("Login", "Account");
            }

            var order = _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefault(o => o.Id == orderId &&
                                     o.User != null &&
                                     o.User.Email == userEmail);

            if (order == null)
            {
                return NotFound();
            }

            if (order.PaymentMethod != "BANK_TRANSFER")
            {
                TempData["Error"] = "Đơn hàng này không sử dụng phương thức chuyển khoản.";
                return RedirectToAction("MyOrders", "Home");
            }

            if (order.Status != "Chờ xử lý")
            {
                TempData["Error"] = "Đơn hàng này không thể thanh toán lại.";
                return RedirectToAction("MyOrders", "Home");
            }

            return View(order);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SubmitManualPayment(int orderId)
        {
            var userEmail = HttpContext.Session.GetString("UserEmail");

            if (string.IsNullOrWhiteSpace(userEmail))
            {
                return RedirectToAction("Login", "Account");
            }

            var order = _context.Orders
                .Include(o => o.User)
                .FirstOrDefault(o => o.Id == orderId &&
                                     o.User != null &&
                                     o.User.Email == userEmail);

            if (order == null)
            {
                return NotFound();
            }

            if (order.PaymentMethod != "BANK_TRANSFER")
            {
                return RedirectToAction("MyOrders", "Home");
            }

            if (order.Status != "Chờ xử lý")
            {
                return RedirectToAction("MyOrders", "Home");
            }

            order.PaymentName = order.User?.FullName;
            order.PaymentPhone = order.User?.Phone;
            order.PaymentNote = "Khách đã bấm xác nhận đã chuyển khoản.";
            order.Status = "Chờ xác nhận thanh toán";

            _context.SaveChanges();

            TempData["Success"] = "Đã ghi nhận thanh toán. Sau khi admin xác nhận, hệ thống sẽ gửi thông báo qua email.";

            return RedirectToAction("MyOrders", "Home");
        }

        // =========================
        // CRUD SẢN PHẨM
        // =========================

        public IActionResult Create()
        {
            if (!IsAdmin()) return RedirectToAction("Index", "Home");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Id,Name,Price,Description,ImageUrl,BrandId,CategoryId,Style,Material,MachineType,Stock,SoldCount")]
            Product product)
        {
            if (!IsAdmin()) return RedirectToAction("Index", "Home");

            if (product.Stock < 0)
            {
                ModelState.AddModelError("Stock", "Số lượng tồn kho không được nhỏ hơn 0.");
            }

            if (product.Price < 0)
            {
                ModelState.AddModelError("Price", "Giá sản phẩm không được nhỏ hơn 0.");
            }

            if (ModelState.IsValid)
            {
                if (product.SoldCount < 0)
                {
                    product.SoldCount = 0;
                }

                _context.Products.Add(product);
                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            return View(product);
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (!IsAdmin()) return RedirectToAction("Index", "Home");

            if (id == null) return NotFound();

            var product = await _context.Products.FindAsync(id);

            if (product == null) return NotFound();

            return View(product);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,Name,Price,Description,ImageUrl,BrandId,CategoryId,Style,Material,MachineType,Stock,SoldCount")]
            Product product)
        {
            if (!IsAdmin()) return RedirectToAction("Index", "Home");

            if (id != product.Id) return NotFound();

            if (product.Stock < 0)
            {
                ModelState.AddModelError("Stock", "Số lượng tồn kho không được nhỏ hơn 0.");
            }

            if (product.Price < 0)
            {
                ModelState.AddModelError("Price", "Giá sản phẩm không được nhỏ hơn 0.");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    if (product.SoldCount < 0)
                    {
                        product.SoldCount = 0;
                    }

                    _context.Update(product);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ProductExists(product.Id)) return NotFound();
                    else throw;
                }

                return RedirectToAction(nameof(Index));
            }

            return View(product);
        }

        public async Task<IActionResult> Delete(int? id)
        {
            if (!IsAdmin()) return RedirectToAction("Index", "Home");

            if (id == null) return NotFound();

            var product = await _context.Products.FirstOrDefaultAsync(m => m.Id == id);

            if (product == null) return NotFound();

            return View(product);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            if (!IsAdmin()) return RedirectToAction("Index", "Home");

            var product = await _context.Products.FindAsync(id);

            if (product != null)
            {
                _context.Products.Remove(product);
            }

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // =========================
        // AI TẠO MÔ TẢ SẢN PHẨM - GEMINI
        // =========================

        [HttpPost]
        [Route("Products/GenerateDescription")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> GenerateDescription([FromBody] GenerateProductDescriptionRequest request)
        {
            if (!IsAdmin())
            {
                return Json(new
                {
                    success = false,
                    message = "Bạn không có quyền sử dụng chức năng này."
                });
            }

            if (request == null || string.IsNullOrWhiteSpace(request.Name))
            {
                return Json(new
                {
                    success = false,
                    message = "Vui lòng nhập tên sản phẩm trước khi tạo mô tả."
                });
            }

            string productName = request.Name.Trim();
            decimal productPrice = request.Price;
            string oldDescription = request.Description?.Trim() ?? "";
            string style = request.Style?.Trim() ?? "";
            string material = request.Material?.Trim() ?? "";
            string machineType = request.MachineType?.Trim() ?? "";

            var apiKey = _configuration["Gemini:ApiKey"];
            var model = _configuration["Gemini:Model"] ?? "gemini-2.0-flash";

            if (string.IsNullOrWhiteSpace(apiKey) || apiKey == "DAN_GEMINI_API_KEY_CUA_BAN_VAO_DAY")
            {
                return Json(new
                {
                    success = true,
                    description = BuildLocalProductDescription(productName, productPrice, style, material, machineType, oldDescription),
                    note = "Đang dùng mô tả tự động nội bộ vì chưa cấu hình Gemini API key."
                });
            }

            try
            {
                string prompt = $@"
Bạn là nhân viên viết nội dung bán hàng cho website đồng hồ nam Royal Timepieces.

Hãy viết mô tả sản phẩm bằng tiếng Việt cho sản phẩm sau:
- Tên sản phẩm: {productName}
- Giá: {productPrice:#,##0} VNĐ
- Phong cách: {style}
- Chất liệu: {material}
- Loại máy: {machineType}
- Mô tả cũ nếu có: {oldDescription}

Yêu cầu:
- Viết 1 đoạn mô tả khoảng 80 đến 120 từ.
- Văn phong sang trọng, dễ hiểu, phù hợp website bán đồng hồ nam.
- Chỉ dùng thông tin được cung cấp, không bịa thông số kỹ thuật quá chi tiết.
- Nêu được phong cách, đối tượng phù hợp và lý do nên chọn sản phẩm.
- Không dùng markdown.
- Không dùng dấu gạch đầu dòng.
";

                string url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";

                var requestBody = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new[]
                            {
                                new
                                {
                                    text = prompt
                                }
                            }
                        }
                    },
                    generationConfig = new
                    {
                        temperature = 0.7,
                        maxOutputTokens = 500
                    }
                };

                string json = JsonSerializer.Serialize(requestBody);

                using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
                httpRequest.Headers.Add("x-goog-api-key", apiKey);
                httpRequest.Content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await _httpClient.SendAsync(httpRequest);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    if (response.StatusCode == HttpStatusCode.TooManyRequests)
                    {
                        return Json(new
                        {
                            success = true,
                            description = BuildLocalProductDescription(productName, productPrice, style, material, machineType, oldDescription),
                            note = "Gemini AI đang bị giới hạn lượt gọi miễn phí, nên hệ thống dùng mô tả nội bộ."
                        });
                    }

                    if (response.StatusCode == HttpStatusCode.Unauthorized ||
                        response.StatusCode == HttpStatusCode.Forbidden)
                    {
                        return Json(new
                        {
                            success = false,
                            message = "Gemini API key chưa đúng hoặc chưa được cấp quyền. Kiểm tra lại Gemini:ApiKey trong appsettings.json."
                        });
                    }

                    return Json(new
                    {
                        success = true,
                        description = BuildLocalProductDescription(productName, productPrice, style, material, machineType, oldDescription),
                        note = "Gemini AI đang lỗi, nên hệ thống dùng mô tả nội bộ."
                    });
                }

                string aiDescription = ExtractGeminiText(responseContent);

                if (string.IsNullOrWhiteSpace(aiDescription))
                {
                    aiDescription = BuildLocalProductDescription(productName, productPrice, style, material, machineType, oldDescription);
                }

                return Json(new
                {
                    success = true,
                    description = aiDescription.Trim()
                });
            }
            catch
            {
                return Json(new
                {
                    success = true,
                    description = BuildLocalProductDescription(productName, productPrice, style, material, machineType, oldDescription),
                    note = "Gemini AI đang lỗi kết nối, nên hệ thống dùng mô tả nội bộ."
                });
            }
        }

        [HttpPost]
        [Route("Products/CompareProducts")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> CompareProducts([FromBody] CompareProductsRequest request)
        {
            if (request == null || request.ProductIds == null || request.ProductIds.Count != 2)
            {
                return Json(new
                {
                    success = false,
                    message = "Bạn hãy chọn đúng 2 sản phẩm để AI so sánh."
                });
            }

            var ids = request.ProductIds.Distinct().ToList();

            if (ids.Count != 2)
            {
                return Json(new
                {
                    success = false,
                    message = "Hai sản phẩm so sánh không được trùng nhau."
                });
            }

            var products = await _context.Products
                .AsNoTracking()
                .Where(p => ids.Contains(p.Id))
                .ToListAsync();

            if (products.Count != 2)
            {
                return Json(new
                {
                    success = false,
                    message = "Không tìm thấy đủ 2 sản phẩm để so sánh."
                });
            }

            var first = products.First(p => p.Id == ids[0]);
            var second = products.First(p => p.Id == ids[1]);

            return Json(new
            {
                success = true,
                products = products.Select(p => new
                {
                    id = p.Id,
                    name = p.Name,
                    price = p.Price,
                    imageUrl = p.ImageUrl,
                    stock = p.Stock,
                    soldCount = p.SoldCount,
                    style = p.Style ?? "Đang cập nhật",
                    material = p.Material ?? "Đang cập nhật",
                    machineType = p.MachineType ?? "Đang cập nhật"
                }),
                analysis = BuildLocalProductComparison(first, second)
            });
        }

        private string BuildLocalProductComparison(Product first, Product second)
        {
            var sb = new StringBuilder();
            var cheaper = first.Price <= second.Price ? first : second;
            var premium = first.Price > second.Price ? first : second;
            var betterStock = first.Stock >= second.Stock ? first : second;
            var bestSeller = first.SoldCount >= second.SoldCount ? first : second;

            sb.AppendLine($"AI so sánh nhanh giữa {first.Name} và {second.Name}:");
            sb.AppendLine();
            sb.AppendLine($"- Về giá: {cheaper.Name} dễ tiếp cận hơn với giá {cheaper.Price:#,##0} VNĐ.");

            if (first.Price != second.Price)
            {
                sb.AppendLine($"- Phân khúc cao hơn: {premium.Name} có giá {premium.Price:#,##0} VNĐ, phù hợp nếu bạn muốn mẫu nổi bật hơn về ngân sách.");
            }

            sb.AppendLine($"- Về phong cách: {first.Name} thiên về {(string.IsNullOrWhiteSpace(first.Style) ? "phong cách đang cập nhật" : first.Style)}, còn {second.Name} thiên về {(string.IsNullOrWhiteSpace(second.Style) ? "phong cách đang cập nhật" : second.Style)}.");
            sb.AppendLine($"- Về loại máy: {first.Name} dùng {(string.IsNullOrWhiteSpace(first.MachineType) ? "loại máy đang cập nhật" : first.MachineType)}, {second.Name} dùng {(string.IsNullOrWhiteSpace(second.MachineType) ? "loại máy đang cập nhật" : second.MachineType)}.");
            sb.AppendLine($"- Về độ an toàn khi mua: {betterStock.Name} đang còn kho tốt hơn với {betterStock.Stock} sản phẩm.");

            if (bestSeller.SoldCount > 0)
            {
                sb.AppendLine($"- Về độ phổ biến: {bestSeller.Name} đang nhỉnh hơn vì đã bán {bestSeller.SoldCount} sản phẩm.");
            }

            sb.AppendLine();

            if (cheaper.Id == bestSeller.Id)
            {
                sb.AppendLine($"Kết luận: Nếu bạn muốn lựa chọn cân bằng giữa giá tốt và độ phổ biến, nên chọn {cheaper.Name}.");
            }
            else if (premium.SoldCount > cheaper.SoldCount && premium.Stock > 0)
            {
                sb.AppendLine($"Kết luận: Nếu ngân sách thoải mái và muốn mẫu được nhiều khách chọn hơn, {premium.Name} là lựa chọn đáng cân nhắc. Nếu muốn tiết kiệm hơn, chọn {cheaper.Name}.");
            }
            else
            {
                sb.AppendLine($"Kết luận: Nếu ưu tiên tiết kiệm, chọn {cheaper.Name}. Nếu ưu tiên phong cách hoặc phân khúc cao hơn, chọn {premium.Name}.");
            }

            return sb.ToString();
        }

        private string BuildLocalProductDescription(string name, decimal price, string style, string material, string machineType, string oldDescription)
        {
            string priceText = price > 0 ? $" với mức giá {price:#,##0} VNĐ" : "";
            string styleText = string.IsNullOrWhiteSpace(style) ? "thanh lịch" : style.ToLower();
            string materialText = string.IsNullOrWhiteSpace(material) ? "" : $" Chất liệu {material.ToLower()} giúp sản phẩm thêm chắc chắn và chỉn chu.";
            string machineText = string.IsNullOrWhiteSpace(machineType) ? "" : $" Bộ máy {machineType} phù hợp với người dùng cần sự ổn định trong quá trình sử dụng.";

            if (!string.IsNullOrWhiteSpace(oldDescription) && oldDescription.Length > 30)
            {
                return $"{name} là mẫu đồng hồ nổi bật tại Royal Timepieces{priceText}. Sản phẩm mang phong cách {styleText}, dễ phối với nhiều trang phục và phù hợp cho cả công việc, gặp gỡ đối tác hoặc sử dụng hằng ngày.{materialText}{machineText} Với vẻ ngoài tinh tế, {name} là lựa chọn phù hợp cho những ai muốn thể hiện gu thẩm mỹ chỉn chu và hiện đại.";
            }

            return $"{name} là mẫu đồng hồ được Royal Timepieces lựa chọn dành cho khách hàng yêu thích phong cách {styleText}{priceText}. Sản phẩm phù hợp để sử dụng khi đi làm, gặp gỡ bạn bè hoặc làm quà tặng cho người thân.{materialText}{machineText} Thiết kế dễ đeo, dễ phối đồ và tạo cảm giác lịch sự giúp {name} trở thành lựa chọn đáng cân nhắc trong bộ sưu tập đồng hồ của bạn.";
        }

        private string ExtractGeminiText(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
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

        private bool ProductExists(int id)
        {
            return _context.Products.Any(e => e.Id == id);
        }
    }

    public class GenerateProductDescriptionRequest
    {
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public string? Description { get; set; }
        public string? Style { get; set; }
        public string? Material { get; set; }
        public string? MachineType { get; set; }
    }

    public class CompareProductsRequest
    {
        public List<int> ProductIds { get; set; } = new List<int>();
    }
}
