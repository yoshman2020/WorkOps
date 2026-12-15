using Microsoft.EntityFrameworkCore;
using WorkOps.Data;
using WorkOps.Extensions;
using WorkOps.Models.Enums;

namespace WorkOps.Services;

/// <summary>
/// 前日・先週の入力があるかチェック
/// </summary>
/// <param name="db">ApplicationDBContext</param>
/// <param name="businessDayService">稼働日</param>
public class PrevInputCheckService(
    ApplicationDbContext db,
    BusinessDayService businessDayService)
{
    /// <summary>
    /// 前営業日に実績入力があるか
    /// </summary>
    /// <param name="userId">ユーザーID</param>
    /// <returns>前営業日に入力がある場合true</returns>
    public async Task<bool> ExistsPreviousBusinessDayActualAsync(string userId)
    {
        // 出退勤のうち、前日以前で勤務時間があるもの
        var prev = await db.TAttendance
            .Where(x =>
                x.UserId == userId &&
                x.Date < DateOnly.FromDateTime(DateTime.Today) && 
                x.WorkedDuration != null &&
                x.WorkedDuration != TimeSpan.Zero
            )
            .OrderByDescending(x => x.Date)
            .Select(x => x.Date)
            .FirstOrDefaultAsync();

        var start = prev.ToDateTime(TimeOnly.MinValue);
        var end = start.AddDays(1);

        // 前営業日の実績が存在するか
        return await db.TActual
            .AnyAsync(x => x.UserId == userId &&
                           x.StartDate < end &&
                           x.EndDate >= start);
    }

    /// <summary>
    /// 前営業日の勤務時間と実績入力の時間が一致するか
    /// </summary>
    /// <param name="userId">ユーザーID</param>
    /// <returns>前営業日の勤務時間と実績入力の時間が一致する場合true</returns>
    public async Task<bool> IsPreviousBusinessDayActualMatchingAsync(string userId)
    {
        // 前営業日
        var prev = await businessDayService
            .GetPreviousBusinessDay(DateTime.Today);

        var start = prev.Date;
        var end = start.AddDays(1);

        // 前営業日の勤務時間
        var workDuration = await db.TAttendance
            .Where(x => x.UserId == userId &&
                           x.Date == DateOnly.FromDateTime(start))
            .Select(x => x.WorkedDuration)
            .FirstOrDefaultAsync();

        // 前営業日の実績時間
        var actualManHour = await db.TActual
            .Where(x => x.UserId == userId &&
                           x.StartDate < end &&
                           x.EndDate >= start)
            .SumAsync(x => x.ManHour);

        return actualManHour == workDuration?.TotalHours;
    }

    /// <summary>
    /// 先週の週報提出があるか
    /// </summary>
    /// <param name="userId">ユーザーID</param>
    /// <returns>先週の週報提出がない場合false。先週の週報提出があればtrue。</returns>
    public async Task<bool> ExistsLastWeekReportAsync(string userId)
    {
        var today = DateTime.Today;

        // 今週の月曜
        var monday = today.AddDays(-(int)today.DayOfWeek + 1);
        var start = DateOnly.FromDateTime(monday.AddDays(-7));
        var end = DateOnly.FromDateTime(monday);

        // 先週の週報が存在するか
        return await db.TReport
            .AnyAsync(
                x => x.UserId == userId &&
                x.Date >= start &&
                x.Date < end &&
                x.MApprovalStatusId != null &&
                x.MApprovalStatusId != (int)ApprovalStatus.NotSubmitted
            );
    }

    /// <summary>
    /// 先月の勤務表提出があるか
    /// </summary>
    /// <param name="userId"></param>
    /// <returns>先月の勤務表提出がない場合false。先月の勤務表提出があればtrue。</returns>
    internal async Task<bool> ExistMonthlyAttendance(string userId)
    {
        // 先月
        var lastMonth = DateTime.Now.AddMonths(-1);
        return await db.TAttendanceStatus
            .AnyAsync(
                x => x.UserId == userId &&
                x.Year == lastMonth.Year &&
                x.Month == lastMonth.Month &&
                x.MApprovalStatusId != null &&
                x.MApprovalStatusId != (int)ApprovalStatus.NotSubmitted
            );
    }
}
