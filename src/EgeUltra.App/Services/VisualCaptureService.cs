using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using EgeUltra.Adaptive.Planning;
using EgeUltra.Adaptive.Placement;
using EgeUltra.Adaptive.Services;
using EgeUltra.App.ViewModels;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;
using EgeUltra.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EgeUltra.App.Services;

/// <summary>
/// Creates an isolated, explicitly fictional profile through the real learning services,
/// then renders the live WPF window. This is capture tooling, not application sample data.
/// </summary>
internal sealed class VisualCaptureClock : IClock
{
    public DateTime UtcNow { get; set; } = DateTime.UtcNow;
    public DateOnly Today => DateOnly.FromDateTime(UtcNow);
}

internal sealed class VisualCaptureService
{
    private readonly IServiceProvider _services;
    private readonly VisualCaptureClock _clock;
    private readonly string _outputDirectory;

    public VisualCaptureService(IServiceProvider services, string outputDirectory)
    {
        _services = services;
        _clock = services.GetRequiredService<VisualCaptureClock>();
        _outputDirectory = outputDirectory;
    }

    public async Task PrepareProfileAsync(UserProfile profile, CancellationToken cancellationToken = default)
    {
        var unitOfWork = _services.GetRequiredService<IUnitOfWork>();
        var catalog = _services.GetRequiredService<IContentCatalog>();
        var diagnostics = _services.GetRequiredService<DiagnosticService>();
        var orchestrator = _services.GetRequiredService<LearningOrchestrator>();
        var planner = _services.GetRequiredService<DailyPlanner>();

        profile.DisplayName = "Александра";
        profile.TargetScore = 80;
        profile.ExamDate = DateTime.UtcNow.Date.AddDays(124);
        profile.DailyMinutes = 45;
        profile.Theme = ThemeKind.Light;
        profile.AnimationsEnabled = false;
        profile.ReduceMotion = true;
        await unitOfWork.Repository<UserProfile>().UpdateAsync(profile, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Seven consecutive real diagnostic submissions produce persistent attempts, progress,
        // streak, XP and achievements. The clock only places those user actions on prior days.
        for (var daysAgo = 6; daysAgo >= 0; daysAgo--)
        {
            _clock.UtcNow = DateTime.UtcNow.Date.AddDays(-daysAgo).AddHours(10);
            if (daysAgo == 0)
            {
                // One genuine incorrect submission keeps the error book and review plan meaningful.
                var mistake = catalog.GetSubject(SubjectId.Mathematics).MainProgramTasks
                    .First(task => !task.RequiresHumanReview);
                await orchestrator.SubmitAnswerAsync(profile.Id, mistake.Id, "не знаю", 75, 0, cancellationToken);
                await planner.GetOrCreatePlanAsync(profile.Id, profile.DailyMinutes, cancellationToken);
            }

            var session = diagnostics.CreateSession(profile.Id);
            var answers = session.Questions.ToDictionary(question => question.Id, question => question.CorrectAnswer);
            await diagnostics.SubmitAsync(session, answers, cancellationToken);

            if (daysAgo == 0)
            {
                // Complete part of today's actual plan through the same orchestrator used by Lesson.
                var plan = await planner.GetOrCreatePlanAsync(profile.Id, profile.DailyMinutes, cancellationToken);
                foreach (var mission in plan.Missions.Where(mission => !string.IsNullOrWhiteSpace(mission.TopicId)))
                {
                    var task = catalog.GetTasks(mission.TopicId).FirstOrDefault(item => !item.RequiresHumanReview);
                    if (task is null) continue;
                    await orchestrator.SubmitAnswerAsync(profile.Id, task.Id, task.CorrectAnswer, 90, 0, cancellationToken);
                }
            }
        }
        _clock.UtcNow = DateTime.UtcNow;
    }

    public async Task CaptureAsync(MainViewModel main, MainWindow window, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_outputDirectory);
        window.Width = 1440;
        window.Height = 960;
        window.WindowState = WindowState.Normal;
        window.Left = 0;
        window.Top = 0;

        await main.NavigateAsync("Dashboard", null, cancellationToken);
        await PumpRenderAsync(350);
        await CaptureWindowAsync(window, "01-dashboard-wpf.png");

        await OpenLessonAsync(main, cancellationToken);
        await PumpRenderAsync(350);
        await CaptureWindowAsync(window, "02-lesson-wpf.png");

        await main.NavigateAsync("Exam", null, cancellationToken);
        if (main.CurrentViewModel is not ExamViewModel exam)
            throw new InvalidOperationException("Exam ViewModel was not attached during capture.");
        await exam.StartAsync();
        for (var index = 0; index < exam.Questions.Count; index++)
        {
            if (index > 0) await exam.NextAsync();
            var task = exam.Questions[index];
            exam.Answer = task.RequiresHumanReview
                ? "Развёрнутое решение ученика записано здесь и ожидает проверки эксперта по критериям."
                : task.CorrectAnswer;
            await exam.SaveCurrentAsync();
        }
        await exam.SelectQuestionAsync(exam.QuestionItems.First());
        await PumpRenderAsync(350);
        await CaptureWindowAsync(window, "03-exam-wpf.png");

        await exam.FinishAsync();
        await PumpRenderAsync(350);
        await CaptureWindowAsync(window, "04-exam-result-wpf.png");

        var manifest = $"""
            EGE 80+ ULTRA — live WPF visual capture
            Generated on: {DateTime.UtcNow:O}
            Window: {window.ActualWidth:0} x {window.ActualHeight:0} DIP; PNG encoded at 96 DPI.

            These PNG files are RenderTargetBitmap renders of the actual running WPF MainWindow,
            its real DataTemplates, styles, bindings and controls on a Windows runner. They are
            not HTML, mocked images, design-time XAML previews or desktop/OS screenshots.

            The capture uses an isolated temporary SQLite database and the fictional profile
            "Александра". Seven days of attempts, streak, XP, achievements, missions and the
            error book were created through DiagnosticService, DailyPlanner and
            LearningOrchestrator using the real catalog. The exam and its answers were created,
            saved and completed through ExamViewModel/ExamService. No chart sample-data API exists.

            Files:
            01-dashboard-wpf.png — populated analytics dashboard
            02-lesson-wpf.png — accessible real lesson topic and task
            03-exam-wpf.png — active exam with saved answers and question palette
            04-exam-result-wpf.png — completed exam and honest review states
            """;
        await File.WriteAllTextAsync(Path.Combine(_outputDirectory, "README.txt"), manifest, cancellationToken);
    }

