using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopDongHo_Project.Models;
using Microsoft.AspNetCore.Http;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ShopDongHo_Project.Controllers
{
    public class AccountController : Controller
    {
        private readonly AppDbContext _context;

        public AccountController(AppDbContext context)
        {
            _context = context;
        }

        // ==========================================
        // HÀM KIỂM TRA QUYỀN / BẢO MẬT
        // ==========================================

        private bool IsStrongPassword(string password, out string message)
        {
            message = "";

            if (string.IsNullOrWhiteSpace(password))
            {
                message = "Vui lòng nhập mật khẩu.";
                return false;
            }

            if (password.Length < 8)
            {
                message = "Mật khẩu phải có ít nhất 8 ký tự.";
                return false;
            }

            if (!Regex.IsMatch(password, "[A-Z]"))
            {
                message = "Mật khẩu phải có ít nhất 1 chữ hoa.";
                return false;
            }

            if (!Regex.IsMatch(password, "[a-z]"))
            {
                message = "Mật khẩu phải có ít nhất 1 chữ thường.";
                return false;
            }

            if (!Regex.IsMatch(password, "[0-9]"))
            {
                message = "Mật khẩu phải có ít nhất 1 chữ số.";
                return false;
            }

            if (!Regex.IsMatch(password, @"[\W_]"))
            {
                message = "Mật khẩu phải có ít nhất 1 ký tự đặc biệt, ví dụ: @, #, $, !.";
                return false;
            }

            return true;
        }

        private string HashPassword(string password)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(16);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                100000,
                HashAlgorithmName.SHA256,
                32
            );

            return "PBKDF2$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
        }

        private bool VerifyPassword(string inputPassword, string storedPassword)
        {
            if (string.IsNullOrWhiteSpace(inputPassword) || string.IsNullOrWhiteSpace(storedPassword))
            {
                return false;
            }

            // Hỗ trợ tài khoản cũ đang lưu mật khẩu dạng text thường
            if (!storedPassword.StartsWith("PBKDF2$"))
            {
                return inputPassword == storedPassword;
            }

            try
            {
                string[] parts = storedPassword.Split('$');

                if (parts.Length != 3)
                {
                    return false;
                }

                byte[] salt = Convert.FromBase64String(parts[1]);
                byte[] storedHash = Convert.FromBase64String(parts[2]);

                byte[] inputHash = Rfc2898DeriveBytes.Pbkdf2(
                    inputPassword,
                    salt,
                    100000,
                    HashAlgorithmName.SHA256,
                    32
                );

                return CryptographicOperations.FixedTimeEquals(inputHash, storedHash);
            }
            catch
            {
                return false;
            }
        }

        // ==========================================
        // 1. ĐĂNG KÝ TÀI KHOẢN
        // ==========================================

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(User user)
        {
            user.FullName = user.FullName?.Trim() ?? "";
            user.Email = user.Email?.Trim().ToLower() ?? "";
            user.Phone = user.Phone?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(user.FullName))
            {
                ViewBag.error = "Vui lòng nhập họ và tên.";
                return View(user);
            }

            if (string.IsNullOrWhiteSpace(user.Email))
            {
                ViewBag.error = "Vui lòng nhập email.";
                return View(user);
            }

            if (string.IsNullOrWhiteSpace(user.Phone))
            {
                ViewBag.error = "Vui lòng nhập số điện thoại.";
                return View(user);
            }

            if (!Regex.IsMatch(user.Email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                ViewBag.error = "Email không hợp lệ. Vui lòng nhập đúng định dạng email.";
                return View(user);
            }

            if (!Regex.IsMatch(user.Phone, @"^(0|\+84)[0-9]{9,10}$"))
            {
                ViewBag.error = "Số điện thoại không hợp lệ. Vui lòng nhập số điện thoại Việt Nam hợp lệ.";
                return View(user);
            }

            if (!IsStrongPassword(user.Password, out string passwordMessage))
            {
                ViewBag.error = passwordMessage;
                return View(user);
            }

            bool emailExists = await _context.Users
                .AnyAsync(u => u.Email.ToLower() == user.Email);

            if (emailExists)
            {
                ViewBag.error = "Email này đã tồn tại trong hệ thống. Vui lòng sử dụng email khác để đăng ký.";
                return View(user);
            }

            bool phoneExists = await _context.Users
                .AnyAsync(u => u.Phone == user.Phone);

            if (phoneExists)
            {
                ViewBag.error = "Số điện thoại này đã được sử dụng. Vui lòng nhập số điện thoại khác.";
                return View(user);
            }

            bool fullNameExists = await _context.Users
                .AnyAsync(u => u.FullName.ToLower() == user.FullName.ToLower());

            if (fullNameExists)
            {
                ViewBag.error = "Họ và tên này đã tồn tại trong hệ thống. Vui lòng nhập tên khác để dễ phân biệt tài khoản.";
                return View(user);
            }

            user.Password = HashPassword(user.Password);
            user.Role = "Customer";
            user.IsLocked = false;
            user.CreatedAt = DateTime.Now;

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Tạo tài khoản thành công! Vui lòng đăng nhập để tiếp tục.";
            return RedirectToAction("Login");
        }

        // ==========================================
        // 2. ĐĂNG NHẬP
        // ==========================================

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string email, string password)
        {
            email = email?.Trim().ToLower() ?? "";

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                ViewBag.error = "Vui lòng nhập đầy đủ email và mật khẩu.";
                return View();
            }

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Email.ToLower() == email);

            if (user == null || !VerifyPassword(password, user.Password))
            {
                ViewBag.error = "Email hoặc mật khẩu không đúng.";
                return View();
            }

            if (user.IsLocked)
            {
                ViewBag.error = "Tài khoản của bạn đã bị khóa. Vui lòng liên hệ quản trị viên.";
                return View();
            }

            // Nếu tài khoản cũ đang lưu mật khẩu text thường, đăng nhập đúng thì tự nâng cấp sang hash
            if (!user.Password.StartsWith("PBKDF2$"))
            {
                user.Password = HashPassword(password);
            }

            user.LastLogin = DateTime.Now;

            _context.Users.Update(user);
            await _context.SaveChangesAsync();

            HttpContext.Session.SetString("UserName", user.FullName);
            HttpContext.Session.SetString("UserEmail", user.Email);
            HttpContext.Session.SetString("UserRole", user.Role ?? "Customer");

            if (user.Role == "Admin")
            {
                return RedirectToAction("Index", "Admin");
            }

            return RedirectToAction("Index", "Home");
        }

        // ==========================================
        // 3. ĐĂNG XUẤT
        // ==========================================

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Index", "Home");
        }

        // ==========================================
        // 4. HỒ SƠ CÁ NHÂN
        // ==========================================

        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var email = HttpContext.Session.GetString("UserEmail");

            if (string.IsNullOrEmpty(email))
            {
                return RedirectToAction("Login");
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);

            if (user == null || user.IsLocked)
            {
                HttpContext.Session.Clear();
                return RedirectToAction("Login");
            }

            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(User model)
        {
            var email = HttpContext.Session.GetString("UserEmail");

            if (string.IsNullOrEmpty(email))
            {
                return RedirectToAction("Login");
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);

            if (user == null || user.IsLocked)
            {
                HttpContext.Session.Clear();
                return RedirectToAction("Login");
            }

            model.FullName = model.FullName?.Trim() ?? "";
            model.Phone = model.Phone?.Trim() ?? "";
            model.Address = model.Address?.Trim();

            if (string.IsNullOrWhiteSpace(model.FullName))
            {
                ViewBag.error = "Họ và tên không được để trống.";
                return View("Profile", user);
            }

            if (!string.IsNullOrWhiteSpace(model.Phone))
            {
                bool phoneExists = await _context.Users
                    .AnyAsync(u => u.Phone == model.Phone && u.Id != user.Id);

                if (phoneExists)
                {
                    ViewBag.error = "Số điện thoại này đã được tài khoản khác sử dụng.";
                    return View("Profile", user);
                }
            }

            user.FullName = model.FullName;
            user.Phone = model.Phone;
            user.Address = model.Address;

            _context.Users.Update(user);
            await _context.SaveChangesAsync();

            HttpContext.Session.SetString("UserName", user.FullName);
            TempData["SuccessMessage"] = "Cập nhật thông tin thành công.";

            return RedirectToAction("Profile");
        }

        // ==========================================
        // 5. ĐỔI MẬT KHẨU
        // ==========================================

        [HttpGet]
        public IActionResult ChangePassword()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserEmail")))
            {
                return RedirectToAction("Login");
            }

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
        {
            var email = HttpContext.Session.GetString("UserEmail");

            if (string.IsNullOrEmpty(email))
            {
                return RedirectToAction("Login");
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);

            if (user == null || user.IsLocked)
            {
                HttpContext.Session.Clear();
                return RedirectToAction("Login");
            }

            if (!VerifyPassword(currentPassword, user.Password))
            {
                ViewBag.error = "Mật khẩu hiện tại không đúng.";
                return View();
            }

            if (newPassword != confirmPassword)
            {
                ViewBag.error = "Mật khẩu mới không khớp.";
                return View();
            }

            if (!IsStrongPassword(newPassword, out string passwordMessage))
            {
                ViewBag.error = passwordMessage;
                return View();
            }

            if (VerifyPassword(newPassword, user.Password))
            {
                ViewBag.error = "Mật khẩu mới không được trùng với mật khẩu hiện tại.";
                return View();
            }

            user.Password = HashPassword(newPassword);

            _context.Users.Update(user);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đổi mật khẩu thành công. Vui lòng đăng nhập lại.";
            HttpContext.Session.Clear();

            return RedirectToAction("Login");
        }
    }
}
