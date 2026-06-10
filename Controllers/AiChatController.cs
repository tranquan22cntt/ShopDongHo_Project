using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ShopDongHo_Project.Models;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace ShopDongHo_Project.Controllers
{
    public class AiChatController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;

        public AiChatController(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
            _httpClient = new HttpClient();
        }

        public class ChatRequest
        {
            public string? Message { get; set; }
        }

        public class ProductSuggestDto
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public decimal Price { get; set; }
            public string ImageUrl { get; set; } = "";
            public int Stock { get; set; }
            public int SoldCount { get; set; }
            public string Style { get; set; } = "";
            public string Material { get; set; } = "";
            public string MachineType { get; set; } = "";
            public string Description { get; set; } = "";
        }

        [HttpPost]
        [Route("AiChat/Ask")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Ask([FromBody] ChatRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Message))
            {
                return Json(new
                {
                    success = false,
                    reply = "Bạn hãy nhập nội dung cần tư vấn nhé."
                });
            }

            string userMessage = request.Message.Trim();
            string normalized = RemoveDiacritics(userMessage).ToLower();

            var products = await FindSuggestedProducts(normalized);

            string reply;

            try
            {
                reply = await AskGemini(userMessage, products);
            }
            catch
            {
                reply = BuildFallbackReply(userMessage, normalized, products);
            }

            await SaveChatHistory(userMessage, reply);

            var productDtos = products.Select(p => new ProductSuggestDto
            {
                Id = p.Id,
                Name = p.Name,
                Price = p.Price,
                ImageUrl = p.ImageUrl ?? "/images/no-image.png",
                Stock = p.Stock,
                SoldCount = p.SoldCount,
                Style = p.Style ?? "",
                Material = p.Material ?? "",
                MachineType = p.MachineType ?? "",
                Description = p.Description ?? ""
            }).ToList();

            return Json(new
            {
                success = true,
                reply = reply,
                products = productDtos
            });
        }

        private async Task<List<Product>> FindSuggestedProducts(string normalized)
        {
            var query = _context.Products
                .AsNoTracking()
                .Where(p => p.Stock > 0);

            var priceFilter = ExtractPriceFilter(normalized);

            if (priceFilter.MinPrice.HasValue)
            {
                query = query.Where(p => p.Price >= priceFilter.MinPrice.Value);
            }

            if (priceFilter.MaxPrice.HasValue)
            {
                query = query.Where(p => p.Price <= priceFilter.MaxPrice.Value);
            }

            if (ContainsAny(normalized, "rolex"))
            {
                query = query.Where(p => p.Name.Contains("Rolex"));
            }
            else if (ContainsAny(normalized, "omega"))
            {
                query = query.Where(p => p.Name.Contains("Omega"));
            }
            else if (ContainsAny(normalized, "casio"))
            {
                query = query.Where(p => p.Name.Contains("Casio"));
            }
            else if (ContainsAny(normalized, "seiko"))
            {
                query = query.Where(p => p.Name.Contains("Seiko"));
            }
            else if (ContainsAny(normalized, "cartier"))
            {
                query = query.Where(p => p.Name.Contains("Cartier"));
            }
            else if (ContainsAny(normalized, "apple"))
            {
                query = query.Where(p => p.Name.Contains("Apple"));
            }

            if (ContainsAny(normalized, "the thao", "nang dong", "tre trung"))
            {
                query = query.Where(p =>
                    (p.Style != null && p.Style.Contains("Thể thao")) ||
                    (p.Style != null && p.Style.Contains("trẻ trung")) ||
                    (p.Description != null && p.Description.Contains("thể thao")));
            }

            if (ContainsAny(normalized, "sang trong", "cao cap", "dang cap", "lich lam", "doanh nhan"))
            {
                query = query.Where(p =>
                    (p.Style != null && p.Style.Contains("sang")) ||
                    (p.Style != null && p.Style.Contains("đẳng cấp")) ||
                    (p.Description != null && p.Description.Contains("sang")));
            }

            if (ContainsAny(normalized, "quartz", "pin"))
            {
                query = query.Where(p =>
                    p.MachineType != null && p.MachineType.Contains("Quartz"));
            }

            if (ContainsAny(normalized, "co", "automatic", "tu dong"))
            {
                query = query.Where(p =>
                    p.MachineType != null &&
                    (p.MachineType.Contains("Automatic") || p.MachineType.Contains("Cơ")));
            }

            if (ContainsAny(normalized, "ban chay", "hot", "pho bien", "nhieu nguoi mua"))
            {
                return await query
                    .OrderByDescending(p => p.SoldCount)
                    .ThenBy(p => p.Price)
                    .Take(4)
                    .ToListAsync();
            }

            if (ContainsAny(normalized, "re", "gia tot", "tiet kiem", "binh dan"))
            {
                return await query
                    .OrderBy(p => p.Price)
                    .Take(4)
                    .ToListAsync();
            }

            if (ContainsAny(normalized, "tren", "hon", "cao cap", "dat tien", "premium") && priceFilter.MinPrice.HasValue)
            {
                return await query
                    .OrderBy(p => p.Price)
                    .Take(4)
                    .ToListAsync();
            }

            return await query
                .OrderByDescending(p => p.SoldCount)
                .ThenBy(p => p.Price)
                .Take(4)
                .ToListAsync();
        }

        private async Task<string> AskGemini(string userMessage, List<Product> products)
        {
            string apiKey = _configuration["GeminiSettings:ApiKey"] ?? _configuration["Gemini:ApiKey"] ?? "";
            string model = _configuration["GeminiSettings:Model"] ?? _configuration["Gemini:Model"] ?? "gemini-2.0-flash";

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new Exception("Chưa cấu hình Gemini API key.");
            }

            string productContext = BuildProductContext(products);

            string prompt = $@"
