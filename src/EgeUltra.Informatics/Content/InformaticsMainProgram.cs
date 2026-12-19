using EgeUltra.Core.Models;

namespace EgeUltra.Informatics.Content;

public sealed partial class InformaticsCatalog
{
    private void BuildMainProgram()
    {
        AddLearningTask("info-main-loops-1", "info-algorithms",
            "Сколько раз выполнится тело внутреннего цикла при n=8?\ncount = 0\nfor i in range(n):\n    for j in range(i):\n        count += 1\nprint(count)",
            "28", Difficulty.Advanced, "Число итераций внутреннего цикла зависит от текущего i; сложи арифметическую прогрессию.",
            "Внутренний цикл выполняется 0+1+...+7=28 раз; рост числа операций квадратичный.", AnswerKind.Number,
            steps: new[] { "При фиксированном i внутренний range(i) даёт i итераций.", "Для n=8 внешний цикл даёт i=0,1,...,7.", "Сумма 0+1+2+3+4+5+6+7=28.", "В общем случае сумма n(n−1)/2, поэтому сложность O(n²)." },
            xp: 30, seconds: 300, mainProgram: true, scoreWeight: 3);
        AddLearningTask("info-main-loops-2", "info-algorithms",
            "Что выведет программа с досрочным выходом из внутреннего цикла?\ncount = 0\nfor i in range(5):\n    for j in range(5):\n        if i == j:\n            break\n        count += 1\nprint(count)",
            "10", Difficulty.Exam, "Для каждой строки i посчитай только значения j до первого i==j.",
            "Числа прибавлений по внешним итерациям: 0,1,2,3,4; сумма равна 10.", AnswerKind.Number,
            steps: new[] { "При i=0 условие i==j выполняется сразу, прибавлений нет.", "При i=1,2,3,4 цикл добавляет соответственно 1,2,3,4 единицы.", "Break завершает только внутренний цикл, внешний продолжается.", "Итог 0+1+2+3+4=10." },
            xp: 40, seconds: 360, mainProgram: true, scoreWeight: 4);

        AddLearningTask("info-main-paths-1", "info-graphs",
            "В ориентированном графе есть рёбра A→B, A→C, B→D, C→D, D→E и B→E. Сколько различных путей ведёт из A в E?",
            "3", Difficulty.Advanced, "Перечисли пути по первому ребру из A и не считай один маршрут дважды.",
            "Пути: A-B-E, A-B-D-E и A-C-D-E; всего три.", AnswerKind.Number,
            steps: new[] { "Через ребро A→B можно сразу перейти B→E.", "Из B также есть маршрут B→D→E.", "Через A→C единственное продолжение C→D→E.", "Объедини три непересекающихся по рёбрам маршрута: ответ 3." },
            xp: 30, seconds: 300, mainProgram: true, scoreWeight: 3);
        AddLearningTask("info-main-paths-2", "info-graphs",
            "Взвешенный неориентированный граф задан рёбрами: A-B=4, A-C=2, C-B=1, B-D=5, C-D=8, C-E=10, D-E=2, D-Z=3, E-Z=3. Найди длину кратчайшего пути из A в Z.",
            "11", Difficulty.Exam, "Применяй алгоритм Дейкстры: фиксируй минимальное расстояние и пересчитывай соседей.",
            "Кратчайший маршрут A-C-B-D-Z имеет длину 2+1+5+3=11.", AnswerKind.Number,
            steps: new[] { "Из A ближайшая вершина C с расстоянием 2; через неё B получает расстояние 3.", "Через B вершина D получает расстояние 3+5=8.", "Из D путь в Z даёт 8+3=11; маршрут через E даёт не меньше 13.", "Проверка альтернатив через A-B и C-D не улучшает результат; минимум 11." },
            xp: 40, seconds: 420, mainProgram: true, scoreWeight: 4);

        AddLearningTask("info-main-functions-1", "info-functions",
            "Что выведет код с последовательным применением функций?\ndef apply(x, operations):\n    for operation in operations:\n        x = operation(x)\n    return x\nprint(apply(3, [lambda v: v + 2, lambda v: v * 4, lambda v: v - 5]))",
            "15", Difficulty.Advanced, "Каждая следующая lambda получает результат предыдущей, а не исходное x.",
            "Вычисления идут слева направо: 3→5→20→15.", AnswerKind.Number,
            steps: new[] { "Первая операция даёт 3+2=5.", "Вторая получает 5 и возвращает 5·4=20.", "Третья получает 20 и возвращает 20−5=15.", "Цикл возвращает последнее значение x, поэтому print выводит 15." },
            xp: 30, seconds: 300, mainProgram: true, scoreWeight: 3);
        AddLearningTask("info-main-functions-2", "info-functions",
            "Что выведет код с замыканием?\nx = 2\ndef outer(a):\n    x = a + 1\n    def inner(b):\n        return x * b\n    return inner\nf = outer(4)\nx = 100\nprint(f(3))",
            "15", Difficulty.Exam, "Определи, к какому x обращается inner: локальному в outer или глобальному.",
            "inner замыкает локальный x=5 из outer; последующее глобальное x=100 не меняет эту ячейку, результат 15.", AnswerKind.Number,
            steps: new[] { "При outer(4) создаётся локальная переменная x=5.", "Функция inner запоминает окружение outer, включая этот x.", "Присваивание глобальному x=100 происходит уже после создания замыкания и не заменяет локальный x.", "Вызов f(3) вычисляет 5·3=15." },
            xp: 40, seconds: 360, mainProgram: true, scoreWeight: 4);

        AddLearningTask("info-main-recursion-1", "info-recursion",
            "Что выведет рекурсивная функция?\ndef f(n):\n    if n <= 1:\n        return n\n    return f(n - 1) + 2 * f(n - 2)\nprint(f(5))",
            "11", Difficulty.Advanced, "Заполни таблицу значений от базовых случаев f(0), f(1) до f(5).",
            "Последовательность значений: 0,1,1,3,5,11; следовательно f(5)=11.", AnswerKind.Number,
            steps: new[] { "Базовые значения: f(0)=0 и f(1)=1.", "f(2)=f(1)+2f(0)=1; f(3)=f(2)+2f(1)=3.", "f(4)=f(3)+2f(2)=5.", "f(5)=f(4)+2f(3)=5+6=11." },
            xp: 30, seconds: 300, mainProgram: true, scoreWeight: 3);
        AddLearningTask("info-main-recursion-2", "info-recursion",
            "Сколько единиц содержится в двоичной записи числа 29 согласно работе функции?\ndef g(n, acc=0):\n    if n == 0:\n        return acc\n    return g(n // 2, acc + n % 2)\nprint(g(29))",
            "4", Difficulty.Exam, "На каждом вызове n%2 даёт последний двоичный разряд, а n//2 отбрасывает его.",
            "Аккумулятор последовательно получает разряды 1,0,1,1,1; их сумма равна 4.", AnswerKind.Number,
            steps: new[] { "g(29,0): остаток 1, следующий вызов g(14,1).", "g(14,1): остаток 0; затем g(7,1).", "g(7,1)→g(3,2)→g(1,3): добавляются ещё две единицы.", "g(1,3)→g(0,4): последняя единица учтена, базовый случай возвращает 4." },
            xp: 40, seconds: 360, mainProgram: true, scoreWeight: 4);

        AddLearningTask("info-main-search-1", "info-search",
            "Бинарный поиск ведётся в списке [2,5,8,12,16,23,38,56,72,91] по правилу mid=(low+high)//2. Сколько сравнений со средним элементом потребуется, чтобы найти 23?",
            "3", Difficulty.Exam, "После каждого сравнения отбрось половину диапазона и пересчитай low, high и mid.",
            "Средние элементы: 16, затем 56, затем 23; поэтому требуется три сравнения.", AnswerKind.Number,
            steps: new[] { "low=0, high=9, mid=4: элемент 16<23, новый low=5.", "low=5, high=9, mid=7: элемент 56>23, новый high=6.", "low=5, high=6, mid=5: элемент 23 найден.", "Число сравнений со средними элементами равно 3." },
            xp: 35, seconds: 360, mainProgram: true, scoreWeight: 3);
        AddLearningTask("info-main-search-2", "info-search",
            "Lower_bound ищет первый элемент, не меньший 8, в отсортированном списке [1,3,4,8,8,10,13]. Какой индекс он вернёт при нумерации с нуля?",
            "3", Difficulty.Advanced, "Найди левую границу диапазона равных восьмёрок, а не любой из двух элементов 8.",
            "Первый элемент ≥8 находится по индексу 3; второй такой же элемент имеет индекс 4 и не является lower_bound.", AnswerKind.Number,
            steps: new[] { "Условие lower_bound: a[index]≥8 и для всех предыдущих элементов a[i]<8.", "Элементы с индексами 0,1,2 равны 1,3,4 и меньше 8.", "Элемент с индексом 3 равен 8 и впервые удовлетворяет условию.", "Повтор восьмёрки по индексу 4 находится правее, поэтому ответ 3." },
            xp: 30, seconds: 300, mainProgram: true, scoreWeight: 3);

        AddLearningTask("info-main-complex-1", "info-complex",
            "Дан список целых чисел. Нужно найти длину самого длинного непрерывного возрастающего фрагмента и сам фрагмент. Предложи алгоритм на Python, оцени время и память, добавь тесты для пустого списка, одинаковых чисел и нескольких фрагментов.",
            "Линейный проход с хранением начала текущего фрагмента; время O(n), дополнительная память O(1) без учёта ответа.", Difficulty.Exam,
            "Сравнивай соседние элементы и обновляй лучший фрагмент только при строго большей длине.",
            "Пример решения:\ndef longest_increasing(values):\n    if not values:\n        return 0, []\n    start = best_start = 0\n    best_length = 1\n    for i in range(1, len(values)):\n        if values[i] <= values[i - 1]:\n            start = i\n        if i - start + 1 > best_length:\n            best_start, best_length = start, i - start + 1\n    return best_length, values[best_start:best_start + best_length]", AnswerKind.ExtendedResponse,
            steps: new[] { "Пустой список обработан отдельно: возвращаем (0, []); для непустого начальный фрагмент имеет длину 1.", "В цикле start указывает на начало текущего фрагмента; при values[i] <= values[i - 1] начинаем новый фрагмент с i.", "Если текущая длина больше best_length, сохраняем best_start и best_length; в конце срез values[best_start:best_start + best_length] возвращает сам фрагмент.", "Проверки: longest_increasing([]) == (0, []), [1] == (1, [1]), [2,2,2] == (1, [2]), [1,2,5,3,4,6] даёт длину 3. Время O(n), дополнительная память O(1) без учёта возвращаемого среза." },
            xp: 50, seconds: 600, mainProgram: true, scoreWeight: 5);
        AddLearningTask("info-main-complex-2", "info-complex",
            "В файле строки имеют формат «id;score», но часть строк повреждена. Нужно выбрать три различных id с наибольшим score, корректно обработать ошибки и дубликаты. Опиши структуру решения, напиши Python-код, тесты и оцени сложность.",
            "Построчное чтение с валидацией, словарь лучшего score для id и сортировка или куча для выбора top-3.", Difficulty.Exam,
            "Сначала определи политику повреждённых строк и дубликатов, затем выбери структуры данных.",
            "Пример решения с политикой «повреждённую строку пропускаем, при повторе id оставляем максимальный score»:\ndef top_three(path):\n    best = {}\n    with open(path, encoding=\"utf-8\") as source:\n        for raw in source:\n            try:\n                item_id, score_text = raw.strip().split(\";\", 1)\n                if not item_id:\n                    raise ValueError(\"empty id\")\n                score = int(score_text)\n            except ValueError:\n                continue\n            best[item_id] = max(score, best.get(item_id, score))\n    return sorted(best.items(), key=lambda item: (-item[1], item[0]))[:3]", AnswerKind.ExtendedResponse,
            steps: new[] { "Чтение построчное: файл целиком не загружается; encoding явно задан, а пустой id и нечисловой score относятся к повреждённым строкам.", "Словарь best хранит только максимальный score для каждого id; best.get(item_id, score) корректно обрабатывает первое появление и дубликат.", "Сортировка по (-score, id) даёт убывание score и детерминированный порядок при равенстве; срез [:3] возвращает не более трёх различных id.", "Тесты: пустой файл, битые строки, отрицательные score, повторы id, равные score и менее трёх записей. Для k уникальных id время O(n + k log k), память O(k); при необходимости top-3 можно заменить кучей размера 3." },
            xp: 50, seconds: 600, mainProgram: true, scoreWeight: 5);
    }
}
