using Microsoft.EntityFrameworkCore;
using WunderkindLC.Domain;

namespace WunderkindLC.Infrastructure.Data;

/// <summary>«Yulduzlar» — o'quvchilar o'yin ballari (.claude/rules/stars.md): guruh sozlamasi, berilgan mukofotlar,
/// <see cref="CenterMeta.StarsMode"/> va <see cref="JournalEntry.Participation"/>.
/// <para>⚠️ <c>StarsMode</c> ga <c>HasDefaultValue</c> QO'YILMAGAN (rating.md §6 dagi sabab): mavjud qator migratsiyada
/// <c>pilot</c> bilan to'ldiriladi.</para></summary>
public partial class AppDbContext
{
    public DbSet<GroupStarSettings> GroupStarSettings => Set<GroupStarSettings>();
    public DbSet<StarRewardGiven> StarRewardsGiven => Set<StarRewardGiven>();

    partial void ConfigureStars(ModelBuilder b)
    {
        b.Entity<GroupStarSettings>(e =>
        {
            e.Property(x => x.GroupId).HasMaxLength(64);
            e.Property(x => x.RewardsJson).HasMaxLength(4000);
            e.Property(x => x.PrizesJson).HasMaxLength(2000);
            e.Property(x => x.UpdatedByName).HasMaxLength(200);
            e.HasIndex(x => x.GroupId).IsUnique();
        });
        b.Entity<StarRewardGiven>(e =>
        {
            e.ToTable("StarRewardsGiven");
            e.Property(x => x.GroupId).HasMaxLength(64);
            e.Property(x => x.StudentId).HasMaxLength(64);
            e.Property(x => x.RewardName).HasMaxLength(200);
            e.Property(x => x.GivenByName).HasMaxLength(200);
            e.HasIndex(x => new { x.GroupId, x.StudentId, x.Threshold }).IsUnique();
        });
        b.Entity<CenterMeta>().Property(m => m.StarsMode).HasMaxLength(8);
        b.Entity<CenterMeta>().Property(m => m.StarsPilotTeacherIds).HasMaxLength(4000);
    }
}
