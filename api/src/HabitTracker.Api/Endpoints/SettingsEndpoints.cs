using System.Security.Claims;
using System.Text.Json;
using HabitTracker.Api.Data;
using HabitTracker.Api.Domain;
using HabitTracker.Api.Dtos;
using HabitTracker.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace HabitTracker.Api.Endpoints;

public static class SettingsEndpoints
{
    public static RouteGroupBuilder MapSettingsEndpoints(this RouteGroupBuilder g)
    {
        g.MapPut("/settings", async (
            ClaimsPrincipal user,
            [FromBody] JsonElement settings,
            AppDb db,
            UserClock clock) =>
        {
            if (settings.ValueKind != JsonValueKind.Object)
                return Validation.Problem("settings must be a JSON object.");

            var row = await GetOrAddAsync(db, user.UserId());
            var before = ReminderPlan.Read(row.DataJson);
            row.DataJson = settings.GetRawText();
            var after = ReminderPlan.Read(row.DataJson);
            if (after.Enabled && after != before)
                row.LastReminderDate = after.HandledAfterChange(clock.LocalNow(row.TimeZone));
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // The app sends the browser's time zone, e.g. { "timeZone": "Asia/Kolkata" }.
        g.MapPut("/settings/time-zone", async (
            ClaimsPrincipal user,
            [FromBody] SetTimeZoneRequest? req,
            AppDb db,
            UserClock clock) =>
        {
            if (!UserClock.IsValidTimeZone(req?.TimeZone))
                return Validation.Problem("timeZone must be a known IANA time zone, e.g. \"Asia/Kolkata\".");

            var row = await GetOrAddAsync(db, user.UserId());
            var timeZone = UserClock.CurrentName(req!.TimeZone!);
            if (row.TimeZone != timeZone)
            {
                // The reminder time now means another moment, so plan today's reminder again.
                row.TimeZone = timeZone;
                var plan = ReminderPlan.Read(row.DataJson);
                if (plan.Enabled)
                    row.LastReminderDate = plan.HandledAfterChange(clock.LocalNow(timeZone));
            }
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        return g;
    }

    private static async Task<UserSettings> GetOrAddAsync(AppDb db, string userId)
    {
        var row = await db.Settings.FindAsync(userId);
        if (row is null)
        {
            row = new UserSettings { UserId = userId };
            db.Settings.Add(row);
        }
        return row;
    }
}
