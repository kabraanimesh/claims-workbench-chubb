using Claims.Api.Application.Interfaces;
using Claims.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(ClaimsDbContext db) : IUserRepository
{
    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken) =>
        WithDetails().SingleOrDefaultAsync(u => u.Username == username, cancellationToken);

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        WithDetails().SingleOrDefaultAsync(u => u.Id == id, cancellationToken);

    private IQueryable<User> WithDetails() =>
        db.Users.AsNoTracking().Include(u => u.Market).Include(u => u.Supervisor);
}
