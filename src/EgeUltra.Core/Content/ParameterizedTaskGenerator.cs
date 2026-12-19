using System.Globalization;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Content;

/// <summary>
/// Creates a finite, deterministic set of authored practice variants. Generated IDs are
/// stable so progression anti-farming rules continue to apply to each variant.
/// </summary>
public sealed class ParameterizedTaskGenerator
{
    public const int VariantsPerLevel = 2;
    public static readonly string[] SupportedTopicIds =
    {
        "math-arithmetic", "math-percent", "math-equations",
        "rus-paronyms", "info-number", "info-loops"
    };

    private static readonly Difficulty[] Levels = Enum.GetValues<Difficulty>();

    public IReadOnlyList<LearningTask> Generate(LearningTopic topic, MaterialMetadata material)
    {
        ArgumentNullException.ThrowIfNull(topic);
        ArgumentNullException.ThrowIfNull(material);
        if (!Supports(topic.Id)) return Array.Empty<LearningTask>();
        var tasks = new List<LearningTask>(Levels.Length * VariantsPerLevel);
        for (var variant = 1; variant <= VariantsPerLevel; variant++)
        {
            foreach (var difficulty in Levels)
                tasks.Add(Create(topic, difficulty, variant, material));
        }
        return tasks;
    }

    public static bool Supports(string topicId) => SupportedTopicIds.Contains(topicId, StringComparer.Ordinal);

    private static LearningTask Create(LearningTopic topic, Difficulty difficulty, int variant, MaterialMetadata material)
    {
        var spec = topic.Id switch
        {
            "math-arithmetic" => Arithmetic(topic, difficulty, variant),
            "math-percent" => Percent(topic, difficulty, variant),
            "math-equations" => Equations(topic, difficulty, variant),
            "rus-paronyms" => RussianParonyms(topic, difficulty, variant),
            "info-number" => InformationNumber(topic, difficulty, variant),
            "info-loops" => InformationLoops(topic, difficulty, variant),
            _ => throw new NotSupportedException($"No parameterized template for {topic.Id}.")
        };
        return new LearningTask
        {
            Id = $"{topic.Id}-g{variant}-d{(int)difficulty}",
            TopicId = topic.Id,
            SubjectId = topic.SubjectId,
            Prompt = spec.Prompt,
            CorrectAnswer = spec.Answer,
            Difficulty = difficulty,
            Hint = spec.Hint,
            Explanation = spec.Explanation,
            AnswerKind = spec.Kind,
            AcceptedAnswers = spec.Accepted ?? Array.Empty<string>(),
            Choices = spec.Choices ?? Array.Empty<string>(),
            SolutionSteps = spec.Steps,
            XpReward = Xp(difficulty),
            EstimatedSeconds = Seconds(difficulty),
            ScoreWeight = Score(difficulty),
            IsMainProgram = BelongsToMainProgram(topic.Id, difficulty, spec.Steps),
            IsGenerated = true,
            MaterialOrigin = material.Origin,
            MaterialSource = material.Source,
            Metadata = material
        };
    }

