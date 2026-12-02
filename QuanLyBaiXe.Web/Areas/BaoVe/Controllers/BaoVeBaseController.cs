using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace QuanLyBaiXe.Web.Areas.BaoVe.Controllers
{
    public abstract class BaoVeBaseController : Controller
    {
        protected int CurrentUserId
        {
            get
            {
                var val = User.FindFirstValue(ClaimTypes.NameIdentifier);
                return int.TryParse(val, out int id) ? id : 0;
            }
        }
    }
}
