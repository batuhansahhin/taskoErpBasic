using System.Reflection;
using ErpLite.Application.Common.Interfaces;
using ErpLite.Domain.Entities;
using ErpLite.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ErpLite.Infrastructure.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>, IApplicationDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<TodoList> TodoLists => Set<TodoList>();

    public DbSet<TodoItem> TodoItems => Set<TodoItem>();

    public DbSet<Company> Companies => Set<Company>();

    public DbSet<Warehouse> Warehouses => Set<Warehouse>();

    public DbSet<StockCard> StockCards => Set<StockCard>();

    public DbSet<NumberSequence> NumberSequences => Set<NumberSequence>();

    public DbSet<StockDocument> StockDocuments => Set<StockDocument>();

    public DbSet<StockDocumentLine> StockDocumentLines => Set<StockDocumentLine>();

    public DbSet<StockLedgerEntry> StockLedgerEntries => Set<StockLedgerEntry>();

    public DbSet<CurrentAccountLedgerEntry> CurrentAccountLedgerEntries => Set<CurrentAccountLedgerEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}