    private static TaskSpec Arithmetic(LearningTopic topic, Difficulty difficulty, int variant)
    {
        var random = RandomFor(topic, difficulty, variant);
        var a = Next(random, 2, 9);
        var b = Next(random, 2, 6);
        var c = Next(random, 5, 9);
        var d = Next(random, 1, 4);
        var e = Next(random, 2, 8);
        var f = Next(random, 1, e - 1);
        return difficulty switch
        {
            Difficulty.Foundation => new TaskSpec(
                $"Вычисли: {a} + {b} · {c}.", N(a + b * c),
                "Сначала выполни умножение, затем сложение.",
                $"{b} · {c} = {b * c}; {a} + {b * c} = {a + b * c}.",
                new[] { $"Умножение: {b} · {c} = {b * c}.", $"Сложение: {a} + {b * c} = {a + b * c}." }),
            Difficulty.Basic => new TaskSpec(
                $"Вычисли: ({a} + {b}) · {c} − {d}.", N((a + b) * c - d),
                "Скобки меняют порядок: сначала сумма, потом умножение и вычитание.",
                $"({a} + {b}) · {c} − {d} = {a + b} · {c} − {d} = {(a + b) * c - d}.",
                new[] { $"Скобки: {a} + {b} = {a + b}.", $"Умножение: {a + b} · {c} = {(a + b) * c}.", $"Вычитание: {(a + b) * c} − {d} = {(a + b) * c - d}." }),
            Difficulty.Intermediate => new TaskSpec(
                $"Вычисли: {a} · {b} + {c} · {d} − {e}.", N(a * b + c * d - e),
                "Два произведения вычисляются независимо, затем выполняются сложение и вычитание.",
                $"{a} · {b} = {a * b}; {c} · {d} = {c * d}; итого {a * b + c * d - e}.",
                new[] { $"Первое произведение: {a * b}.", $"Второе произведение: {c * d}.", $"Соедини результаты и вычти {e}: {a * b + c * d - e}." }),
            Difficulty.Advanced => new TaskSpec(
                $"Вычисли: ({a} + {b}) · ({c} − {d}) + {e}.", N((a + b) * (c - d) + e),
                "Вычисли обе скобки до умножения; не раскрывай их произвольно.",
                $"({a} + {b}) · ({c} − {d}) + {e} = {a + b} · {c - d} + {e} = {(a + b) * (c - d) + e}.",
                new[] { $"Первая скобка: {a + b}.", $"Вторая скобка: {c - d}.", $"Умножь и прибавь {e}: {(a + b) * (c - d) + e}." }),
            Difficulty.Exam => new TaskSpec(
                $"Вычисли: {a} · ({b} + {c}) − {d} · ({e} − {f}).", N(a * (b + c) - d * (e - f)),
                "Разбери выражение на два произведения и только потом вычти второе из первого.",
                $"{a} · ({b} + {c}) = {a * (b + c)}; {d} · ({e} − {f}) = {d * (e - f)}; разность равна {a * (b + c) - d * (e - f)}.",
                new[] { $"Первая скобка: {b + c}, произведение: {a * (b + c)}.", $"Вторая скобка: {e - f}, произведение: {d * (e - f)}.", $"Проверь разность: {a * (b + c) - d * (e - f)}." }),
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };
    }

