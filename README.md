# Royal Timepieces

Website bán đồng hồ được xây dựng bằng ASP.NET Core MVC, C#, Entity Framework Core, SQL Server, Razor View, HTML, CSS, JavaScript và Bootstrap.

## Cách chạy project

1. Clone project về máy.
2. Copy file `appsettings.example.json` thành `appsettings.json`.
3. Điền lại chuỗi kết nối SQL Server, Gemini API key và cấu hình email trong `appsettings.json`.
4. Chạy migration hoặc cập nhật database nếu cần:

```bash
dotnet ef database update
```

5. Chạy project:

```bash
dotnet run
```

## Lưu ý

File `appsettings.json` không được đưa lên GitHub vì có thể chứa API key, mật khẩu email và cấu hình riêng của máy.
