namespace Tasko.Application.Parties;

public class PartySummaryReportDto
{
    public int Year { get; init; }

    public IReadOnlyList<int> AvailableYears { get; init; } = [];

    public IReadOnlyList<PartyMonthlySummaryRowDto> MonthlyDebtCredit { get; init; } = [];

    public IReadOnlyList<PartyMovementStatusRowDto> MovementStatuses { get; init; } = [];
}

public class PartyMonthlySummaryRowDto
{
    public int Month { get; init; }

    public decimal DebitTotal { get; init; }

    public decimal CreditTotal { get; init; }

    public decimal Balance { get; init; }

    public string Direction { get; init; } = "—";
}

public class PartyMovementStatusRowDto
{
    public string Category { get; init; } = string.Empty;

    public decimal Debit { get; init; }

    public decimal Credit { get; init; }

    public decimal Percentage { get; init; }

    public decimal Total { get; init; }

    public decimal Balance { get; init; }
}

public sealed record PartyLedgerReportLine(DateOnly TransactionDate, string Category, decimal Debit, decimal Credit);

public static class PartySummaryReportBuilder
{
    public static PartySummaryReportDto Build(
        IReadOnlyList<PartyLedgerReportLine> lines,
        IReadOnlyList<string> orderedCategories,
        int? requestedYear)
    {
        var currentYear = DateTime.UtcNow.Year;
        var years = lines
            .Select(line => line.TransactionDate.Year)
            .Append(currentYear)
            .Distinct()
            .OrderByDescending(year => year)
            .ToList();

        var year = requestedYear is > 1900 and < 3000 ? requestedYear.Value : currentYear;
        if (!years.Contains(year))
        {
            years.Add(year);
            years.Sort((a, b) => b.CompareTo(a));
        }

        var yearLines = lines.Where(line => line.TransactionDate.Year == year).ToList();

        var monthly = Enumerable.Range(1, 12).Select(month =>
        {
            var monthLines = yearLines.Where(line => line.TransactionDate.Month == month);
            var debit = monthLines.Sum(line => line.Debit);
            var credit = monthLines.Sum(line => line.Credit);
            var balance = debit - credit;
            return new PartyMonthlySummaryRowDto
            {
                Month = month,
                DebitTotal = debit,
                CreditTotal = credit,
                Balance = Math.Abs(balance),
                Direction = balance > 0 ? "B" : balance < 0 ? "A" : "—"
            };
        }).ToList();

        var grandTotal = yearLines.Sum(line => line.Debit + line.Credit);
        var statuses = orderedCategories.Select(category =>
        {
            var catLines = yearLines.Where(line => line.Category == category);
            var debit = catLines.Sum(line => line.Debit);
            var credit = catLines.Sum(line => line.Credit);
            var total = debit + credit;
            return new PartyMovementStatusRowDto
            {
                Category = category,
                Debit = debit,
                Credit = credit,
                Total = total,
                Balance = debit - credit,
                Percentage = grandTotal > 0 ? Math.Round((total / grandTotal) * 100m, 2) : 0m
            };
        }).ToList();

        return new PartySummaryReportDto
        {
            Year = year,
            AvailableYears = years,
            MonthlyDebtCredit = monthly,
            MovementStatuses = statuses
        };
    }
}
