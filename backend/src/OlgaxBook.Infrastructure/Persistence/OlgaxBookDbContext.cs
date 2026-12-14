
using Microsoft.EntityFrameworkCore;
using OlgaxBook.Domain.BusinessManagement;

namespace OlgaxBook.Infrastructure.Persistence;

public class OlgaxBookDbContext : DbContext
{
    public OlgaxBookDbContext(
        DbContextOptions<OlgaxBookDbContext> options)
        : base(options)
    {
    }

    public DbSet<BusinessSetting> BusinessSettings => Set<BusinessSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OlgaxBookDbContext).Assembly);
    }
}
