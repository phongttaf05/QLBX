using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace QuanLyBaiXe.Web.Areas.CuDan.Controllers
{
    public abstract class CuDanBaseController : Controller
    {
        protected int CurrentUserId
        {
            get
            {
                var val = User.FindFirstValue(ClaimTypes.NameIdentifier);
                return int.TryParse(val, out int id) ? id : 0;
            }
        }

        protected int CurrentCuDanId
        {
            get
            {
                var val = User.FindFirstValue("MaCuDan");
                return int.TryParse(val, out int id) ? id : 0;
            }
        }
    }
}
