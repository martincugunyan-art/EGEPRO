using System.Globalization;
using System.Text.RegularExpressions;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Services;

public sealed partial class AnswerGrader : IAnswerGrader
{
    public GradeResult Grade(LearningTask task, string? answer)
    {
        if (task.RequiresHumanReview)
            return GradeResult.PendingReview("Этот ответ нужно проверить по критериям. Автопроверка не выставляет экспертную оценку.");

        var normalized = Normalize(answer);
        if (normalized.Length == 0)
            return new GradeResult(false, normalized, "Ответ пустой. Попробуй ещё раз — ошибка не уменьшает твой прогресс.");

        var accepted = new[] { task.CorrectAnswer }.Concat(task.AcceptedAnswers).Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
        var isCorrect = task.AnswerKind switch
        {
            AnswerKind.Number => accepted.Any(candidate => NumericEquals(normalized, candidate)),
            AnswerKind.MultipleChoice => MultipleChoiceEquals(normalized, accepted),
            AnswerKind.Choice => ChoiceEquals(task, normalized, accepted),
            _ => accepted.Any(candidate => string.Equals(normalized, Normalize(candidate), StringComparison.OrdinalIgnoreCase))
        };

        return new GradeResult(
            isCorrect,
            normalized,
            isCorrect ? "Верно. Сверь решение с разбором, чтобы закрепить не только ответ, но и метод." : "Пока неверно. Прочитай подсказку и проверь условие, метод и вычисления по шагам.");
    }

    private static bool ChoiceEquals(LearningTask task, string normalized, IEnumerable<string> accepted)
    {
        if (accepted.Any(candidate => string.Equals(normalized, Normalize(candidate), StringComparison.OrdinalIgnoreCase)))
            return true;
        if (int.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) &&
            index >= 1 && index <= task.Choices.Count)
            return accepted.Any(candidate => string.Equals(Normalize(task.Choices[index - 1]), Normalize(candidate), StringComparison.OrdinalIgnoreCase));
        return false;
    }

    private static bool MultipleChoiceEquals(string normalized, IEnumerable<string> accepted)
    {
        var actual = normalized.Split(new[] { ',', ';', ' ', '|' }, StringSplitOptions.RemoveEmptyEntries).OrderBy(value => value).ToArray();
        return accepted.Any(candidate =>
        {
            var expected = Normalize(candidate).Split(new[] { ',', ';', ' ', '|' }, StringSplitOptions.RemoveEmptyEntries).OrderBy(value => value).ToArray();
            return actual.SequenceEqual(expected, StringComparer.OrdinalIgnoreCase);
        });
    }

    private static bool NumericEquals(string answer, string candidate)
    {
        if (!TryNumber(answer, out var actual) || !TryNumber(candidate, out var expected))
            return string.Equals(answer, Normalize(candidate), StringComparison.OrdinalIgnoreCase);
        var tolerance = Math.Max(1e-7, Math.Abs(expected) * 1e-7);
        return Math.Abs(actual - expected) <= tolerance;
    }

    private static bool TryNumber(string value, out double result) =>
        double.TryParse(value.Replace(' ', '\u00a0').Replace("\u00a0", string.Empty).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out result) &&
        double.IsFinite(result);

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;
        var normalized = WhitespaceRegex().Replace(value.Trim(), " ");
        return normalized.Replace('ё', 'е').Replace('Ё', 'Е');
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();
}
