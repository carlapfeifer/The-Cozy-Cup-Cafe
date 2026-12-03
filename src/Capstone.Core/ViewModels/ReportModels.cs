namespace Capstone.Core.ViewModels;

public sealed record HourlyRevenueBar(
    string HourLabel,
    decimal Revenue,
    int OrderCount,
    double BarWidth);

public sealed record PaymentBreakdownRow(
    string MethodName,
    int OrderCount,
    decimal TotalAmount);

public sealed record TopReportItemRow(
    int Rank,
    string Name,
    int UnitsSold,
    decimal Revenue);

public sealed record ReportOrderRow(
    string OrderTime,
    string ServiceMode,
    string PaymentMethod,
    decimal Total,
    string Currency,
    IReadOnlyList<string> LinesSummary);
