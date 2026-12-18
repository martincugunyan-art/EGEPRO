namespace EgeUltra.Informatics.Algorithms;

public sealed record AlgorithmSnapshot(int Step, string Operation, IReadOnlyList<int> Values, int ActiveIndex, int ComparedIndex, string Explanation);

public sealed class AlgorithmVisualizer
{
    public IReadOnlyList<AlgorithmSnapshot> BubbleSort(IEnumerable<int> source)
    {
        var values = source.ToArray();
        var snapshots = new List<AlgorithmSnapshot> { Snapshot(0, "Начало", values, -1, -1, "Исходный массив") };
        var step = 0;
        for (var end = values.Length - 1; end > 0; end--)
        {
            var swapped = false;
            for (var index = 0; index < end; index++)
            {
                step++;
                var compare = values[index] > values[index + 1];
                if (compare)
                {
                    (values[index], values[index + 1]) = (values[index + 1], values[index]);
                    swapped = true;
                }
                snapshots.Add(Snapshot(step, compare ? "Обмен" : "Сравнение", values, index, index + 1,
                    compare ? $"Элементы {index} и {index + 1} стояли в неправильном порядке." : "Порядок соседей уже правильный."));
            }
            if (!swapped)
            {
                snapshots.Add(Snapshot(++step, "Готово", values, -1, -1, "За проход не было обменов — массив отсортирован."));
                break;
            }
        }
        return snapshots;
    }

    public IReadOnlyList<AlgorithmSnapshot> BinarySearch(IEnumerable<int> sortedSource, int target)
    {
        var values = sortedSource.ToArray();
        if (!values.SequenceEqual(values.OrderBy(value => value))) throw new ArgumentException("Binary search requires a sorted array.", nameof(sortedSource));
        var snapshots = new List<AlgorithmSnapshot>();
        var left = 0;
        var right = values.Length - 1;
        var step = 0;
        while (left <= right)
        {
            var middle = left + (right - left) / 2;
            var operation = values[middle] == target ? "Найдено" : values[middle] < target ? "Идём вправо" : "Идём влево";
            snapshots.Add(Snapshot(++step, operation, values, middle, -1,
                $"Границы [{left}; {right}], середина {middle}, значение {values[middle]}, цель {target}."));
            if (values[middle] == target) return snapshots;
            if (values[middle] < target) left = middle + 1;
            else right = middle - 1;
        }
        snapshots.Add(Snapshot(++step, "Не найдено", values, -1, -1, "Диапазон пуст — элемента в массиве нет."));
        return snapshots;
    }

    public IReadOnlyList<string> FactorialTrace(int n)
    {
        if (n is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(n), "Trace supports 0–20.");
        var trace = new List<string>();
        for (var value = n; value >= 0; value--)
            trace.Add(value == 0 ? "factorial(0) → базовый случай: return 1" : $"factorial({value}) → {value} * factorial({value - 1})");
        var result = 1;
        for (var value = 1; value <= n; value++)
        {
            result *= value;
            trace.Add($"Возврат: factorial({value}) = {result}");
        }
        return trace;
    }

    private static AlgorithmSnapshot Snapshot(int step, string operation, IReadOnlyList<int> values, int active, int compared, string explanation) =>
        new(step, operation, values.ToArray(), active, compared, explanation);
}
