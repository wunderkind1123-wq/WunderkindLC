namespace WunderkindLC.Application.Services.Stars;

public sealed record StarPointsDto(
    int Present, int Punctual, int HomeworkDone, int HomeworkPartial, int ParticipationMax, int TestMax);

public sealed record StarRewardDto(int Pts, string Name);

/// <summary>Guruh sozlamasi. <c>IsDefault</c> — guruhda o'z sozlamasi yo'q, standart ishlayapti.</summary>
public sealed record StarConfigDto(
    StarPointsDto Points, List<StarRewardDto> Rewards, List<string> Prizes,
    bool IsDefault = false, string? UpdatedAt = null, string? UpdatedBy = null);

/// <summary>Reyting qatori. <c>PrevRank</c> — oxirgi darsdan OLDINGI o'rin (▲▼ uchun; null — yangi yoki taqqoslab
/// bo'lmaydi). <c>AllTimeTotal</c> — guruhdagi UMUMIY ball (mukofotlar shu bo'yicha).</summary>
public sealed record StarRowDto(
    int Rank, string StudentId, string FullName, string Status, double Total,
    double Attendance, double Punctual, double Homework, double Participation, double Test,
    int Attended, int Held, int? PrevRank, bool IsNew, double AllTimeTotal,
    string? Reward, StarRewardDto? NextReward);

public sealed record StarRewardHolderDto(string StudentId, string FullName, double Total, bool Given, string? GivenAt, string? GivenBy);

public sealed record StarRewardLadderDto(int Pts, string Name, List<StarRewardHolderDto> Holders);

public sealed record StarWinnerDto(int Rank, string StudentId, string FullName, double Total, string Prize);

/// <summary>Bitta guruhning «Yulduzlar» taxtasi. <c>Period</c> — "yyyy-MM" yoki "all".</summary>
public sealed record StarsBoardDto(
    string GroupId, string GroupName, string TeacherName, bool Enabled,
    string Period, string PeriodLabel, List<string> Months, int Lessons, string? LastLesson,
    StarConfigDto Config, List<StarRowDto> Rows, List<StarRewardLadderDto> Ladder, List<StarWinnerDto> Winners);

/// <summary>Admin «Hisobotlar → Yulduzlar» jadvali qatori.</summary>
public sealed record StarsOverviewRowDto(
    string GroupId, string GroupName, string TeacherId, string TeacherName, bool Enabled,
    int Students, int Lessons, string? LeaderName, double LeaderTotal, double Average, int RewardsPending);

public sealed record StarsOverviewDto(
    string Month, string MonthLabel, string Mode, List<StarsTeacherDto> PilotTeachers, List<StarsOverviewRowDto> Groups);

public sealed record StarsTeacherDto(string Id, string FullName, int Groups);

/// <summary>Admin: «Kimlar uchun yoqilgan» sozlamasi.</summary>
public sealed record StarsAccessDto(string Mode, List<string> PilotTeacherIds);

/// <summary>Kabinet: begona o'quvchi — faqat ism, o'rin, ball (id YO'Q).</summary>
public sealed record StarTopRowDto(int Rank, string FullName, double Total, bool IsMe);

public sealed record StarLadderStepDto(int Pts, string Name, bool Reached, bool Given);

public sealed record StudentStarsGroupDto(
    string GroupId, string GroupName, string Period, string PeriodLabel,
    int? Rank, int Ranked, double Total, double Attendance, double Punctual, double Homework,
    double Participation, double Test, double AllTimeTotal, string? Reward, StarRewardDto? NextReward,
    List<StarLadderStepDto> Ladder, List<string> Prizes, StarPointsDto Points, List<StarTopRowDto> Top);

public sealed record StudentStarsDto(List<StudentStarsGroupDto> Groups);

/// <summary>Dars yulduzlari — bitta o'quvchi: uy vazifasi (0 belgilanmagan · 1 bajardi · 3 qisman · 2 bajarmadi —
/// jurnal kodlari) va faollik (0..5).</summary>
public sealed record LessonStarItem(string StudentId, int Homework, int Participation);

public sealed record SaveLessonStarsRequest(string ClassId, string SubjectId, string Date, List<LessonStarItem> Items);

public sealed record SaveLessonStarsResult(int Saved, List<string> SkippedIds);
