using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace QuanLyBaiXe.Web.Services;

public class HttpAIService(
    IHttpClientFactory httpClientFactory,
    GatePhotoStore photoStore,
    ILogger<HttpAIService> logger) : IAIService
{
    private sealed record PythonPlateResponse(
        [property: JsonPropertyName("detected")] bool Detected,
        [property: JsonPropertyName("plate_text")] string? PlateText,
        [property: JsonPropertyName("confidence")] double Confidence,
        [property: JsonPropertyName("cropped_image_reference")] string? CroppedImageReference,
        [property: JsonPropertyName("error_code")] string? ErrorCode);

    public async Task<AIRecognitionResult> RecognizeVehicleAsync(string imageUrl, CancellationToken cancellationToken)
    {
        if (photoStore.FindByUrl(imageUrl) is not { } image)
            return new(null, 0, null, "Không tìm thấy ảnh gốc để nhận dạng.");

        using var client = httpClientFactory.CreateClient("PythonAIService");
        try
        {
            using var form = new MultipartFormDataContent();
            var imageContent = new StreamContent(File.OpenRead(image.Path));
            imageContent.Headers.ContentType = new MediaTypeHeaderValue(image.ContentType);
            form.Add(imageContent, "image", Path.GetFileName(image.Path));
            form.Add(new StringContent(Guid.NewGuid().ToString("N")), "request_id");

            using var response = await client.PostAsync("/api/ai/license-plate", form, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Python AI trả về mã HTTP {StatusCode}.", response.StatusCode);
                return new(null, 0, null, "Dịch vụ nhận dạng đang gặp lỗi. Bạn có thể nhập biển số.");
            }

            var result = await response.Content.ReadFromJsonAsync<PythonPlateResponse>(cancellationToken);
            if (result == null)
                return new(null, 0, null, "Dịch vụ nhận dạng chưa trả về kết quả.");

            string? cropUrl = await SaveCropAsync(client, result.CroppedImageReference, cancellationToken);
            string? error = result.Detected ? null : result.ErrorCode switch
            {
                "INVALID_IMAGE" => "Không đọc được ảnh. Hãy chọn ảnh khác.",
                "OCR_LOW_CONFIDENCE" => "Biển số chưa đọc đủ rõ. Hãy kiểm tra và nhập lại.",
                _ => "Không đọc được biển số. Hãy chọn ảnh khác hoặc nhập biển số."
            };
            return new(result.PlateText, result.Confidence, cropUrl, error);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(null, 0, null, "Dịch vụ nhận dạng phản hồi quá chậm. Bạn có thể nhập biển số.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException)
        {
            logger.LogWarning(ex, "Không nhận được kết quả nhận dạng ảnh.");
            return new(null, 0, null, "Chưa nhận được kết quả nhận dạng. Bạn có thể nhập biển số.");
        }
    }

    private async Task<string?> SaveCropAsync(HttpClient client, string? reference, CancellationToken cancellationToken)
    {
        // Chỉ tải ảnh cắt do API Python trả về từ thư mục crops của dịch vụ đã cấu hình.
        if (reference == null || !Regex.IsMatch(reference, @"\A/static/crops/crop_[0-9a-f]+\.jpg\z"))
            return null;

        using var timeLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeLimit.CancelAfter(client.Timeout);
        try
        {
            using var response = await client.GetAsync(reference, HttpCompletionOption.ResponseHeadersRead, timeLimit.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Không tải được ảnh cắt biển số. HTTP {StatusCode}.", response.StatusCode);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeLimit.Token);
            return await photoStore.SaveAsync(stream, timeLimit.Token);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or IOException)
        {
            logger.LogWarning(ex, "Không lưu được ảnh cắt biển số.");
            return null;
        }
    }
}
