using System.Security.Claims;
using System.Text.Json;
using HabitTracker.Api.Data;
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
            AppDb db) =>
        {
            if (settings.ValueKind != JsonValueKind.Object)
                return Validation.Problem("settings must be a JSON object.");

            var userId = user.UserId();
            var raw = settings.GetRawText();

            var existing = await db.Settings.FindAsync(userId);
            if (existing is null)
            {
                db.Settings.Add(new UserSettings { UserId = userId, DataJson = raw });
            }
            else
            {
                existing.DataJson = raw;
            }
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        return g;
    }
}
