using Microsoft.EntityFrameworkCore;
using ShopDongHo_Project.Models;

var builder = WebApplication.CreateBuilder(args);

// 1. Đăng ký Database Context
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// 2. Đăng ký MVC
builder.Services.AddControllersWithViews();

// 3. Đăng ký HttpClient để gọi Gemini API
builder.Services.AddHttpClient();

// 4. Cho phép truy cập HttpContext trong View/Layout
builder.Services.AddHttpContextAccessor();

// 5. Đăng ký Session
builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Name = ".RoyalTimepieces.Session";
});

var app = builder.Build();

// 6. Cấu hình HTTP request pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Session phải nằm trước Authorization
app.UseSession();

app.UseAuthentication();
app.UseAuthorization();

// 7. Route mặc định
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();