    private static TaskSpec Percent(LearningTopic topic, Difficulty difficulty, int variant)
    {
        var random = RandomFor(topic, difficulty, variant);
        var whole = Next(random, 2, 12) * 10000L;
        var percent = new[] { 10, 20, 25, 50 }[Next(random, 0, 3)];
        var rate = Next(random, 5, 30);
        var discount = Next(random, 5, 40);
        var part = whole * percent / 100;
        var increased = whole * (100 + rate) / 100;
        var final = whole * (100 + rate) * (100 - discount) / 10000;
        var change = Math.Round((final - (double)whole) / whole * 100, 2);
        return difficulty switch
        {
            Difficulty.Foundation => new TaskSpec(
                $"Найди {percent}% от {N(whole)}.", N(part),
                $"Переведи {percent}% в долю {percent}/100 и умножь на целое.",
                $"{N(whole)} · {percent}/100 = {N(part)}.",
                new[] { $"Целое — {N(whole)}.", $"Доля — {percent}/100.", $"Часть — {N(part)}." }),
            Difficulty.Basic => new TaskSpec(
                $"После повышения на {rate}% цена стала {N(increased)}. Найди первоначальную цену.", N(whole),
                "Новая цена составляет (100 + rate)% от старой; раздели на этот коэффициент.",
                $"Первоначальная цена: {N(increased)} / (1 + {rate}/100) = {N(whole)}.",
                new[] { $"Коэффициент роста: {100 + rate}/100.", $"Раздели новую цену на коэффициент.", $"Проверка: {N(whole)} · {100 + rate}/100 = {N(increased)}." }),
            Difficulty.Intermediate => new TaskSpec(
                $"Цена {N(whole)} сначала выросла на {rate}%, затем снизилась на {discount}%. Найди итоговую цену.", N(final),
                "Примени два коэффициента последовательно; второй процент считается от новой цены.",
                $"{N(whole)} · {100 + rate}/100 · {100 - discount}/100 = {N(final)}.",
                new[] { $"После роста: {N(increased)}.", $"Примени снижение {discount}% к новой цене.", $"Итог: {N(final)}." }),
            Difficulty.Advanced => new TaskSpec(
                $"Цена {N(whole)} выросла на {rate}%, затем снизилась на {discount}%. На сколько процентов изменилась итоговая цена относительно начальной? Ответ округли до сотых.", Format(change),
                "Сравни итог с исходным целым, а не складывай проценты механически.",
                $"Итоговая цена {N(final)}; изменение ((итог − начальная) / начальная) · 100 = {Format(change)}%.",
                new[] { $"Вычисли итог двух изменений: {N(final)}.", $"Найди разность с {N(whole)}.", $"Раздели разность на начальную цену и умножь на 100." }),
            Difficulty.Exam => new TaskSpec(
                $"После повышения на {rate}% и последующего снижения на {discount}% цена стала {N(final)}. Найди первоначальную цену.", N(whole),
                "Выполни обратные операции в обратном порядке: сначала отмени скидку, затем рост.",
                $"Начальная цена: {N(final)} / ({100 - discount}/100) / ({100 + rate}/100) = {N(whole)}.",
                new[] { $"Отмени снижение {discount}%.", $"Отмени рост {rate}%.", $"Проверь прямой расчёт: {N(final)}." }),
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };
    }

    private static TaskSpec Equations(LearningTopic topic, Difficulty difficulty, int variant)
    {
        var random = RandomFor(topic, difficulty, variant);
        var a = Next(random, 2, 5);
        var root = Next(random, -9, 9);
        var b = Next(random, 1, 12);
        var c = a * root + b;
        var firstRoot = Next(random, -9, -1);
        var secondRoot = Next(random, 1, 9);
        var leading = Next(random, 2, 4);
        var low = Math.Min(firstRoot, secondRoot);
        var high = Math.Max(firstRoot, secondRoot);
        var linearB = -(firstRoot + secondRoot);
        var linearC = firstRoot * secondRoot;
        var quadraticB = -leading * (firstRoot + secondRoot);
        var quadraticC = leading * firstRoot * secondRoot;
        return difficulty switch
        {
            Difficulty.Foundation => new TaskSpec(
                $"Реши уравнение: {a}x + {b} = {c}.", N(root),
                "Перенеси свободный член и раздели обе части на коэффициент при x.",
                $"{a}x = {c - b}; x = {root}. Проверка: {a} · {root} + {b} = {c}.",
                new[] { $"Вычти {b}: {a}x = {c - b}.", $"Раздели на {a}: x = {root}.", "Подставь корень в исходное уравнение." }),
            Difficulty.Basic => new TaskSpec(
                $"Реши уравнение: {a}(x + {b}) = {a * (root + b)}.", N(root),
                "Раздели обе части на ненулевой коэффициент или раскрой скобки.",
                $"x + {b} = {root + b}; x = {root}.",
                new[] { $"Раздели обе части на {a}.", $"Перенеси {b}.", $"Проверь подстановкой: x = {root}." }),
            Difficulty.Intermediate => new TaskSpec(
                $"Найди все корни: {Quadratic(1, linearB, linearC)}. Запиши через точку с запятой.", $"{low};{high}",
                "Разложи квадратный трёхчлен на множители или используй дискриминант.",
                $"Корни: {low} и {high}; (x − ({low}))(x − ({high})) = 0.",
                new[] { "Найди дискриминант или подходящую факторизацию.", $"Получи корни {low} и {high}.", "Проверь оба корня подстановкой." },
                AnswerKind.MultipleChoice, new[] { $"{high};{low}" }),
            Difficulty.Advanced => new TaskSpec(
                $"Найди больший корень уравнения: {Quadratic(leading, quadraticB, quadraticC)}.", N(high),
                "Сначала раздели на старший коэффициент, затем найди оба корня.",
                $"После деления на {leading} корни остаются {low} и {high}; больший — {high}.",
                new[] { $"Раздели все члены на {leading}.", $"Найди корни {low} и {high}.", $"Выбери больший: {high}." }),
            Difficulty.Exam => new TaskSpec(
                $"Найди сумму корней уравнения: {Quadratic(leading, quadraticB, quadraticC)}.", N(firstRoot + secondRoot),
                "Используй теорему Виета: сумма корней равна −b/a; проверь знак коэффициента.",
                $"По теореме Виета сумма равна −({quadraticB})/{leading} = {firstRoot + secondRoot}.",
                new[] { "Определи коэффициенты a и b.", "Примени формулу суммы корней −b/a.", $"Проверь по корням {low} и {high}." }),
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };
    }

