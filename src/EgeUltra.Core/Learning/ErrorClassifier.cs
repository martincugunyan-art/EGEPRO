using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Learning;

public sealed class ErrorClassifier
{
    public ErrorCategory Classify(LearningTask task, string answer, int seconds, int hintsUsed, int attemptNumber)
    {
        if (seconds < Math.Max(5, task.EstimatedSeconds * 0.08) && attemptNumber <= 1)
            return ErrorCategory.Carelessness;
        if (seconds > task.EstimatedSeconds * 2.5)
            return ErrorCategory.TimePressure;
        if (hintsUsed > 0 && attemptNumber == 1)
            return ErrorCategory.WrongMethod;
        if (task.SubjectId == SubjectId.Informatics && task.AnswerKind == AnswerKind.Code)
            return ErrorCategory.Programming;
        if (task.AnswerKind == AnswerKind.Number && LooksLikeArithmeticSlip(answer, task.CorrectAnswer))
            return ErrorCategory.Calculation;
        if (attemptNumber > 1)
            return ErrorCategory.TheoryGap;
        if (string.IsNullOrWhiteSpace(answer))
            return ErrorCategory.MisreadCondition;
        return ErrorCategory.Unclassified;
    }

    public string Describe(ErrorCategory category) => category switch
    {
        ErrorCategory.TheoryGap => "Похоже, не хватает теоретической базы. Вернёмся к prerequisite-темам и проверим гипотезу дополнительным заданием.",
        ErrorCategory.MisreadCondition => "Проверь, что именно требуется найти и какие данные даны. Перечитай условие и подчеркни ключевые слова.",
        ErrorCategory.WrongMethod => "Ответ не совпал, вероятно выбран другой метод. Сравни шаги с разбором и выбери метод до вычислений.",
        ErrorCategory.Calculation => "Метод может быть верным, но есть вычислительная ошибка. Выполни арифметику отдельно и проверь обратным действием.",
        ErrorCategory.Logic => "Проверь цепочку рассуждений: каждое следующее утверждение должно следовать из предыдущего.",
        ErrorCategory.Programming => "Проверь типы данных, границы циклов, входные данные и текст ошибки в консоли.",
        ErrorCategory.Carelessness => "Ответ дан очень быстро. Проверь знак, единицы измерения и копирование условия.",
        ErrorCategory.Formatting => "Проверь требуемый формат ответа и оформление развёрнутого решения.",
        ErrorCategory.TimePressure => "Решение заняло много времени. Разобьём задачу на шаги и потренируем метод на более простом примере.",
        _ => "Причина пока не определена. Дополнительное задание поможет не делать вывод по одной ошибке."
    };

    private static bool LooksLikeArithmeticSlip(string answer, string correct)
    {
        var digits = new string(answer.Where(char.IsDigit).ToArray());
        var correctDigits = new string(correct.Where(char.IsDigit).ToArray());
        return digits.Length > 0 && digits.Length == correctDigits.Length && digits != correctDigits;
    }
}
