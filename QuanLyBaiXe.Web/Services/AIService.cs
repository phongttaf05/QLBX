// Services/AIService.cs
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using OpenCvSharp.Dnn;
namespace QuanLyBaiXe.Services
{
    public class AIService
    {
        private readonly InferenceSession _plateSession;
        private readonly FaceComparer _faceComparer;
        private const int InputSize = 640;
        private const float ConfThreshold = 0.4f;

        public AIService(string plateOnnxPath, string yunetPath, string sfacePath)
        {
            _plateSession = new InferenceSession(plateOnnxPath);
            _faceComparer = new FaceComparer(yunetPath, sfacePath);
        }

        public class KetQuaAI
        {
            public string? BienSo { get; set; }
            public float DoTinCayBienSo { get; set; }
            public string? AnhBienSoBase64 { get; set; }
            public bool CoKhuonMat { get; set; }
            public string? AnhKhuonMatBase64 { get; set; }
            public Mat? FaceFeature { get; set; }
            public string? AnhGocBase64 { get; set; }
        }

        public KetQuaAI PhanTichAnh(string imagePath)
        {
            var kq = new KetQuaAI();

            // Đọc ảnh gốc để hiển thị
            using var goc = Cv2.ImRead(imagePath);
            Cv2.ImEncode(".jpg", goc, out byte[] bufGoc);
            kq.AnhGocBase64 = "data:image/jpeg;base64," + Convert.ToBase64String(bufGoc);

            // 1. Nhận diện biển số
            var plateResult = DetectPlate(goc);
            if (plateResult != null)
            {
                kq.BienSo = plateResult.Value.Text;
                kq.DoTinCayBienSo = plateResult.Value.Confidence;
                kq.AnhBienSoBase64 = plateResult.Value.CropBase64;
            }

            // 2. Nhận diện khuôn mặt
            var (coMat, feature, anhMat) = _faceComparer.TrichXuatDacTrung(imagePath);
            kq.CoKhuonMat = coMat;
            kq.FaceFeature = feature;
            kq.AnhKhuonMatBase64 = anhMat;

            return kq;
        }

        private (string Text, float Confidence, string CropBase64)? DetectPlate(Mat image)
        {
            using var resized = new Mat();
            Cv2.Resize(image, resized, new Size(InputSize, InputSize));
            using var blob = CvDnn.BlobFromImage(
            resized, 1.0 / 255, new Size(InputSize, InputSize),
            new Scalar(), swapRB: true, crop: false);

            var tensor = new DenseTensor<float>(new[] { 1, 3, InputSize, InputSize });
            CopyBlobToTensor(blob, tensor);

            var inputs = new[] { NamedOnnxValue.CreateFromTensor("images", tensor) };
            using var results = _plateSession.Run(inputs);

            var output = results.First().AsTensor<float>();
            var dims = output.Dimensions; // [1, N, 6] thường gặp

            int n = dims[1];
            int stride = dims[2];
            float bestConf = 0;
            Rect bestBox = default;

            for (int i = 0; i < n; i++)
            {
                float conf = output[0, i, 4];
                if (conf < ConfThreshold) continue;

                float cx = output[0, i, 0];
                float cy = output[0, i, 1];
                float w = output[0, i, 2];
                float h = output[0, i, 3];

                if (conf > bestConf)
                {
                    bestConf = conf;
                    float scaleX = (float)image.Width / InputSize;
                    float scaleY = (float)image.Height / InputSize;
                    bestBox = new Rect(
                        (int)((cx - w / 2) * scaleX),
                        (int)((cy - h / 2) * scaleY),
                        (int)(w * scaleX),
                        (int)(h * scaleY));
                }
            }

            if (bestConf == 0) return null;

            bestBox = ClampBox(bestBox, image.Width, image.Height);
            using var crop = new Mat(image, bestBox);
            Cv2.ImEncode(".jpg", crop, out byte[] buf);
            string base64 = "data:image/jpeg;base64," + Convert.ToBase64String(buf);

            // TODO: OCR thực tế từ crop. Ở đây demo trả về placeholder
            string text = "OCR_PLACEHOLDER";

            return (text, bestConf, base64);
        }

        private void CopyBlobToTensor(Mat blob, DenseTensor<float> tensor)
        {
            unsafe
            {
                float* ptr = (float*)blob.Data.ToPointer();
                int total = 1 * 3 * InputSize * InputSize;
                for (int i = 0; i < total; i++)
                    tensor.Buffer.Span[i] = ptr[i];
            }
        }

        private Rect ClampBox(Rect r, int w, int h)
        {
            int x = Math.Max(0, r.X);
            int y = Math.Max(0, r.Y);
            int rw = Math.Min(w - x, r.Width);
            int rh = Math.Min(h - y, r.Height);
            return new Rect(x, y, rw, rh);
        }
    }
}