    private static TaskSpec RussianParonyms(LearningTopic topic, Difficulty difficulty, int variant)
    {
        var cases = ParonymCases.Where(item => item.Level == difficulty).ToArray();
        if (cases.Length == 0) throw new InvalidOperationException($"No paronym case for {difficulty}.");
        var item = cases[(variant - 1) % cases.Length];
        var choices = (variant + (int)difficulty) % 2 == 0
            ? new[] { item.Other, item.Answer }
            : new[] { item.Answer, item.Other };
        return new TaskSpec(item.Prompt, item.Answer, item.Hint, item.Explanation,
            new[] { "Прочитай контекст и определи значение слова.", "Сравни оба паронима.", "Проверь выбранное слово в предложении." },
            AnswerKind.Choice, Choices: choices);
    }

    private static TaskSpec InformationNumber(LearningTopic topic, Difficulty difficulty, int variant)
    {
        var random = RandomFor(topic, difficulty, variant);
        var numberBase = difficulty switch
        {
            Difficulty.Foundation => 2,
            Difficulty.Basic => 3,
            Difficulty.Intermediate => 8,
            Difficulty.Advanced => 16,
            Difficulty.Exam => 2,
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };
        const string alphabet = "0123456789ABCDEF";
        var length = 2 + (int)difficulty;
        var characters = new char[length];
        for (var index = 0; index < length; index++)
        {
            var minimum = index == 0 ? 1 : 0;
            characters[index] = alphabet[Next(random, minimum, numberBase - 1)];
        }
        long value = 0;
        foreach (var character in characters) value = value * numberBase + alphabet.IndexOf(character);
        var increment = Next(random, 1, 20);
        var answer = difficulty == Difficulty.Exam ? value + increment : value;
        var digits = new string(characters);
        var prompt = difficulty == Difficulty.Exam
            ? $"Переведи {digits}₂ в десятичную систему, затем прибавь {increment}."
            : $"Переведи {digits}{Subscript(numberBase)} в десятичную систему.";
        var steps = characters.Select((character, index) => $"{character} · {numberBase}^{length - index - 1}")
            .Concat(new[] { $"Сумма разрядов: {value}.", difficulty == Difficulty.Exam ? $"Прибавь {increment}: {answer}." : $"Ответ: {value}." })
            .ToArray();
        return new TaskSpec(prompt, N(answer), "Раскрой запись по весам разрядов справа налево.",
            $"Позиционная запись даёт {value}; {(difficulty == Difficulty.Exam ? $"после прибавления {increment} ответ {answer}." : "это и есть десятичный ответ.")}", steps);
    }

