using Ledger.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Data;

public class LedgerDbContext(DbContextOptions<LedgerDbContext> options) : DbContext(options)
{
    public const string BranchCodeSequence = "branch_code_seq";

    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<TrainingProgram> Programs => Set<TrainingProgram>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<StudentCourse> StudentCourses => Set<StudentCourse>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentReversal> PaymentReversals => Set<PaymentReversal>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Branch codes are 3 digits (receipt prefix), so at most 999 branches.
        b.HasSequence<int>(BranchCodeSequence).StartsAt(1).IncrementsBy(1).HasMin(1).HasMax(999);

        b.Entity<Branch>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Code).HasDefaultValueSql($"nextval('{BranchCodeSequence}')").ValueGeneratedOnAdd();
            e.HasIndex(x => x.Name).IsUnique();
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<TrainingProgram>(e =>
        {
            e.ToTable("Programs");
            e.Property(x => x.Name).HasMaxLength(160);
            e.HasIndex(x => x.Name).IsUnique();
            e.HasMany(x => x.Courses).WithOne().HasForeignKey(c => c.ProgramId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Course>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(160);
            e.HasIndex(x => new { x.ProgramId, x.Name }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("ck_course_fee_nonneg", "\"Fee\" >= 0"));
        });

        b.Entity<Student>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(160);
            e.Property(x => x.Mobile).HasMaxLength(20);
            e.Property(x => x.DiscountPercent).HasPrecision(5, 2);
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Program).WithMany().HasForeignKey(x => x.ProgramId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.Mobile);
            e.HasIndex(x => x.Name);
            e.HasIndex(x => new { x.BranchId, x.ProgramId });
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_student_discount_range", "\"DiscountPercent\" >= 0 AND \"DiscountPercent\" <= 100");
                t.HasCheckConstraint("ck_student_payable", "\"TotalPayable\" = \"TotalFee\" - \"TotalDiscount\" AND \"TotalPayable\" >= 0");
            });
        });

        b.Entity<StudentCourse>(e =>
        {
            e.HasKey(x => new { x.StudentId, x.CourseId });
            e.Property(x => x.CourseName).HasMaxLength(160);
            e.HasOne<Student>().WithMany(s => s.Courses).HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Payment>(e =>
        {
            e.Property(x => x.ReceiptNumber).HasMaxLength(10).IsFixedLength();
            e.Property(x => x.IdempotencyKey).HasMaxLength(100);
            e.HasIndex(x => x.ReceiptNumber).IsUnique();
            e.HasIndex(x => x.IdempotencyKey).IsUnique().HasFilter("\"IdempotencyKey\" IS NOT NULL");
            e.HasIndex(x => new { x.BranchId, x.ReceivedAt });
            e.HasIndex(x => x.StudentId);
            e.HasOne(x => x.Student).WithMany(s => s.Payments).HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("ck_payment_amount_positive", "\"Amount\" > 0"));
        });

        b.Entity<PaymentReversal>(e =>
        {
            e.Property(x => x.Reason).HasMaxLength(500);
            // The unique index is what guarantees "reversed at most once", even across instances.
            e.HasIndex(x => x.PaymentId).IsUnique();
            e.HasIndex(x => new { x.BranchId, x.ReversedAt });
            e.HasOne(x => x.Payment).WithOne(p => p.Reversal).HasForeignKey<PaymentReversal>(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
