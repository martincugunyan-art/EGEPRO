using EgeUltra.Core.Content;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Abstractions;

public sealed record TutorRequest(
    string Message,
    string? TopicId,
    ExplanationStyle Style,
    IReadOnlyList<string> ConversationHistory,
    Guid ProfileId);

public sealed record TutorResponse(
    string Text,
    TutorProviderKind ProviderKind,
    string? TopicId,
    bool UsedConnectedAi,
    string? Disclaimer = null);

public interface ITutorProvider
{
    TutorProviderKind Kind { get; }
    bool IsConfigured { get; }
    Task<TutorResponse> RespondAsync(TutorRequest request, CancellationToken cancellationToken = default);
}
