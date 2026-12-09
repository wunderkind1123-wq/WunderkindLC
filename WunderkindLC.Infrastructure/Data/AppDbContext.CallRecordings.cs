using Microsoft.EntityFrameworkCore;
using WunderkindLC.Domain;

namespace WunderkindLC.Infrastructure.Data;

/// <summary>«Qo'ng'iroq yozuvlari» (.claude/rules/call-recordings.md): telefon qurilmalari va qo'ng'iroqlar.</summary>
public partial class AppDbContext
{
    public DbSet<CallRecorderDevice> CallRecorderDevices => Set<CallRecorderDevice>();
    public DbSet<CallRecording> CallRecordings => Set<CallRecording>();

    partial void ConfigureCallRecordings(ModelBuilder b)
    {
        b.Entity<CallRecorderDevice>(e =>
        {
            e.Property(x => x.UserId).HasMaxLength(64);
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UserId);
                    e.Property(x => x.AppVersion).HasMaxLength(40);
        });
        b.Entity<CallRecording>(e =>
        {
            e.Property(x => x.ClientId).HasMaxLength(64);
            e.Property(x => x.DeviceId).HasMaxLength(64);
            e.Property(x => x.OperatorUserId).HasMaxLength(64);
            e.Property(x => x.OperatorName).HasMaxLength(200);
            e.Property(x => x.Phone).HasMaxLength(40);
            e.Property(x => x.PhoneKey).HasMaxLength(16);
            e.Property(x => x.Direction).HasMaxLength(8);
            e.Property(x => x.LeadId).HasMaxLength(64);
            e.Property(x => x.Result).HasMaxLength(16);
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.AudioState).HasMaxLength(8);
            e.Property(x => x.TempFile).HasMaxLength(200);
            e.Property(x => x.LastError).HasMaxLength(500);
            e.Property(x => x.TelegramChatId).HasMaxLength(32);
            e.Property(x => x.TelegramFileId).HasMaxLength(200);
            e.Property(x => x.CachedFile).HasMaxLength(200);
            e.HasIndex(x => x.CachedAt);
            e.HasIndex(x => x.ClientId).IsUnique();
            e.HasIndex(x => new { x.LeadId, x.StartedAt });
            e.HasIndex(x => new { x.OperatorUserId, x.StartedAt });
            e.HasIndex(x => x.StartedAt);
            e.HasIndex(x => x.AudioState);
        });
        b.Entity<CenterMeta>().Property(m => m.CallRecChannelId).HasMaxLength(32);
    }
}
