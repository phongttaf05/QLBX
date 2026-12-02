using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLyBaiXe.Web.Models;

namespace QuanLyBaiXe.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class CauHinhVeThangController(QuanLyBaiXeContext context) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index() =>
        View(await context.LoaiXes.AsNoTracking().OrderBy(x => x.TenLoaiXe).ToListAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(int maLoaiXe, string? giaVeThang)
    {
        decimal? rate = null;
        if (!string.IsNullOrWhiteSpace(giaVeThang))
        {
            if (!decimal.TryParse(giaVeThang, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal amount) ||
                amount is < 0 or > 1000000000 || decimal.Round(amount, 2) != amount)
            {
                TempData["ErrorMessage"] = "Giá vé tháng phải từ 0 đến 1.000.000.000 đồng.";
                return RedirectToAction(nameof(Index));
            }
            rate = amount;
        }

        var type = await context.LoaiXes.FindAsync(maLoaiXe);
        if (type == null)
            return NotFound();

        type.GiaVeThang = rate;
        await context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã lưu cấu hình vé tháng cho {type.TenLoaiXe}.";
        return RedirectToAction(nameof(Index));
    }
}
