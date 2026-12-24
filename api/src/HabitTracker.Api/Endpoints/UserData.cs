using System.Globalization;
using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HabitTracker.Api.Endpoints;

/// <summary>Small queries and mappings shared by the endpoint groups.</summary>
internal static class UserData
{
    public static Task<string?> TimeZoneOfAsync(this AppDb db, string userId) =>
        db.Settings.Where(s => s.UserId == userId).Select(s => s.TimeZone).FirstOrDefaultAsync();

    public static HabitDto ToDto(this Habit h) =>
        new(h.Id, h.Emoji, h.Name, WeekSchedule.ToDays(h.Days), h.Order, h.ArchivedAt, h.ReminderTime?.ToString("HH:mm", CultureInfo.InvariantCulture));
}
