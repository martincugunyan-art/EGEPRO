using System.Text.Json;
using System.Text.Json.Serialization;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Exams;

public sealed class ExamImportService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } };
    private readonly IUnitOfWork _unitOfWork;

    public ExamImportService(IUnitOfWork unitOfWork) => _unitOfWork = unitOfWork;

    public async Task<ImportedExamVariant> ImportAsync(Guid profileId, string json, CancellationToken cancellationToken = default)
    {
        var document = JsonSerializer.Deserialize<ExamVariantImportDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("Exam JSON is empty or invalid.");
        Validate(document);
        var repository = _unitOfWork.Repository<ImportedExamVariant>();
        var existing = (await repository.GetAllAsync(cancellationToken)).FirstOrDefault(item => item.ProfileId == profileId && item.VariantKey == document.VariantKey);
        if (existing is not null)
        {
            existing.Title = document.Title;
            existing.SubjectId = document.SubjectId;
            existing.MaterialYear = document.MaterialYear;
            existing.Source = document.Source;
            existing.IsOfficial = document.IsOfficial;
            existing.ContentJson = json;
            existing.ImportedUtc = DateTime.UtcNow;
            await repository.UpdateAsync(existing, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return existing;
        }
        var entity = new ImportedExamVariant
        {
            ProfileId = profileId,
            VariantKey = document.VariantKey,
            Title = document.Title,
            SubjectId = document.SubjectId,
            MaterialYear = document.MaterialYear,
            Source = document.Source,
            IsOfficial = document.IsOfficial,
            ContentJson = json,
            ImportedUtc = DateTime.UtcNow
        };
        await repository.AddAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public async Task<ExamVariant?> GetVariantAsync(Guid profileId, string variantKey, CancellationToken cancellationToken = default)
    {
        var entity = (await _unitOfWork.Repository<ImportedExamVariant>().GetAllAsync(cancellationToken))
            .FirstOrDefault(item => item.ProfileId == profileId && item.VariantKey == variantKey);
        if (entity is null) return null;
        var document = JsonSerializer.Deserialize<ExamVariantImportDocument>(entity.ContentJson, JsonOptions)
            ?? throw new InvalidDataException("Stored exam variant is invalid.");
        return ToVariant(document);
    }

    public static ExamVariant ToVariant(ExamVariantImportDocument document)
    {
        Validate(document);
        var origin = document.IsOfficial ? MaterialOrigin.OfficialDemo : MaterialOrigin.UserImport;
        var material = new MaterialMetadata(document.MaterialYear, document.Source, origin, document.SpecificationVersion, document.IsOfficial);
        return new ExamVariant
        {
            Id = document.VariantKey,
            Title = document.Title,
            SubjectId = document.SubjectId,
            TimeLimitSeconds = document.TimeLimitSeconds,
            Material = material,
            Tasks = document.Tasks.Select(task => new LearningTask
            {
                Id = task.Id,
                TopicId = task.TopicId,
                SubjectId = document.SubjectId,
                Prompt = task.Prompt,
                AnswerKind = task.AnswerKind,
                Difficulty = task.Difficulty,
                CorrectAnswer = task.CorrectAnswer,
                AcceptedAnswers = task.AcceptedAnswers,
                Choices = task.Choices,
                Hint = task.Hint,
                Explanation = task.Explanation,
                SolutionSteps = task.SolutionSteps,
                ScoreWeight = Math.Max(1, task.ScoreWeight),
                EstimatedSeconds = Math.Max(1, task.EstimatedSeconds),
                MaterialOrigin = origin,
                MaterialSource = document.Source,
                Metadata = material
            }).ToArray()
        };
    }

    private static void Validate(ExamVariantImportDocument document)
    {
        if (string.IsNullOrWhiteSpace(document.VariantKey) || document.VariantKey.Length > 100) throw new InvalidDataException("VariantKey is required and must be at most 100 characters.");
        if (string.IsNullOrWhiteSpace(document.Title)) throw new InvalidDataException("Title is required.");
        if (!Enum.IsDefined(document.SubjectId)) throw new InvalidDataException("Unknown subject.");
        if (document.MaterialYear is < 2000 or > 2100) throw new InvalidDataException("MaterialYear is invalid.");
        if (string.IsNullOrWhiteSpace(document.Source) || string.IsNullOrWhiteSpace(document.SpecificationVersion)) throw new InvalidDataException("Source and SpecificationVersion are required; do not import anonymous materials as official.");
        if (document.TimeLimitSeconds is < 60 or > 24 * 3600) throw new InvalidDataException("TimeLimitSeconds must be between 60 and 86400.");
        if (document.Tasks.Count is < 1 or > 50) throw new InvalidDataException("An imported variant must contain 1–50 tasks.");
        if (document.Tasks.Select(task => task.Id).Distinct(StringComparer.Ordinal).Count() != document.Tasks.Count) throw new InvalidDataException("Task IDs must be unique.");
        foreach (var task in document.Tasks)
        {
            if (string.IsNullOrWhiteSpace(task.Id) || string.IsNullOrWhiteSpace(task.TopicId) || string.IsNullOrWhiteSpace(task.Prompt)) throw new InvalidDataException("Every task needs Id, TopicId and Prompt.");
            if (task.AnswerKind != AnswerKind.ExtendedResponse && task.AnswerKind != AnswerKind.Code && string.IsNullOrWhiteSpace(task.CorrectAnswer)) throw new InvalidDataException($"Task {task.Id} has no correct answer.");
            if (task.ScoreWeight < 1) throw new InvalidDataException($"Task {task.Id} has invalid ScoreWeight.");
        }
    }
}
