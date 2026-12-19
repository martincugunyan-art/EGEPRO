using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;
using EgeUltra.Informatics.Algorithms;
using EgeUltra.Informatics.Python;

namespace EgeUltra.App.ViewModels;

public sealed class CodeLabViewModel : ViewModelBase
{
    private readonly PythonCodeRunner _runner;
    private readonly AlgorithmVisualizer _visualizer;
    private readonly NumberSystemConverter _numbers;
    private readonly TruthTableGenerator _truth;
    private readonly GraphAlgorithms _graphs;
    private readonly IUnitOfWork _unitOfWork;
    private readonly MainViewModel _main;
    private string _code = PythonExampleCatalog.All[0].Code;
    private string _output = string.Empty;
    private string _error = string.Empty;
    private string _safetyDescription = string.Empty;
    private int _timeoutSeconds = 5;
    private bool _allowFileSystem;
    private bool _allowNetwork;
    private IReadOnlyList<AlgorithmSnapshot> _snapshots = Array.Empty<AlgorithmSnapshot>();
    private int _snapshotIndex;
    private string _valuesText = "4,2,5,1";
    private string _searchTarget = "5";
    private string _numberInput = "1011";
    private int _fromBase = 2;
    private int _toBase = 10;
    private string _numberResult = string.Empty;
    private string _logicExpression = "A and not B";
    private string _logicTable = string.Empty;
    private string _graphText = "A-B\nB-C\nA-D";
    private string _graphResult = string.Empty;

    public CodeLabViewModel(PythonCodeRunner runner, AlgorithmVisualizer visualizer, NumberSystemConverter numbers, TruthTableGenerator truth, GraphAlgorithms graphs, IUnitOfWork unitOfWork, MainViewModel main)
    {
        _runner = runner; _visualizer = visualizer; _numbers = numbers; _truth = truth; _graphs = graphs; _unitOfWork = unitOfWork; _main = main;
        RunCommand = SafeCommand(RunAsync);
        LoadExampleCommand = new RelayCommand<PythonExample>(example => { if (example is not null) Code = example.Code; });
        VisualizeSortCommand = new RelayCommand(() => RunSafeSync(VisualizeSort));
        VisualizeSearchCommand = new RelayCommand(() => RunSafeSync(VisualizeSearch));
        NextSnapshotCommand = new RelayCommand(() => MoveSnapshot(1));
        PreviousSnapshotCommand = new RelayCommand(() => MoveSnapshot(-1));
        ConvertNumberCommand = new RelayCommand(() => RunSafeSync(ConvertNumber));
        GenerateTruthTableCommand = new RelayCommand(() => RunSafeSync(GenerateTruthTable));
        FindGraphPathCommand = new RelayCommand(() => RunSafeSync(FindGraphPath));
    }

    public IReadOnlyList<PythonExample> Examples => PythonExampleCatalog.All;
    public string Code { get => _code; set => SetProperty(ref _code, value); }
    public string Output { get => _output; private set => SetProperty(ref _output, value); }
    public string Error { get => _error; private set => SetProperty(ref _error, value); }
    public string SafetyDescription { get => _safetyDescription; private set => SetProperty(ref _safetyDescription, value); }
    public int TimeoutSeconds { get => _timeoutSeconds; set => SetProperty(ref _timeoutSeconds, Math.Clamp(value, 1, 30)); }
    public bool AllowFileSystem { get => _allowFileSystem; set => SetProperty(ref _allowFileSystem, value); }
    public bool AllowNetwork { get => _allowNetwork; set => SetProperty(ref _allowNetwork, value); }
    public IReadOnlyList<AlgorithmSnapshot> Snapshots { get => _snapshots; private set => SetProperty(ref _snapshots, value); }
    public int SnapshotIndex { get => _snapshotIndex; private set => SetProperty(ref _snapshotIndex, value); }
    public AlgorithmSnapshot? CurrentSnapshot => Snapshots.Count == 0 ? null : Snapshots[Math.Clamp(SnapshotIndex, 0, Snapshots.Count - 1)];
    public string SnapshotText => CurrentSnapshot is null ? "Выбери визуализацию сортировки или поиска." : $"Шаг {CurrentSnapshot.Step}: {CurrentSnapshot.Operation}\n{CurrentSnapshot.Explanation}\n[{string.Join(", ", CurrentSnapshot.Values)}]\nАктивный индекс: {CurrentSnapshot.ActiveIndex}; сравнение: {CurrentSnapshot.ComparedIndex}";
    public string ValuesText { get => _valuesText; set => SetProperty(ref _valuesText, value); }
    public string SearchTarget { get => _searchTarget; set => SetProperty(ref _searchTarget, value); }
    public string NumberInput { get => _numberInput; set => SetProperty(ref _numberInput, value); }
    public int FromBase { get => _fromBase; set => SetProperty(ref _fromBase, Math.Clamp(value, 2, 36)); }
    public int ToBase { get => _toBase; set => SetProperty(ref _toBase, Math.Clamp(value, 2, 36)); }
    public string NumberResult { get => _numberResult; private set => SetProperty(ref _numberResult, value); }
    public string LogicExpression { get => _logicExpression; set => SetProperty(ref _logicExpression, value); }
    public string LogicTable { get => _logicTable; private set => SetProperty(ref _logicTable, value); }
    public string GraphText { get => _graphText; set => SetProperty(ref _graphText, value); }
    public string GraphResult { get => _graphResult; private set => SetProperty(ref _graphResult, value); }
    public AsyncRelayCommand RunCommand { get; }
    public RelayCommand<PythonExample> LoadExampleCommand { get; }
    public RelayCommand VisualizeSortCommand { get; }
    public RelayCommand VisualizeSearchCommand { get; }
    public RelayCommand NextSnapshotCommand { get; }
    public RelayCommand PreviousSnapshotCommand { get; }
    public RelayCommand ConvertNumberCommand { get; }
    public RelayCommand GenerateTruthTableCommand { get; }
    public RelayCommand FindGraphPathCommand { get; }