Bạn là Royal AI, trợ lý tư vấn bán đồng hồ cho website Royal Timepieces.

Nhiệm vụ:
- Trả lời bằng tiếng Việt, thân thiện, tự nhiên, ngắn gọn.
- Chỉ tư vấn dựa trên danh sách sản phẩm được cung cấp từ SQL Server.
- Không bịa sản phẩm ngoài danh sách.
- Nếu danh sách sản phẩm trống, hãy nói chưa tìm thấy sản phẩm phù hợp và gợi ý người dùng đổi ngân sách hoặc phong cách.
- Nếu có sản phẩm, hãy nêu 2-3 mẫu phù hợp nhất và lý do chọn.
- Có thể nhắc người dùng bấm vào card sản phẩm bên dưới để xem chi tiết.
- Nếu khách hỏi về giá trên/dưới/từ khoảng nào, hãy tôn trọng đúng khoảng giá đó.
- Nếu khách hỏi chính sách mua hàng, thanh toán, giao hàng, mã giảm giá, hãy trả lời như nhân viên tư vấn cửa hàng.
- Không nói mình là Gemini, chỉ nói là Royal AI.

Câu hỏi của khách:
{userMessage}

Danh sách sản phẩm lấy từ SQL Server:
{productContext}
";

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
                    maxOutputTokens = 600
                }
            };

            string url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={apiKey}";

            string json = JsonSerializer.Serialize(requestBody);

            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(url, content);
            string responseText = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception("Gemini API lỗi: " + responseText);
            }

            using var doc = JsonDocument.Parse(responseText);

            var root = doc.RootElement;

            var text = root
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

            return string.IsNullOrWhiteSpace(text)
                ? BuildFallbackReply(userMessage, RemoveDiacritics(userMessage).ToLower(), products)
                : text;
        }

        private string BuildProductContext(List<Product> products)
        {
            if (products == null || !products.Any())
            {
                return "Không có sản phẩm phù hợp.";
            }

            var sb = new StringBuilder();

            foreach (var p in products)
            {
                sb.AppendLine($"- ID: {p.Id}");
                sb.AppendLine($"  Tên: {p.Name}");
                sb.AppendLine($"  Giá: {p.Price:#,##0} VNĐ");
                sb.AppendLine($"  Còn kho: {p.Stock}");
                sb.AppendLine($"  Đã bán: {p.SoldCount}");
                sb.AppendLine($"  Phong cách: {p.Style}");
                sb.AppendLine($"  Chất liệu: {p.Material}");
                sb.AppendLine($"  Loại máy: {p.MachineType}");
                sb.AppendLine($"  Mô tả: {p.Description}");
                sb.AppendLine();
            }

            return sb.ToString();
        }

        private string BuildFallbackReply(string originalMessage, string normalized, List<Product> products)
        {
            if (ContainsAny(normalized, "xin chao", "hello", "hi", "chao"))
            {
                return "Xin chào! Tôi là Royal AI. Bạn có thể hỏi tôi về đồng hồ theo giá, phong cách, chất liệu, loại máy hoặc sản phẩm bán chạy.";
            }

            if (ContainsAny(normalized, "thanh toan", "cod", "chuyen khoan", "qr"))
            {
                return "Royal Timepieces hỗ trợ 2 phương thức thanh toán: thanh toán bằng tiền mặt và chuyển khoản ngân hàng bằng mã QR. Nếu chọn tiền mặt, đơn hàng được xác nhận thành công ngay. Nếu chọn chuyển khoản, đơn hàng chỉ thành công sau khi Admin xác nhận đã nhận thanh toán.";
            }

            if (ContainsAny(normalized, "giao hang", "van chuyen", "nhan hang"))
            {
                return "Sau khi đặt hàng thành công, cửa hàng sẽ xử lý đơn và cập nhật trạng thái trong lịch sử đơn hàng. Bạn có thể theo dõi đơn hàng trong mục Lịch sử.";
            }

            if (ContainsAny(normalized, "ma giam gia", "coupon", "giam gia"))
            {
                return "Bạn có thể nhập mã giảm giá tại trang giỏ hàng. Hệ thống sẽ tự kiểm tra mã còn hiệu lực hay không và tự động tính lại tổng tiền.";
            }

            if (!products.Any())
            {
                return "Tôi chưa tìm thấy sản phẩm phù hợp với yêu cầu này. Bạn có thể hỏi theo dạng: đồng hồ dưới 5 triệu, đồng hồ thể thao, đồng hồ sang trọng hoặc sản phẩm bán chạy.";
            }

            var sb = new StringBuilder();

            sb.AppendLine("Tôi gợi ý cho bạn một số mẫu phù hợp từ cửa hàng:");

            foreach (var p in products.Take(3))
            {
                sb.AppendLine($"- {p.Name}: {p.Price:#,##0} VNĐ, còn {p.Stock} sản phẩm.");
            }

            sb.AppendLine("Bạn có thể bấm vào sản phẩm bên dưới để xem chi tiết.");

            return sb.ToString();
        }

        private async Task SaveChatHistory(string userMessage, string aiReply)
        {
            try
            {
                var userEmail = HttpContext.Session.GetString("UserEmail");

                var user = string.IsNullOrEmpty(userEmail)
                    ? null
                    : await _context.Users.FirstOrDefaultAsync(u => u.Email == userEmail);

                var history = new ChatHistory
                {
                    UserId = user?.Id,
                    UserMessage = userMessage,
                    AiReply = aiReply,
                    CreatedAt = DateTime.Now
                };

                _context.ChatHistories.Add(history);
                await _context.SaveChangesAsync();
            }
            catch
            {
                // Không làm gián đoạn chat nếu lỗi lưu lịch sử
            }
        }

        private bool ContainsAny(string text, params string[] keywords)
        {
            return keywords.Any(k => text.Contains(k));
        }

        private class PriceFilter
        {
            public decimal? MinPrice { get; set; }
            public decimal? MaxPrice { get; set; }
        }

        private PriceFilter ExtractPriceFilter(string text)
        {
            text = text.Replace(",", ".").Replace("trieu", "tr").Replace("triệu", "tr");

            var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var numbers = new List<(decimal Value, int Index)>();

            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];

                if (decimal.TryParse(word, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal number))
                {
                    numbers.Add((NormalizePrice(number, word, i, words, text), i));
                }
            }

            if (!numbers.Any())
            {
                return new PriceFilter();
            }

            if (numbers.Count >= 2 && ContainsAny(text, "tu", "den", "toi", "-"))
            {
                return new PriceFilter
                {
                    MinPrice = numbers.Min(n => n.Value),
                    MaxPrice = numbers.Max(n => n.Value)
                };
            }

            var price = numbers.First().Value;

            if (ContainsAny(text, "tren", "hon", "lon hon", "cao hon", "tu "))
            {
                return new PriceFilter { MinPrice = price };
            }

            if (ContainsAny(text, "duoi", "nho hon", "it hon", "toi da", "khong qua", "tam", "khoang"))
            {
                return new PriceFilter { MaxPrice = price };
            }

            return new PriceFilter { MaxPrice = price };
        }

        private decimal NormalizePrice(decimal number, string word, int index, string[] words, string text)
        {
            bool hasMillionKeyword =
                (index + 1 < words.Length && words[index + 1].Contains("tr")) ||
                text.Contains(word + "tr");

            if (hasMillionKeyword || number <= 100)
            {
                return number * 1000000;
            }

            return number;
        }

        private string RemoveDiacritics(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return "";
            }

            string normalizedString = text.Normalize(NormalizationForm.FormD);
            var stringBuilder = new StringBuilder();

            foreach (char c in normalizedString)
            {
                UnicodeCategory unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);

                if (unicodeCategory != UnicodeCategory.NonSpacingMark)
                {
                    stringBuilder.Append(c);
                }
            }

            return stringBuilder
                .ToString()
                .Normalize(NormalizationForm.FormC)
                .Replace("đ", "d")
                .Replace("Đ", "D");
        }
    }
}
