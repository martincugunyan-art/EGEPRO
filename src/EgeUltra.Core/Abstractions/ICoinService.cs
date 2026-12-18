namespace EgeUltra.Core.Abstractions;

public interface ICoinService
{
    Task<int> AwardAsync(Guid profileId, string reason, string sourceId, int amount, int dailyCap, CancellationToken cancellationToken = default);
}
