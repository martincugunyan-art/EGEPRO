using System.Text.Json;
using System.Text.RegularExpressions;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;
using EgeUltra.Russian.Essays;
using EgeUltra.Russian.Syntax;

namespace EgeUltra.App.ViewModels;

public sealed class EssayViewModel : ViewModelBase
{
    private readonly EssayAnalysisService _essay;
    private readonly SyntaxAnalyzer _syntax;
    private readonly IUnitOfWork _unitOfWork;
    private readonly MainViewModel _main;
    private string _title = "Новое сочинение";
    private string _text = string.Empty;
    private EssayAnalysis? _analysis;
    private SentenceDiagram? _diagram;
    private IReadOnlyList<EssayDraft> _drafts = Array.Empty<EssayDraft>();
    private EssayDraft? _selectedDraft;
    private int _wordCount;
    private int _sentenceCount;
    private int _paragraphCount;

    public EssayViewModel(EssayAnalysisService essay, SyntaxAnalyzer syntax, IUnitOfWork unitOfWork, MainViewModel main)
    {
        _essay = essay; _syntax = syntax; _unitOfWork = unitOfWork; _main = main;
        AnalyzeCommand = SafeCommand(AnalyzeAsync);
        SaveCommand = SafeCommand(SaveAsync);
        NewCommand = new RelayCommand(NewDraft);
        LoadDraftCommand = new RelayCommand<EssayDraft>(LoadDraft);
        SyntaxCommand = new RelayCommand(AnalyzeSyntax);
    }

    public string Title { get => _title; set => SetProperty(ref _title, value); }
    public string Text { get => _text; set { if (SetProperty(ref _text, value)) UpdateLiveCounts(); } }
    public EssayAnalysis? Analysis { get => _analysis; private set => SetProperty(ref _analysis, value); }
    public SentenceDiagram? Diagram { get => _diagram; private set => SetProperty(ref _diagram, value); }
    public IReadOnlyList<EssayDraft> Drafts { get => _drafts; private set => SetProperty(ref _drafts, value); }
    public EssayDraft? SelectedDraft { get => _selectedDraft; private set => SetProperty(ref _selectedDraft, value); }
    public int WordCount { get => _wordCount; private set => SetProperty(ref _wordCount, value); }
    public int SentenceCount { get => _sentenceCount; private set => SetProperty(ref _sentenceCount, value); }
    public int ParagraphCount { get => _paragraphCount; private set => SetProperty(ref _paragraphCount, value); }
    public string FindingsText => Analysis is null ? "Нажми «Анализировать», чтобы получить локальные рекомендации." : $"ОРФОГРАФИЯ\n{string.Join("\n", Analysis.SpellingFindings.Select(item => $"• {item.Fragment}: {item.Recommendation}"))}\n\nПУНКТУАЦИЯ\n{string.Join("\n", Analysis.PunctuationFindings.Select(item => $"• {item.Fragment}: {item.Recommendation}"))}\n\nЛОГИКА\n{string.Join("\n", Analysis.LogicRecommendations.Select(item => $"• {item}"))}";
    public string DiagramText => Diagram is null ? string.Empty : $"Основа (эвристика): {Diagram.GrammaticalBasis}\n{string.Join("\n", Diagram.Tokens.Select(token => $"{token.Text} — {token.PartOfSpeech}; {token.Role}"))}\n\n{Diagram.Disclaimer}";
    public IReadOnlyList<EssayCriterion> Criteria => EssayCriteriaCatalog.StudyPrompts;
    public AsyncRelayCommand AnalyzeCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public RelayCommand NewCommand { get; }
    public RelayCommand<EssayDraft> LoadDraftCommand { get; }
    public RelayCommand SyntaxCommand { get; }

    public override async Task OnNavigatedAsync(object? parameter, CancellationToken cancellationToken = default) => await RunSafeAsync(async () =>
    {
        Drafts = (await _unitOfWork.Repository<EssayDraft>().GetAllAsync(cancellationToken)).Where(item => item.ProfileId == _main.ProfileId).OrderByDescending(item => item.UpdatedUtc).ToArray();
    });

    private async Task AnalyzeAsync()
    {
        Analysis = _essay.Analyze(Text);
        WordCount = Analysis.WordCount; SentenceCount = Analysis.SentenceCount; ParagraphCount = Analysis.ParagraphCount;
        OnPropertyChanged(nameof(FindingsText));
        StatusMessage = Analysis.Disclaimer;
        await Task.CompletedTask;
    }

    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(Text)) throw new InvalidOperationException("Напиши текст перед сохранением.");
        var draft = SelectedDraft ?? new EssayDraft { ProfileId = _main.ProfileId, CreatedUtc = DateTime.UtcNow };
        draft.Title = string.IsNullOrWhiteSpace(Title) ? "Без названия" : Title;
        draft.Text = Text;
        draft.UpdatedUtc = DateTime.UtcNow;
        draft.AnalysisJson = Analysis is null ? string.Empty : JsonSerializer.Serialize(Analysis);
        if (SelectedDraft is null) await _unitOfWork.Repository<EssayDraft>().AddAsync(draft);
        else await _unitOfWork.Repository<EssayDraft>().UpdateAsync(draft);
        await _unitOfWork.SaveChangesAsync();
        SelectedDraft = draft;
        Drafts = (await _unitOfWork.Repository<EssayDraft>().GetAllAsync()).Where(item => item.ProfileId == _main.ProfileId).OrderByDescending(item => item.UpdatedUtc).ToArray();
        StatusMessage = "Черновик сохранён в SQLite.";
    }

    private void NewDraft() { SelectedDraft = null; Title = "Новое сочинение"; Text = string.Empty; Analysis = null; Diagram = null; OnPropertyChanged(nameof(FindingsText)); }
    private void LoadDraft(EssayDraft? draft)
    {
        if (draft is null) return;
        SelectedDraft = draft; Title = draft.Title; Text = draft.Text; Analysis = null; Diagram = null;
        OnPropertyChanged(nameof(FindingsText));
    }
    private void AnalyzeSyntax() { Diagram = _syntax.Analyze(Text); OnPropertyChanged(nameof(DiagramText)); }
    private void UpdateLiveCounts()
    {
        WordCount = Regex.Matches(Text, @"\p{L}+(?:[-’']\p{L}+)?").Count;
        SentenceCount = Regex.Split(Text.Trim(), @"(?<=[.!?])\s+").Count(sentence => !string.IsNullOrWhiteSpace(sentence));
        ParagraphCount = Text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Count(line => !string.IsNullOrWhiteSpace(line));
    }
}
