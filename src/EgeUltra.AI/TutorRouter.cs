using EgeUltra.AI.Local;
using EgeUltra.AI.OpenAi;
using EgeUltra.Core.Abstractions;

namespace EgeUltra.AI;

public sealed class TutorRouter
{
    private readonly LocalTutorProvider _local;
    private readonly OpenAiCompatibleTutorProvider _connected;

    public TutorRouter(LocalTutorProvider local, OpenAiCompatibleTutorProvider connected)
    {
        _local = local;
        _connected = connected;
    }

    public bool IsConnectedAiConfigured => _connected.IsConfigured;
    public string ConnectionDescription => IsConnectedAiConfigured ? "Подключенный AI API" : "Локальный учебный режим (AI API не настроен)";

    public void ConfigureConnected(string endpoint, string model)
    {
        _connected.Endpoint = endpoint.Trim();
        _connected.Model = model.Trim();
    }

    public Task<TutorResponse> RespondAsync(TutorRequest request, CancellationToken cancellationToken = default) =>
        IsConnectedAiConfigured ? _connected.RespondAsync(request, cancellationToken) : _local.RespondAsync(request, cancellationToken);

    public Task<TutorResponse> RespondLocalAsync(TutorRequest request, CancellationToken cancellationToken = default) =>
        _local.RespondAsync(request, cancellationToken);
}
