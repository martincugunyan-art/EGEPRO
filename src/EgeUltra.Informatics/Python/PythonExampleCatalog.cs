namespace EgeUltra.Informatics.Python;

public sealed record PythonExample(string Id, string Title, string Description, string Code);

public static class PythonExampleCatalog
{
    public static readonly IReadOnlyList<PythonExample> All = new[]
    {
        new PythonExample("variables", "Переменные", "Таблица значений и типы", "x = 5\nx = x + 2\nprint('x =', x)\nprint(type(x).__name__)"),
        new PythonExample("conditions", "Условия", "Выбор ветки по оценке", "grade = 85\nif grade >= 90:\n    result = 'A'\nelif grade >= 80:\n    result = 'B'\nelse:\n    result = 'C'\nprint(result)"),
        new PythonExample("loops", "Циклы", "Накопление суммы", "total = 0\nfor i in range(1, 5):\n    total += i\n    print(i, total)\nprint('Итог:', total)"),
        new PythonExample("lists", "Списки", "Индексы и срезы", "values = [10, 20, 30]\nprint(values[1])\nprint(values[0:2])\nvalues.append(40)\nprint(values)"),
        new PythonExample("functions", "Функции", "Параметр и return", "def double(x):\n    return x * 2\n\nfor value in range(4):\n    print(value, double(value))"),
        new PythonExample("recursion", "Рекурсия", "Факториал с базовым случаем", "def factorial(n):\n    if n == 0:\n        return 1\n    return n * factorial(n - 1)\n\nprint(factorial(5))"),
        new PythonExample("sorting", "Сортировка", "Пузырьковая сортировка", "values = [4, 2, 5, 1]\nfor end in range(len(values) - 1, 0, -1):\n    for i in range(end):\n        if values[i] > values[i + 1]:\n            values[i], values[i + 1] = values[i + 1], values[i]\n    print(values)\nprint('Готово:', values)"),
        new PythonExample("search", "Бинарный поиск", "Границы на каждом шаге", "values = [1, 3, 5, 7, 9, 11]\ntarget = 7\nleft, right = 0, len(values) - 1\nwhile left <= right:\n    middle = (left + right) // 2\n    print(left, middle, right)\n    if values[middle] == target:\n        print('Найдено:', middle)\n        break\n    if values[middle] < target:\n        left = middle + 1\n    else:\n        right = middle - 1")
    };
}
