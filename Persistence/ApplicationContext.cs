using Domain.DbModels;
using Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Persistence;

public partial class ApplicationContext : DbContext
{
    private readonly IAuditActor? _auditActor;

    public ApplicationContext(DbContextOptions<ApplicationContext> options, IAuditActor? auditActor = null) : base(options)
    {
        _auditActor = auditActor;
    }
    
    public DbSet<DbAttachment> Attachments { get; set; }
    public DbSet<DbInstitution> Institutions { get; set; }
    public DbSet<DbMessage> Messages { get; set; }
    public DbSet<DbRequest> Requests { get; set; }
    public DbSet<DbUser> Users { get; set; }
    public DbSet<DbEmployee> Employees { get; set; }
    public DbSet<DbJobTitle> JobTitles { get; set; }
    public DbSet<DbEmployeeInstitution> EmployeeInstitutions { get; set; }
    public DbSet<DbRequestView> RequestViews { get; set; }
    public DbSet<DbPasswordResetRequest> PasswordResetRequests { get; set; }
    public DbSet<DbInboundEmail> InboundEmails { get; set; }
    public DbSet<DbTwoFactorAuth> TwoFactorAuths { get; set; }
    public DbSet<DbTwoFactorRecoveryCode> TwoFactorRecoveryCodes { get; set; }
    public DbSet<DbUserNotificationSetting> UserNotificationSettings { get; set; }
    public DbSet<DbMessageAuditLog> MessageAuditLogs { get; set; }
    public DbSet<DbRequestAuditLog> RequestAuditLogs { get; set; }
    public DbSet<DbRequestStatusHistory> RequestStatusHistory { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Идентификаторы без FK: удаление объекта или пользователя не удаляет аудит.
        modelBuilder.Entity<DbMessageAuditLog>()
            .HasIndex(e => new { e.MessageId, e.OccurredAt });
        modelBuilder.Entity<DbRequestAuditLog>()
            .HasIndex(e => new { e.RequestId, e.OccurredAt });
        modelBuilder.Entity<DbRequestStatusHistory>(entity =>
        {
            entity.HasIndex(e => new { e.RequestId, e.OccurredAt });
            entity.Property(e => e.OldStatus).HasConversion<string>();
            entity.Property(e => e.NewStatus).HasConversion<string>();
        });

        modelBuilder.Entity<DbPasswordResetRequest>(entity =>
        {
            entity.HasIndex(r => r.UserId);
            entity.Property(r => r.CodeHash).HasMaxLength(64).IsRequired();
            entity.HasOne<DbUser>().WithMany().HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DbTwoFactorAuth>(entity =>
        {
            entity.HasIndex(e => e.UserId).IsUnique();
            entity.Property(e => e.Secret).HasMaxLength(64).IsRequired();

            entity.HasOne<DbUser>().WithMany().HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DbTwoFactorRecoveryCode>(entity =>
        {
            entity.HasIndex(e => e.TwoFactorAuthId);
            entity.Property(e => e.CodeHash).HasMaxLength(64).IsRequired();

            entity.HasOne(e => e.TwoFactorAuth)
                .WithMany(e => e.RecoveryCodes)
                .HasForeignKey(e => e.TwoFactorAuthId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DbUserNotificationSetting>(entity =>
        {
            entity.HasIndex(s => new { s.UserId, s.Type }).IsUnique();
            entity.Property(s => s.Type).HasConversion<string>();

            entity.HasOne(s => s.User).WithMany().HasForeignKey(s => s.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        
        modelBuilder.Entity<DbUser>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Role).HasConversion<string>();
            entity.Property(u => u.PasswordResetAttemptsRemaining).HasDefaultValue(3);
            
            entity.HasOne(u => u.Employee)
                .WithOne(e => e.User)
                .HasForeignKey<DbUser>(u => u.EmployeeId)
                .IsRequired(); 
        });
        
        modelBuilder.Entity<DbEmployee>(entity =>
        {
            entity.Property(e => e.IsDeleted).HasDefaultValue(false);
            entity.Property(e => e.Name).IsRequired(false);
            entity.Property(e => e.Surname).IsRequired(false);
        });

        modelBuilder.Entity<DbInboundEmail>(entity =>
        {
            entity.HasIndex(e => new { e.UidValidity, e.Uid }).IsUnique();
            entity.Property(e => e.MessageId).HasMaxLength(512);
            entity.HasIndex(e => e.MessageId);
            entity.HasOne(e => e.Request).WithMany().HasForeignKey(e => e.RequestId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        
        modelBuilder.Entity<DbEmployee>().HasQueryFilter(e => !e.IsDeleted);

        modelBuilder.Entity<DbUser>(entity =>
        {
            entity.Property(e => e.IsDeleted).HasDefaultValue(false);
        });

        modelBuilder.Entity<DbUser>().HasQueryFilter(e => !e.IsDeleted);
        
        modelBuilder.Entity<DbEmployeeInstitution>(entity =>
        {
            entity.HasKey(ei => new { ei.EmployeeId, ei.InstitutionId });

            entity.HasOne(ei => ei.Employee)
                .WithMany(e => e.EmployeeInstitutions)
                .HasForeignKey(ei => ei.EmployeeId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ei => ei.Institution)
                .WithMany(i => i.EmployeeInstitutions)
                .HasForeignKey(ei => ei.InstitutionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ei => ei.JobTitle)
                .WithMany(jt => jt.EmployeeInstitutions)
                .HasForeignKey(ei => ei.JobTitleId)
                .OnDelete(DeleteBehavior.SetNull); 
        });
        
        modelBuilder.Entity<DbInstitution>(entity =>
        {
            entity.HasIndex(i => i.INN).IsUnique();
            entity.Property(i => i.INN).HasMaxLength(12).IsRequired();

            entity.Property(i => i.PhoneNumber).HasMaxLength(50);
            entity.Property(i => i.Email).HasMaxLength(256);
            
            entity.HasOne(i => i.Head)
                .WithMany() 
                .HasForeignKey(i => i.HeadId)
                .OnDelete(DeleteBehavior.SetNull); 
        });
        
        modelBuilder.Entity<DbMessage>(entity =>
        {
            entity.Property(m => m.Type).HasConversion<string>();
            entity.HasIndex(m => new { m.RequestId, m.CreatedAt });
            
            entity.HasOne(m => m.Request)
                .WithMany(r => r.Messages) 
                .HasForeignKey(m => m.RequestId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DbRequest>(entity =>
        {
            entity.Property(r => r.Status).HasConversion<string>();
            entity.Property(r => r.Type).HasConversion<string>().HasDefaultValue(Domain.Enums.RequestType.System);
            entity.Property(r => r.Priority).HasConversion<string>();
            
            entity.HasIndex(r => r.Status);
            entity.HasIndex(r => r.CreatedAt);
            
            entity.HasOne(r => r.Client)
                .WithMany()
                .HasForeignKey(r => r.ClientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.MergedInto)
                .WithMany()
                .HasForeignKey(r => r.MergedIntoRequestId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasMany(r => r.Operators)
                .WithMany(u => u.Requests)
                .UsingEntity(j => j.ToTable("RequestOperators"));
        });

        modelBuilder.Entity<DbAttachment>(entity =>
        {
            entity.HasIndex(a => a.StorageKey).IsUnique();
        });
        
        modelBuilder.Entity<DbRequestView>(entity =>
        {
            entity.HasKey(rv => new { rv.RequestId, rv.UserId });

            entity.HasOne(rv => rv.Request)
                .WithMany()
                .HasForeignKey(rv => rv.RequestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(rv => rv.User)
                .WithMany()
                .HasForeignKey(rv => rv.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
