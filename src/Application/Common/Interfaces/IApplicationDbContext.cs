using ErpLite.Domain.Entities;

namespace ErpLite.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<TodoList> TodoLists { get; }

    DbSet<TodoItem> TodoItems { get; }

    DbSet<Company> Companies { get; }

    DbSet<Warehouse> Warehouses { get; }

    DbSet<StockCard> StockCards { get; }

    DbSet<NumberSequence> NumberSequences { get; }

    DbSet<StockDocument> StockDocuments { get; }

    DbSet<StockDocumentLine> StockDocumentLines { get; }

    DbSet<StockLedgerEntry> StockLedgerEntries { get; }

    DbSet<CurrentAccountLedgerEntry> CurrentAccountLedgerEntries { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
