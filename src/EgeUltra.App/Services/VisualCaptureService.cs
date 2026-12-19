using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using EgeUltra.Adaptive.Planning;
using EgeUltra.Adaptive.Placement;
using EgeUltra.Adaptive.Services;
using EgeUltra.App.ViewModels;
using EgeUltra.App.Views;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;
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
        var practiceTasks = catalog.Subjects.SelectMany(subject => subject.Tasks)
            .Where(task => !task.RequiresHumanReview && task.Difficulty <= Difficulty.Basic)
            .OrderBy(task => task.Id, StringComparer.Ordinal).ToArray();
        if (practiceTasks.Length == 0) throw new InvalidOperationException("No foundation tasks are available for capture.");
        var additionalPractice = new[] { 1, 4, 2, 6, 3, 5, 0 };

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

            // Vary the real workload, not the chart values: every point still comes from
            // persisted TaskAttempt rows written by LearningOrchestrator.
            var extraCount = additionalPractice[6 - daysAgo];
            for (var index = 0; index < extraCount; index++)
            {
                var task = practiceTasks[((6 - daysAgo) * 4 + index) % practiceTasks.Length];
                await orchestrator.SubmitAnswerAsync(profile.Id, task.Id, task.CorrectAnswer, 80, 0, cancellationToken);
            }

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
        await PumpRenderAsync(150);

        await main.NavigateAsync("Dashboard", null, cancellationToken);
        await PumpRenderAsync(350);
        await CaptureWindowAsync(window, "01-dashboard-wpf.png");
        await CaptureDashboardDetailsAsync(window);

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
            Live root render: 1440 x 960 DIP; PNG encoded at 96 DPI.
            Interactive runner bounds: {window.ActualWidth:0} x {window.ActualHeight:0} DIP.

            These PNG files are RenderTargetBitmap renders of the actual running WPF MainWindow
            root visual after a live Measure/Arrange at 1440 x 960 in a temporary offscreen
            host. Its real DataContext, DataTemplates, styles, bindings and controls are used
            on a Windows runner, then the same root is returned to the window. The interactive
            work area is smaller, so the offscreen host avoids only the parent window clip.
            They are not HTML, mocked images, design-time XAML previews or desktop/OS screenshots.

            The capture uses an isolated temporary SQLite database and the fictional profile
            "Александра". Seven days of attempts, streak, XP, achievements, missions and the
            error book were created through DiagnosticService, DailyPlanner and
            LearningOrchestrator using the real catalog. The exam and its answers were created,
            saved and completed through ExamViewModel/ExamService. No chart sample-data API exists.

            Files:
            01-dashboard-wpf.png — populated analytics dashboard and complete charts
            01-dashboard-details-wpf.png — real scrolled subjects, missions and achievements
            02-lesson-wpf.png — accessible real lesson topic and task
            03-exam-wpf.png — active exam with saved answers and question palette
            04-exam-result-wpf.png — completed exam and honest review states
            """;
        await File.WriteAllTextAsync(Path.Combine(_outputDirectory, "README.txt"), manifest, cancellationToken);
    }

    private async Task CaptureDashboardDetailsAsync(MainWindow window)
    {
        var dashboard = FindVisualChild<DashboardView>(window)
            ?? throw new InvalidOperationException("Dashboard view was not created for details capture.");
        var scroll = FindVisualChild<ScrollViewer>(dashboard)
            ?? throw new InvalidOperationException("Dashboard ScrollViewer was not created for details capture.");
        await CaptureWindowAsync(window, "01-dashboard-details-wpf.png", () =>
        {
            if (scroll.ScrollableHeight <= 0) throw new InvalidOperationException("Dashboard details are not scrollable.");
            scroll.ScrollToVerticalOffset(scroll.ScrollableHeight * 0.85);
        });
    }

    private static T? FindVisualChild<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match) return match;
            if (FindVisualChild<T>(child) is { } nested) return nested;
        }
        return null;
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

    private async Task CaptureWindowAsync(MainWindow window, string fileName, Action? beforeRender = null)
    {
        const int width = 1440;
        const int height = 960;
        var root = window.Content as FrameworkElement
            ?? throw new InvalidOperationException("The live WPF window root is unavailable.");
        var dataContext = root.DataContext;
        var rootBackground = (root as Panel)?.Background;
        var oldWidth = root.Width;
        var oldHeight = root.Height;
        var oldHorizontalAlignment = root.HorizontalAlignment;
        var oldVerticalAlignment = root.VerticalAlignment;
        var host = new Grid { Width = width, Height = height, DataContext = dataContext };
        TextElement.SetForeground(host, window.Foreground);
        TextElement.SetFontFamily(host, window.FontFamily);
        TextElement.SetFontSize(host, window.FontSize);
        TextElement.SetFontWeight(host, window.FontWeight);
        TextElement.SetFontStyle(host, window.FontStyle);
        host.Language = window.Language;
        host.FlowDirection = window.FlowDirection;
        RenderTargetBitmap? bitmap = null;

        // Detach only the visual parent, not the data or controls. This avoids the small
        // interactive window's clip while rendering the same live root offscreen.
        root.DataContext = dataContext;
        if (root is Panel panel) panel.Background = rootBackground;
        window.Content = null;
        host.Children.Add(root);
        try
        {
            root.Width = width;
            root.Height = height;
            root.HorizontalAlignment = HorizontalAlignment.Stretch;
            root.VerticalAlignment = VerticalAlignment.Stretch;
            host.Measure(new Size(width, height));
            host.Arrange(new Rect(0, 0, width, height));
            host.UpdateLayout();
            if (root.ActualWidth < 1400 || root.ActualHeight < 900)
                throw new InvalidOperationException($"Live root did not resize: {root.ActualWidth}x{root.ActualHeight}.");
            beforeRender?.Invoke();
            host.UpdateLayout();
            bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(host);
            var bottomRight = new byte[4];
            bitmap.CopyPixels(new Int32Rect(width - 1, height - 1, 1, 1), bottomRight, 4, 0);
            if (bottomRight[3] == 0)
                throw new InvalidOperationException("The live root did not cover the full capture bitmap.");
        }
        finally
        {
            host.Children.Remove(root);
            root.Width = oldWidth;
            root.Height = oldHeight;
            root.HorizontalAlignment = oldHorizontalAlignment;
            root.VerticalAlignment = oldVerticalAlignment;
            window.Content = root;
            root.DataContext = dataContext;
            root.InvalidateMeasure();
            window.InvalidateMeasure();
            window.UpdateLayout();
        }
        if (bitmap is null) throw new InvalidOperationException("WPF bitmap was not created.");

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
