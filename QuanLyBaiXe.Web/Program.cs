using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;
using QuanLyBaiXe.Services;
using QuanLyBaiXe.Web.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();

// Đăng ký các service AI
string modelDir = Path.Combine(builder.Environment.ContentRootPath, "Models");
builder.Services.AddSingleton<FaceComparer>(sp =>
    new FaceComparer(
        Path.Combine(modelDir, "yunet.onnx"),
        Path.Combine(modelDir, "sface.onnx")));

builder.Services.AddSingleton<AIService>(sp =>
    new AIService(
        Path.Combine(modelDir, "license_plate_yolov8.onnx"),
        Path.Combine(modelDir, "yunet.onnx"),
        Path.Combine(modelDir, "sface.onnx")));

builder.Services.AddSingleton<ParkingService>(sp => new ParkingService(0.65));
builder.Services.AddScoped<ICuDanPortalService, CuDanPortalService>();

// Cấu hình HttpClient gọi dịch vụ Python AI FastAPI
var aiBaseUrl = new Uri(builder.Configuration["AIService:BaseUrl"] ?? "http://127.0.0.1:8000");
if (aiBaseUrl.Scheme == Uri.UriSchemeHttp && aiBaseUrl.DnsSafeHost.Equals("localhost", StringComparison.OrdinalIgnoreCase))
    aiBaseUrl = new UriBuilder(aiBaseUrl) { Host = "127.0.0.1" }.Uri;
int aiTimeout = int.TryParse(builder.Configuration["AIService:TimeoutSeconds"], out int t) && t > 0 ? t : 45;

builder.Services.AddHttpClient("PythonAIService", client =>
{
    client.BaseAddress = aiBaseUrl;
    client.Timeout = TimeSpan.FromSeconds(aiTimeout);
});
builder.Services.AddMemoryCache();

// Đăng ký dịch vụ AI kết nối trực tiếp Python FastAPI
if (aiBaseUrl.IsLoopback && aiBaseUrl.Scheme == Uri.UriSchemeHttp &&
    builder.Configuration.GetValue("AIService:AutoStart", true))
{
    builder.Services.AddHostedService<PythonAiHostedService>();
}

builder.Services.AddScoped<IAIService, HttpAIService>();
builder.Services.AddSingleton<GatePhotoStore>();
builder.Services.AddSingleton<ParkingPlateIndex>();

// Đăng ký các dịch vụ phân hệ Bảo Vệ / Bãi đỗ xe
builder.Services.AddScoped<IPricingService, PricingService>();
builder.Services.AddScoped<IAlertService, AlertService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IParkingGateService, ParkingGateService>();

// 1. Cấu hình DbContext
builder.Services.AddDbContext<QuanLyBaiXeContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// 2. Cấu hình Cookie Authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

builder.Services.AddControllersWithViews();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Bắt buộc bật Authentication trước Authorization
app.UseAuthentication();
app.UseAuthorization();

// Map Route Areas trước Default Route
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.Run();
