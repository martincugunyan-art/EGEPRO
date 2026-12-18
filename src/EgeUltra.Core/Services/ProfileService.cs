using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;

namespace EgeUltra.Core.Services;

public sealed class ProfileService
{
    private readonly IUnitOfWork _unitOfWork;

    public ProfileService(IUnitOfWork unitOfWork) => _unitOfWork = unitOfWork;

    public async Task<UserProfile> GetOrCreateDefaultAsync(CancellationToken cancellationToken = default)
    {
        var repository = _unitOfWork.Repository<UserProfile>();
        var profiles = await repository.GetAllAsync(cancellationToken);
        if (profiles.Count > 0)
            return profiles.OrderBy(profile => profile.CreatedUtc).First();

        var profile = new UserProfile
        {
            DisplayName = "Ученик",
            CreatedUtc = DateTime.UtcNow,
            ExamDate = DateTime.UtcNow.Date.AddDays(180),
            MaterialYear = DateTime.UtcNow.Year
        };
        await repository.AddAsync(profile, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return profile;
    }

    public async Task<UserProfile> GetRequiredAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.Repository<UserProfile>().GetByIdAsync(profileId, cancellationToken)
            ?? throw new KeyNotFoundException($"Profile {profileId} was not found.");
    }

    public async Task SaveAsync(UserProfile profile, CancellationToken cancellationToken = default)
    {
        await _unitOfWork.Repository<UserProfile>().UpdateAsync(profile, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
