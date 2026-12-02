using System.Text.RegularExpressions;

namespace QuanLyBaiXe.Web.Services;

public class MockAIService : IAIService
{
    public Task<AIRecognitionResult> RecognizeVehicleAsync(string imageUrl, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string fileName = Path.GetFileNameWithoutExtension(imageUrl);
        var match = Regex.Match(fileName, @"\d{2}[A-Z]\d{4,6}", RegexOptions.IgnoreCase);
        return Task.FromResult(new AIRecognitionResult(
            match.Success ? match.Value.ToUpperInvariant() : "29A12345",
            match.Success ? 0.96 : 0.92, null, null));
    }
}
