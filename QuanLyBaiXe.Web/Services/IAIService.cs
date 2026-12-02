namespace QuanLyBaiXe.Web.Services;

public sealed record AIRecognitionResult(string? PlateNumber, double PlateConfidence, string? CropUrl, string? ErrorMessage);

public interface IAIService
{
    Task<AIRecognitionResult> RecognizeVehicleAsync(string imageUrl, CancellationToken cancellationToken);
}
