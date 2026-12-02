// Services/FaceComparer.cs
using OpenCvSharp;
using OpenCvSharp.Dnn;
using System;

namespace QuanLyBaiXe.Services
{
    public class FaceComparer
    {
        private readonly FaceDetectorYN _detector;
        private readonly Net _recognizerNet;

        // 5 điểm mốc khuôn mặt chuẩn cho mô hình SFace (kích thước 112x112)
        private static readonly Point2f[] StandardLandmarks = new[]
        {
            new Point2f(38.2946f, 51.6963f), // Mắt phải
            new Point2f(73.5318f, 51.5014f), // Mắt trái
            new Point2f(56.0252f, 71.7366f), // Chóp mũi
            new Point2f(41.5493f, 92.3655f), // Khóe miệng phải
            new Point2f(70.7299f, 92.2041f)  // Khóe miệng trái
        };

        public FaceComparer(string yunetPath, string sfacePath)
        {
            _detector = FaceDetectorYN.Create(yunetPath, "", new Size(320, 320));
            _recognizerNet = CvDnn.ReadNetFromOnnx(sfacePath);
        }

        /// <summary>Trả về (có mặt không, embedding, ảnh crop base64)</summary>
        public (bool CoMat, Mat? Feature, string? AnhCropBase64) TrichXuatDacTrung(string imagePath)
{
            using var image = Cv2.ImRead(imagePath);
            if (image.Empty()) return (false, null, null);

            // 1. Resize ảnh về đúng kích thước 640x640 đã khai báo ở Create()
            const int detSize = 640;
            using var resized = new Mat();
            Cv2.Resize(image, resized, new Size(detSize, detSize));

            using var faces = new Mat();
            _detector.Detect(resized, faces);

            if (faces.Rows == 0) return (false, null, null);

            // Quy đổi tỷ lệ tọa độ từ ảnh 640x640 về kích thước ảnh gốc
            float scaleX = (float)image.Width / detSize;
            float scaleY = (float)image.Height / detSize;
            for (int i = 0; i < 14; i += 2)
            {
                faces.Set(0, i, faces.At<float>(0, i) * scaleX);
                faces.Set(0, i + 1, faces.At<float>(0, i + 1) * scaleY);
            }

            // 2. Căn chỉnh khuôn mặt trên ảnh gốc nét nhất
            using var aligned = AlignCrop(image, faces);


            // 3. Trích xuất vector đặc trưng 128 chiều bằng SFace ONNX
            using var blob = CvDnn.BlobFromImage(
                aligned, 1.0, new Size(112, 112),
                new Scalar(0, 0, 0), swapRB: false, crop: false);

            _recognizerNet.SetInput(blob);
            using var rawFeature = _recognizerNet.Forward();
            
            // Lưu bản sao và chuẩn hóa L2 để tính Cosine chính xác
            var feature = new Mat();
            Cv2.Normalize(rawFeature.Clone(), feature);

            // 4. Cắt ảnh mặt để hiển thị
            var faceRect = new Rect(
                (int)faces.At<float>(0, 0), (int)faces.At<float>(0, 1),
                (int)faces.At<float>(0, 2), (int)faces.At<float>(0, 3));
            
            faceRect = MoRong(faceRect, image.Width, image.Height);
            using var crop = new Mat(image, faceRect);
            Cv2.ImEncode(".jpg", crop, out byte[] buf);
            string base64 = "data:image/jpeg;base64," + Convert.ToBase64String(buf);

            return (true, feature, base64);
        }

        public double SoSanh(Mat f1, Mat f2)
        {
            // Vì f1 và f2 đã được chuẩn hóa L2, tích vô hướng (Dot) chính là Cosine Similarity (từ -1 đến 1)
            // Càng gần 1.0 nghĩa là càng giống nhau (thường ngưỡng > 0.363 là cùng một người)
            double cosineSimilarity = f1.Dot(f2);
            return cosineSimilarity;
        }

        /// <summary>Hàm thay thế FaceRecognizerSF.AlignCrop</summary>
        private Mat AlignCrop(Mat image, Mat faces)
        {
            // YuNet trả về 5 điểm landmarks từ cột 4 đến cột 13 ở hàng 0
            var srcPoints = new[]
            {
                new Point2f(faces.At<float>(0, 4), faces.At<float>(0, 5)),   // Mắt phải
                new Point2f(faces.At<float>(0, 6), faces.At<float>(0, 7)),   // Mắt trái
                new Point2f(faces.At<float>(0, 8), faces.At<float>(0, 9)),   // Mũi
                new Point2f(faces.At<float>(0, 10), faces.At<float>(0, 11)), // Miệng phải
                new Point2f(faces.At<float>(0, 12), faces.At<float>(0, 13))  // Miệng trái
            };

            using var srcMat = InputArray.Create(srcPoints);
            using var dstMat = InputArray.Create(StandardLandmarks);

            // Tính ma trận biến đổi Affine để xoay thẳng khuôn mặt về chuẩn 112x112
            using var transformMatrix = Cv2.EstimateAffinePartial2D(srcMat, dstMat);
            var alignedFace = new Mat();
            Cv2.WarpAffine(image, alignedFace, transformMatrix, new Size(112, 112));

            return alignedFace;
        }

        private Rect MoRong(Rect r, int w, int h, double ratio = 0.2)
        {
            int dw = (int)(r.Width * ratio);
            int dh = (int)(r.Height * ratio);
            int x = Math.Max(0, r.X - dw);
            int y = Math.Max(0, r.Y - dh);
            int width = Math.Min(w - x, r.Width + 2 * dw);
            int height = Math.Min(h - y, r.Height + 2 * dh);
            return new Rect(x, y, width, height);
        }
    }
}
