// Services/ParkingService.cs
using System;

namespace QuanLyBaiXe.Services
{
    public class ParkingService
    {
        public class KetQuaVaoRa
        {
            public string? BienSoVao { get; set; }
            public string? BienSoRa { get; set; }
            public bool? KhopBienSo { get; set; }
            public bool? KhopKhuonMat { get; set; }
            public double? DiemKhuonMat { get; set; }
            public string? ThongBao { get; set; }
        }

        private readonly double _nguongKhuonMat;
        public ParkingService(double nguongKhuonMat = 0.65)
        {
            _nguongKhuonMat = nguongKhuonMat;
        }

        public KetQuaVaoRa XuLy(
            AIService.KetQuaAI vao, AIService.KetQuaAI ra,
            FaceComparer faceComparer)
        {
            var kq = new KetQuaVaoRa
            {
                BienSoVao = vao.BienSo,
                BienSoRa = ra.BienSo
            };

            // 1. So sánh biển số
            if (!string.IsNullOrEmpty(vao.BienSo) && !string.IsNullOrEmpty(ra.BienSo))
                kq.KhopBienSo = ChuanHoa(vao.BienSo) == ChuanHoa(ra.BienSo);
            else
                kq.KhopBienSo = null;

            // 2. So sánh khuôn mặt
            if (vao.FaceFeature != null && ra.FaceFeature != null)
            {
                kq.DiemKhuonMat = faceComparer.SoSanh(vao.FaceFeature, ra.FaceFeature);
                kq.KhopKhuonMat = kq.DiemKhuonMat >= _nguongKhuonMat;
            }
            else
            {
                kq.KhopKhuonMat = null;
            }

            // 3. Kết luận
            if (kq.KhopBienSo == true && kq.KhopKhuonMat == true)
                kq.ThongBao = "✅ XÁC THỰC THÀNH CÔNG: biển số và khuôn mặt đều khớp";
            else if (kq.KhopBienSo == true && kq.KhopKhuonMat == false)
                kq.ThongBao = "⚠️ CẢNH BÁO: biển số khớp nhưng khuôn mặt KHÔNG khớp";
            else if (kq.KhopBienSo == false && kq.KhopKhuonMat == true)
                kq.ThongBao = "⚠️ CẢNH BÁO: khuôn mặt khớp nhưng biển số KHÁC";
            else if (kq.KhopBienSo == false && kq.KhopKhuonMat == false)
                kq.ThongBao = "❌ TỪ CHỐI: cả biển số và khuôn mặt đều không khớp";
            else
                kq.ThongBao = "ℹ️ Thiếu dữ liệu để đối chiếu đầy đủ";

            return kq;
        }

        private string ChuanHoa(string bienSo)
        {
            return new string(bienSo
                .Where(c => char.IsLetterOrDigit(c))
                .ToArray()).ToUpper();
        }
    }
}