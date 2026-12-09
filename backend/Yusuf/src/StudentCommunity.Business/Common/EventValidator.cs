using StudentCommunity.Business.Exceptions;

namespace StudentCommunity.Business.Common;

public static class EventValidator
{
    public static (string Name, string Description, string Location, DateTime StartTime, DateTime EndTime) Validate(
        string? name,
        string? description,
        string? location,
        DateTime? startTime,
        DateTime? endTime,
        DateTime nowUtc)
    {
        var errors = new Dictionary<string, string[]>();

        var trimmedName = name?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            errors["name"] = ["Etkinlik adı zorunludur."];
        }
        else if (trimmedName.Length > 200)
        {
            errors["name"] = ["Etkinlik adı en fazla 200 karakter olabilir."];
        }

        var trimmedDescription = description?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedDescription))
        {
            errors["description"] = ["Etkinlik açıklaması zorunludur."];
        }

        var trimmedLocation = location?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedLocation))
        {
            errors["location"] = ["Etkinlik yeri zorunludur."];
        }
        else if (trimmedLocation.Length > 200)
        {
            errors["location"] = ["Etkinlik yeri en fazla 200 karakter olabilir."];
        }

        if (!startTime.HasValue)
        {
            errors["startTime"] = ["Başlangıç zamanı zorunludur."];
        }

        if (!endTime.HasValue)
        {
            errors["endTime"] = ["Bitiş zamanı zorunludur."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationFailedException(errors);
        }

        var startUtc = NormalizeUtc(startTime!.Value);
        var endUtc = NormalizeUtc(endTime!.Value);

        if (startUtc <= nowUtc)
        {
            throw new ValidationFailedException(
                "startTime",
                ErrorMessages.EventStartInPast,
                ErrorCodes.EventStartInPast);
        }

        if (endUtc <= startUtc)
        {
            throw new ValidationFailedException(
                "endTime",
                ErrorMessages.EventEndBeforeStart,
                ErrorCodes.EventEndBeforeStart);
        }

        return (trimmedName!, trimmedDescription!, trimmedLocation!, startUtc, endUtc);
    }

    public static DateTime NormalizeUtc(DateTime value) =>
        value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
}
