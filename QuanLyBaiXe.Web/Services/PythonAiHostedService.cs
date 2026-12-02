using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace QuanLyBaiXe.Web.Services;

public sealed class PythonAiHostedService(
    IHttpClientFactory httpClientFactory,
    IWebHostEnvironment environment,
    IConfiguration configuration,
    ILogger<PythonAiHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var client = httpClientFactory.CreateClient("PythonAIService");
        try
        {
            bool usingExternalService = false;
            while (!stoppingToken.IsCancellationRequested)
            {
                if (await IsReadyAsync(client, stoppingToken))
                {
                    if (!usingExternalService)
                        logger.LogInformation("Đang dùng dịch vụ Python AI có sẵn tại {Url}.", client.BaseAddress);
                    usingExternalService = true;
                }
                else
                {
                    usingExternalService = false;
                    string projectDirectory = Path.GetFullPath(
                        configuration["AIService:ProjectDirectory"] ?? "../PythonAI", environment.ContentRootPath);
                    if (!File.Exists(Path.Combine(projectDirectory, "app", "main.py")))
                    {
                        logger.LogWarning("Không tìm thấy PythonAI tại {Directory}. Kiểm tra AIService:ProjectDirectory.", projectDirectory);
                        return;
                    }
                    try
                    {
                        await RunPythonAsync(client, projectDirectory, stoppingToken);
                    }
                    catch (Exception ex) when (ex is Win32Exception or IOException or ArgumentException or InvalidOperationException)
                    {
                        logger.LogWarning(ex, "Không khởi động được Python AI. Sẽ thử lại sau 5 giây.");
                    }
                }
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RunPythonAsync(HttpClient client, string projectDirectory, CancellationToken stoppingToken)
    {
        string python = FindInterpreter(projectDirectory);
        Uri endpoint = client.BaseAddress!;
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(python)
            {
                WorkingDirectory = projectDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };
        foreach (string argument in new[] { "-u", "-m", "uvicorn", "app.main:app", "--host", endpoint.DnsSafeHost,
                     "--port", endpoint.Port.ToString(CultureInfo.InvariantCulture) })
            process.StartInfo.ArgumentList.Add(argument);

        process.OutputDataReceived += LogPythonOutput;
        process.ErrorDataReceived += LogPythonOutput;
        logger.LogInformation("Đang khởi động Python AI tại {Url} bằng {Python}.", endpoint, python);
        process.Start();
        try
        {
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            var startupTimer = Stopwatch.StartNew();
            bool ready = false;
            while (!process.HasExited && startupTimer.Elapsed < TimeSpan.FromSeconds(60))
            {
                if (await IsReadyAsync(client, stoppingToken))
                {
                    ready = true;
                    logger.LogInformation("Python AI sẵn sàng tại {Url}.", endpoint);
                    break;
                }

                await Task.Delay(500, stoppingToken);
            }

            if (!ready && !process.HasExited)
            {
                logger.LogWarning("Python AI chưa sẵn sàng sau 60 giây. Sẽ khởi động lại.");
                return;
            }

            await process.WaitForExitAsync(stoppingToken);
            logger.LogWarning("Python AI đã dừng với mã {Code}. Kiểm tra thư viện trong PythonAI/requirements.txt và nhật ký của Python.", process.ExitCode);
        }
        finally
        {
            if (!process.HasExited)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync();
                }
                catch (InvalidOperationException) when (process.HasExited)
                {
                    // Python đã tự thoát trong lúc web đang dừng.
                }
            }
        }
    }

    private void LogPythonOutput(object sender, DataReceivedEventArgs args)
    {
        if (!string.IsNullOrWhiteSpace(args.Data))
            logger.LogInformation("Python AI | {Line}", args.Data);
    }

    private string FindInterpreter(string directory)
    {
        string? configured = configuration["AIService:PythonExecutable"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured.Contains('/') || configured.Contains('\\')
                ? Path.GetFullPath(configured, directory)
                : configured;
        }

        string[] locations = OperatingSystem.IsWindows()
            ? [".venv/Scripts/python.exe", "venv/Scripts/python.exe", ".venv/bin/python.exe", "venv/bin/python.exe"]
            : [".venv/bin/python", "venv/bin/python"];
        return locations.Select(path => Path.Combine(directory, path)).FirstOrDefault(File.Exists)
            ?? (OperatingSystem.IsWindows() ? "python" : "python3");
    }

    private static async Task<bool> IsReadyAsync(HttpClient client, CancellationToken stoppingToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            using var response = await client.GetAsync("/api/ai/health", timeout.Token);
            if (!response.IsSuccessStatusCode)
                return false;

            using var json = await response.Content.ReadFromJsonAsync<JsonDocument>(timeout.Token);
            return json?.RootElement.ValueKind == JsonValueKind.Object &&
                json.RootElement.TryGetProperty("status", out var status) &&
                status.ValueKind == JsonValueKind.String && status.GetString() == "UP";
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            return false;
        }
    }
}