    private static TaskSpec InformationLoops(LearningTopic topic, Difficulty difficulty, int variant)
    {
        var random = RandomFor(topic, difficulty, variant);
        var a = Next(random, 2, 4);
        var b = Next(random, 1, 5);
        var n = Next(random, 2, 4);
        var m = Next(random, 2, 3);
        var initial = Next(random, 1, 3);
        var iterations = Next(random, 2, 3);
        var examValue = initial;
        var trace = new List<string>();
        for (var index = 0; index < iterations; index++)
        {
            examValue = examValue * a + b;
            trace.Add($"Итерация {index + 1}: x = {examValue}.");
        }
        return difficulty switch
        {
            Difficulty.Foundation => new TaskSpec(
                $"Что выведет код?\nx = {initial}\nx = x + {b}\nprint(x)", N(initial + b),
                "Выполни присваивания сверху вниз; print показывает последнее значение x.",
                $"Сначала x = {initial}, затем x = {initial} + {b} = {initial + b}.",
                new[] { $"Первое значение: {initial}.", $"После второго присваивания: {initial + b}." }),
            Difficulty.Basic => new TaskSpec(
                $"Что выведет код?\nx = 0\nfor i in range({n}):\n    x += {a}\nprint(x)", N(n * a),
                $"Цикл range({n}) выполнится {n} раз; каждый раз x увеличивается на {a}.",
                $"x = 0 + {n} · {a} = {n * a}.",
                new[] { $"Число итераций: {n}.", $"Приращение за итерацию: {a}.", $"Итог: {n * a}." }),
            Difficulty.Intermediate => new TaskSpec(
                $"Что выведет код?\nx = 1\nfor i in range({n}):\n    x *= {a}\nprint(x)", N(Pow(a, n)),
                "Здесь не сложение, а умножение на каждом проходе; начальное значение x = 1.",
                $"x = {a}^{n} = {Pow(a, n)}.",
                new[] { $"Число умножений: {n}.", $"Основание: {a}.", $"Итог: {Pow(a, n)}." }),
            Difficulty.Advanced => new TaskSpec(
                $"Что выведет код?\nx = 0\nfor i in range({n}):\n    for j in range({m}):\n        x += 1\nprint(x)", N(n * m),
                "Внутренний цикл выполняется заново для каждой итерации внешнего.",
                $"Всего прибавлений: {n} · {m} = {n * m}.",
                new[] { $"Внешних итераций: {n}.", $"Внутренних итераций для каждой внешней: {m}.", $"Итог: {n * m}." }),
            Difficulty.Exam => new TaskSpec(
                $"Что выведет код?\ndef f(x):\n    return x * {a} + {b}\nx = {initial}\nfor i in range({iterations}):\n    x = f(x)\nprint(x)", N(examValue),
                "Подставляй предыдущее значение x в функцию на каждой итерации, а не исходное значение каждый раз.",
                $"Последовательность значений: {string.Join(" → ", trace)} Итог: {examValue}.",
                trace.ToArray()),
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };
    }