    private async Task OpenLessonAsync(MainViewModel main, CancellationToken cancellationToken)
    {
        var catalog = _services.GetRequiredService<IContentCatalog>();
        var access = _services.GetRequiredService<TopicAccessService>();
        var unitOfWork = _services.GetRequiredService<IUnitOfWork>();
        var progress = (await unitOfWork.Repository<TopicProgress>().GetAllAsync(cancellationToken))
            .Where(item => item.ProfileId == main.ProfileId).ToArray();
        var items = access.GetTopics(SubjectId.Mathematics, main.ProfileId, progress);
        var topic = items.FirstOrDefault(item => item.IsUnlocked && catalog.GetMainProgramTasks(item.Topic.Id).Count > 0)?.Topic
            ?? items.FirstOrDefault(item => item.IsUnlocked && catalog.GetTasks(item.Topic.Id).Count > 0)?.Topic
            ?? throw new InvalidOperationException("No accessible lesson topic was available for capture.");

        await main.NavigateAsync("Lesson", topic, cancellationToken);
        if (main.CurrentViewModel is not LessonViewModel lesson)
            throw new InvalidOperationException("Lesson ViewModel was not attached during capture.");
        if (lesson.CurrentTask is null && lesson.MainProgramOnly)
        {
            lesson.ToggleProgramModeCommand.Execute(null);
            var timeout = DateTime.UtcNow.AddSeconds(10);
            while ((lesson.IsBusy || lesson.MainProgramOnly) && DateTime.UtcNow < timeout)
                await Task.Delay(50, cancellationToken);
        }
        if (lesson.CurrentTask is null || lesson.HasError)
            throw new InvalidOperationException("Lesson capture did not produce an accessible task: " + lesson.ErrorMessage);
    }

    private static async Task PumpRenderAsync(int delayMilliseconds)
    {
        await Task.Delay(delayMilliseconds);
        var dispatcher = Dispatcher.CurrentDispatcher;
        await dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded);
        await dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
        await Task.Delay(80);
    }

    private async Task CaptureWindowAsync(MainWindow window, string fileName)
    {
        var width = (int)Math.Ceiling(window.ActualWidth);
        var height = (int)Math.Ceiling(window.ActualHeight);
        if (width < 1200 || height < 760)
            throw new InvalidOperationException($"WPF capture has invalid dimensions {width}x{height}.");
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        var path = Path.Combine(_outputDirectory, fileName);
        await using (var stream = File.Create(path))
        {
            encoder.Save(stream);
        }
        if (new FileInfo(path).Length < 20_000)
            throw new InvalidOperationException($"WPF capture {fileName} is unexpectedly small; visual output may be blank.");
    }
}
