using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;

namespace EgeUltra.Adaptive.Placement;

public sealed class DiagnosticReadService
{
    private readonly IUnitOfWork _unitOfWork;
    public DiagnosticReadService(IUnitOfWork unitOfWork) => _unitOfWork = unitOfWork;

    public async Task<IReadOnlyList<TopicProgress>> GetProgressAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        var all = await _unitOfWork.Repository<TopicProgress>().GetAllAsync(cancellationToken);
        return all.Where(item => item.ProfileId == profileId).ToArray();
    }
}
