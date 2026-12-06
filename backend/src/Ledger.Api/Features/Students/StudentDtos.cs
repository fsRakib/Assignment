namespace Ledger.Api.Features.Students;

public record EnrollStudentRequest(
    string? Name, string? Mobile, Guid? BranchId, Guid? ProgramId,
    List<Guid>? CourseIds, decimal? DiscountPercent);

public record StudentCourseDto(Guid CourseId, string Name, long Fee, long Discount, long Payable);

public record ReversalDto(Guid Id, string Reason, DateTimeOffset ReversedAt);

public record PaymentDto(
    Guid Id, string ReceiptNumber, long Amount, DateTimeOffset ReceivedAt,
    Guid BranchId, string BranchName, ReversalDto? Reversal);

/// <summary>The full account of one student: what they owe, what they paid, and every payment.</summary>
public record StudentAccountDto(
    Guid Id, string Name, string Mobile,
    Guid BranchId, string BranchName, Guid ProgramId, string ProgramName,
    decimal DiscountPercent, long TotalFee, long TotalDiscount, long TotalPayable,
    long TotalPaid, long Due, DateTimeOffset EnrolledAt,
    List<StudentCourseDto> Courses, List<PaymentDto> Payments);

public record StudentSummaryDto(
    Guid Id, string Name, string Mobile, Guid BranchId, string BranchName,
    Guid ProgramId, string ProgramName, long TotalPayable, long TotalPaid, long Due);
