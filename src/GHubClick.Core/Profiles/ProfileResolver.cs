using System;
using System.Collections.Generic;
using System.Linq;

namespace GHubClick.Core.Profiles;

public enum ProfileReason
{
    Manuel,
    Application,
    Planification,
}

public sealed record ProfileDecision(string? ProfileId, ProfileReason Reason, string Detail);

/// <summary>
/// Détermine le profil à appliquer. Priorité : application au premier plan associée à un profil,
/// puis plage horaire active, puis profil choisi manuellement.
/// </summary>
public static class ProfileResolver
{
    public static ProfileDecision Resolve(
        IReadOnlyList<Profile> profiles,
        AppSettings settings,
        string? foregroundExecutable,
        DateTime localNow,
        string? manualProfileId)
    {
        if (settings.AutoSwitchByApplication && !string.IsNullOrWhiteSpace(foregroundExecutable))
        {
            var exe = Profile.NormalizeExecutable(foregroundExecutable);
            var match = profiles
                .Where(p => p.Applications.Contains(exe, StringComparer.OrdinalIgnoreCase))
                .OrderByDescending(p => p.IsFavorite)
                .FirstOrDefault();
            if (match != null) return new ProfileDecision(match.Id, ProfileReason.Application, exe);
        }

        if (settings.ScheduleEnabled)
        {
            foreach (var entry in settings.Schedule)
            {
                if (!entry.IsActive(localNow)) continue;
                if (profiles.Any(p => p.Id == entry.ProfileId))
                    return new ProfileDecision(entry.ProfileId, ProfileReason.Planification, $"{entry.Start}–{entry.End}");
            }
        }

        var manual = profiles.FirstOrDefault(p => p.Id == manualProfileId) ?? profiles.FirstOrDefault();
        return new ProfileDecision(manual?.Id, ProfileReason.Manuel, "");
    }
}
