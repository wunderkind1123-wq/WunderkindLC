using Microsoft.EntityFrameworkCore;
using WunderkindLC.Domain;

namespace WunderkindLC.Application.Abstractions;

/// <summary>«Yulduzlar» o'yin ballari (.claude/rules/stars.md).</summary>
public partial interface IAppDbContext
{
    DbSet<GroupStarSettings> GroupStarSettings { get; }
    DbSet<StarRewardGiven> StarRewardsGiven { get; }
}
