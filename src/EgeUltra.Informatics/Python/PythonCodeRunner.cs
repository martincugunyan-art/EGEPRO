using System.Diagnostics;
using System.Text;

namespace EgeUltra.Informatics.Python;

public sealed record PythonRunOptions(
    string? ExecutablePath = null,
    int TimeoutSeconds = 5,
    int MaxOutputCharacters = 20_000,
    bool AllowFileSystem = false,
    bool AllowNetwork = false,
    long MemoryLimitBytes = 256L * 1024 * 1024);

public sealed record PythonRunResult(
    bool Success,
    bool TimedOut,
    bool RejectedByPolicy,
    int? ExitCode,
    string Output,
    string Error,
    TimeSpan Duration,
    IReadOnlyList<string> SafetyFindings,
    string PolicyDescription);

public sealed class PythonCodeRunner
{
    private readonly PythonSafetyAnalyzer _safety;

    public PythonCodeRunner(PythonSafetyAnalyzer? safety = null) => _safety = safety ?? new PythonSafetyAnalyzer();

    public async Task<PythonRunResult> RunAsync(string code, PythonRunOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new PythonRunOptions();
        if (options.TimeoutSeconds is < 1 or > 30) throw new ArgumentOutOfRangeException(nameof(options), "Timeout must be 1–30 seconds.");
        if (options.MaxOutputCharacters is < 100 or > 200_000) throw new ArgumentOutOfRangeException(nameof(options), "Output limit is invalid.");
        var started = Stopwatch.StartNew();
        var report = _safety.Analyze(code, options.AllowFileSystem, options.AllowNetwork);
        if (!report.IsAllowed)
            return new PythonRunResult(false, false, true, null, string.Empty, "Запуск отклонён политикой безопасности.", started.Elapsed, report.Findings, report.PolicyDescription);

        var executable = ResolveExecutable(options.ExecutablePath);
        var directory = Path.Combine(Path.GetTempPath(), "EGE80Plus-Python-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var script = Path.Combine(directory, "program.py");
        await File.WriteAllTextAsync(script, code, new UTF8Encoding(false), cancellationToken);
        using var process = new Process();
        process.StartInfo = CreateStartInfo(executable, script, directory);
        using var job = new ProcessResourceLimiter(options.MemoryLimitBytes, TimeSpan.FromSeconds(options.TimeoutSeconds));
        try
        {
            if (!process.Start()) throw new InvalidOperationException("Python process could not be started.");
            try { job.Attach(process); } catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception) {
                // The process still has timeout/output controls if the OS job API is unavailable.
            }
            var outputTask = ReadLimitedAsync(process.StandardOutput, options.MaxOutputCharacters, cancellationToken);
            var errorTask = ReadLimitedAsync(process.StandardError, options.MaxOutputCharacters, cancellationToken);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
            var timedOut = false;
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                timedOut = true;
                TryKill(process);
            }
            cancellationToken.ThrowIfCancellationRequested();
            var output = await outputTask;
            var error = await errorTask;
            if (timedOut) TryKill(process);
            return new PythonRunResult(!timedOut && process.ExitCode == 0, timedOut, false,
                process.HasExited ? process.ExitCode : null, output.Text, error.Text + (timedOut ? $"\nПревышен таймаут {options.TimeoutSeconds} c." : string.Empty),
                started.Elapsed, report.Findings, report.PolicyDescription);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            TryKill(process);
            return new PythonRunResult(false, false, false, null, string.Empty,
                $"Не удалось запустить Python: {exception.Message}. Проверь путь к интерпретатору в настройках.", started.Elapsed,
                report.Findings, report.PolicyDescription);
        }
        finally
        {
            TryKill(process);
            try { Directory.Delete(directory, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    public static string ResolveExecutable(string? configuredPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath)) return configuredPath;
        if (OperatingSystem.IsWindows()) return "py";
        return File.Exists("/usr/bin/python3") ? "/usr/bin/python3" : "python3";
    }

    private static ProcessStartInfo CreateStartInfo(string executable, string script, string directory)
    {
        var start = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = directory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true
        };
        if (OperatingSystem.IsWindows() && string.Equals(Path.GetFileNameWithoutExtension(executable), "py", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add("-3");
        start.ArgumentList.Add("-I");
        start.ArgumentList.Add("-S");
        start.ArgumentList.Add(script);
        foreach (var key in start.Environment.Keys.Cast<string>().Where(key => key.StartsWith("PYTHON", StringComparison.OrdinalIgnoreCase)).ToArray())
            start.Environment.Remove(key);
        start.Environment["PYTHONIOENCODING"] = "utf-8";
        start.Environment["HOME"] = directory;
        start.Environment["TEMP"] = directory;
        start.Environment["TMP"] = directory;
        return start;
    }

    private static async Task<LimitedText> ReadLimitedAsync(StreamReader reader, int limit, CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        var buffer = new char[2048];
        var truncated = false;
        while (true)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
            if (read == 0) break;
            if (builder.Length < limit)
            {
                var take = Math.Min(read, limit - builder.Length);
                builder.Append(buffer, 0, take);
                if (take < read) truncated = true;
            }
            else truncated = true;
        }
        if (truncated) builder.Append("\n[Вывод обрезан по лимиту]");
        return new LimitedText(builder.ToString());
    }

    private static void TryKill(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } catch (NotSupportedException) { }
    }

    private sealed record LimitedText(string Text);
}
