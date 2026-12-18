using System.Text.RegularExpressions;

namespace EgeUltra.Informatics.Python;

public sealed record PythonSafetyReport(bool IsAllowed, IReadOnlyList<string> Findings, string PolicyDescription);

public sealed partial class PythonSafetyAnalyzer
{
    public PythonSafetyReport Analyze(string? code, bool allowFileSystem = false, bool allowNetwork = false)
    {
        var findings = new List<string>();
        if (string.IsNullOrWhiteSpace(code)) findings.Add("Программа пустая.");
        if (code?.Length > 100_000) findings.Add("Слишком большой исходник: лимит 100 000 символов.");
        if (code is not null)
        {
            Check(code, @"\b(import\s+(os|subprocess|socket|requests|urllib|shutil|pathlib|importlib)|from\s+(os|subprocess|socket|requests|urllib|shutil|pathlib|importlib)\s+import)", "Импорт системных, сетевых или файловых модулей запрещён политикой.", findings);
            Check(code, @"\b(eval|exec|compile|__import__)\s*\(", "Динамическое выполнение кода запрещено.", findings);
            Check(code, @"\b(open|input)\s*\(", allowFileSystem ? string.Empty : "Чтение файлов и стандартного ввода по умолчанию запрещены; включи файловый режим явно для локальных упражнений.", findings);
            Check(code, @"\b(socket|requests|urllib|http\.client|ftplib)\b", allowNetwork ? string.Empty : "Сетевые операции по умолчанию запрещены.", findings);
            Check(code, @"\b(rm\s+-rf|del\s+/|format\s+[a-z]:|shutdown\s*\()", "Обнаружена потенциально разрушительная команда.", findings);
        }
        var description = allowFileSystem || allowNetwork
            ? "Ограниченный учебный запуск: отдельный процесс, таймаут и лимит вывода. Разрешённые операции всё равно требуют доверия к коду; это не полная песочница."
            : "Базовая политика: без файлов, сети и динамического выполнения; отдельный процесс, таймаут и лимит вывода. Фильтр не заменяет OS sandbox.";
        return new PythonSafetyReport(findings.Count == 0, findings, description);
    }

    private static void Check(string code, string pattern, string message, List<string> findings)
    {
        if (string.IsNullOrEmpty(message)) return;
        if (DangerousRegex(pattern).IsMatch(code)) findings.Add(message);
    }

    private static Regex DangerousRegex(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled, TimeSpan.FromSeconds(1));
}