    private static readonly ParonymCase[] ParonymCases =
    {
        new(Difficulty.Foundation, "Выбери слово: «___ пальто на ребёнка».", "надеть", "одеть", "Пальто — предмет, который надевают.", "Правильно: надеть пальто; одеть ребёнка."),
        new(Difficulty.Foundation, "Выбери слово: «___ ребёнка в куртку».", "одеть", "надеть", "Здесь одевают человека, а не предмет.", "Правильно: одеть ребёнка; надеть куртку."),
        new(Difficulty.Basic, "Выбери слово: «___ метод решения».", "эффективный", "эффектный", "Нужно значение «дающий результат».", "Эффективный метод даёт результат; эффектный — производящий впечатление."),
        new(Difficulty.Basic, "Выбери слово: «___ удостоверение».", "командировочное", "командированное", "Удостоверение связано с командировкой.", "Нормативное сочетание: командировочное удостоверение."),
        new(Difficulty.Intermediate, "Выбери слово: «___ отчёт руководителю».", "представить", "предоставить", "Отчёт представляют, а возможности или ресурсы предоставляют.", "Правильно: представить отчёт; предоставить возможность."),
        new(Difficulty.Intermediate, "Выбери слово: «___ письма» (отправитель).", "адресант", "адресат", "Адресант отправляет, адресат получает.", "Отправитель письма — адресант; получатель — адресат."),
        new(Difficulty.Advanced, "Выбери слово: «___ расход ресурсов».", "экономный", "экономический", "Здесь нужна бережливость, а не отношение к экономике.", "Экономный расход означает бережное использование ресурсов."),
        new(Difficulty.Advanced, "Выбери слово: «___ разговор».", "деловой", "деловый", "Разговор по делу — деловой; деловый человек — предприимчивый.", "Нормативное сочетание: деловой разговор."),
        new(Difficulty.Exam, "В тексте о ремонте выбери сочетание: «___ срок ремонта».", "гарантийный", "гарантированный", "Срок связан с гарантией.", "Правильно: гарантийный срок; гарантированный результат."),
        new(Difficulty.Exam, "В объявлении спортивного зала выбери слово: «___ на три месяца».", "абонемент", "абонент", "Абонемент — документ или право посещения; абонент — пользователь связи.", "Правильно: абонемент на три месяца.")
    };

    private static bool BelongsToMainProgram(string topicId, Difficulty difficulty, IReadOnlyCollection<string> steps) =>
        difficulty == Difficulty.Exam && steps.Count >= 3 &&
        topicId is "math-percent" or "math-equations" or "info-number" or "info-loops";

    private static Random RandomFor(LearningTopic topic, Difficulty difficulty, int variant) =>
        new(StableHash(topic.Id) + variant * 1009 + (int)difficulty * 7919);

    private static int StableHash(string value)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (var character in value) hash = (hash ^ character) * 16777619;
            return (int)(hash & 0x7fffffff);
        }
    }

    private static int Next(Random random, int minimum, int maximum) => random.Next(minimum, maximum + 1);
    private static int Pow(int value, int exponent) => (int)Math.Pow(value, exponent);
    private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string N(long value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Format(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static string Subscript(int numberBase) => numberBase switch
    {
        2 => "₂",
        3 => "₃",
        8 => "₈",
        16 => "₁₆",
        _ => $"_{numberBase}"
    };

    private static string Quadratic(int a, int b, int c)
    {
        var text = a == 1 ? "x²" : $"{a}x²";
        return text + Signed(b, "x") + Signed(c, string.Empty) + " = 0";
    }

    private static string Signed(int value, string suffix)
    {
        if (value == 0) return string.Empty;
        var magnitude = Math.Abs(value);
        var number = suffix == "x" && magnitude == 1 ? string.Empty : N(magnitude);
        return value < 0 ? $" − {number}{suffix}" : $" + {number}{suffix}";
    }

    private static int Xp(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Foundation => 8,
        Difficulty.Basic => 10,
        Difficulty.Intermediate => 16,
        Difficulty.Advanced => 24,
        Difficulty.Exam => 35,
        _ => 10
    };

    private static int Seconds(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Foundation => 45,
        Difficulty.Basic => 60,
        Difficulty.Intermediate => 90,
        Difficulty.Advanced => 150,
        Difficulty.Exam => 240,
        _ => 120
    };

    private static int Score(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Foundation => 1,
        Difficulty.Basic => 1,
        Difficulty.Intermediate => 2,
        Difficulty.Advanced => 3,
        Difficulty.Exam => 4,
        _ => 1
    };

    private sealed record TaskSpec(
        string Prompt,
        string Answer,
        string Hint,
        string Explanation,
        string[] Steps,
        AnswerKind Kind = AnswerKind.Number,
        string[]? Accepted = null,
        string[]? Choices = null);

    private sealed record ParonymCase(
        Difficulty Level,
        string Prompt,
        string Answer,
        string Other,
        string Hint,
        string Explanation);
}