    private async Task RunAsync()
    {
        var profile = await _unitOfWork.Repository<UserProfile>().GetByIdAsync(_main.ProfileId);
        var result = await _runner.RunAsync(Code, new PythonRunOptions(profile?.PythonExecutablePath, TimeoutSeconds, 20_000, AllowFileSystem, AllowNetwork));
        Output = result.Output; Error = result.Error;
        SafetyDescription = result.PolicyDescription + (result.SafetyFindings.Count > 0 ? "\n" + string.Join("\n", result.SafetyFindings) : string.Empty);
        StatusMessage = result.Success ? "Программа завершилась успешно." : result.TimedOut ? "Превышен таймаут; процесс остановлен." : "Запуск завершён с ошибкой или отклонён политикой.";
    }

    private void VisualizeSort() => SetSnapshots(_visualizer.BubbleSort(ParseValues()));
    private void VisualizeSearch() => SetSnapshots(_visualizer.BinarySearch(ParseValues().OrderBy(value => value), int.Parse(SearchTarget)));
    private void SetSnapshots(IReadOnlyList<AlgorithmSnapshot> snapshots) { Snapshots = snapshots; SnapshotIndex = 0; OnPropertyChanged(nameof(CurrentSnapshot)); OnPropertyChanged(nameof(SnapshotText)); }
    private void MoveSnapshot(int delta) { if (Snapshots.Count == 0) return; SnapshotIndex = Math.Clamp(SnapshotIndex + delta, 0, Snapshots.Count - 1); OnPropertyChanged(nameof(CurrentSnapshot)); OnPropertyChanged(nameof(SnapshotText)); }
    private int[] ParseValues() => ValuesText.Split(new[] { ',', ';', ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(value => int.Parse(value.Trim())).ToArray();
    private void ConvertNumber() => NumberResult = _numbers.Convert(NumberInput, FromBase, ToBase);
    private void GenerateTruthTable()
    {
        var rows = _truth.Generate(LogicExpression);
        var variables = rows[0].Values.Keys.ToArray();
        LogicTable = string.Join(" | ", variables.Concat(new[] { "Result" })) + "\n" + string.Join("\n", rows.Select(row => string.Join(" | ", variables.Select(variable => row.Values[variable] ? "1" : "0").Concat(new[] { row.Result ? "1" : "0" }))));
    }
    private void FindGraphPath()
    {
        var edges = GraphText.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line =>
        {
            var parts = line.Split('-', StringSplitOptions.TrimEntries);
            if (parts.Length != 2) throw new FormatException("Use lines like A-B or A-B:3.");
            var weightParts = parts[1].Split(':', StringSplitOptions.TrimEntries);
            return new GraphEdge(parts[0], weightParts[0], weightParts.Length > 1 ? double.Parse(weightParts[1]) : 1);
        }).ToArray();
        var path = _graphs.BreadthFirstSearch(edges, "A", "C");
        GraphResult = path.Found ? $"Путь: {string.Join(" → ", path.Vertices)}\nЧисло рёбер: {path.TotalWeight}" : "Путь не найден.";
    }

    private void RunSafeSync(Action action)
    {
        try { Error = string.Empty; action(); }
        catch (Exception exception) { Error = exception.Message; }
    }
}
