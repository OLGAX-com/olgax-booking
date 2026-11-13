
using Microsoft.EntityFrameworkCore;

namespace OlgaxBook.Infrastructure.Persistence;

public class OlgaxBookDbContext : DbContext
{
    public OlgaxBookDbContext(
        DbContextOptions<OlgaxBookDbContext> options)
        : base(options)
    {
    }
}
