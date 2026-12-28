namespace UniSphere.Services;

// An ephemeral destination attached only to reviewed, existing walking access points.
public sealed record CampusWalkingTarget(string Key, string Name, IReadOnlyList<int> NodeIds, int? EntranceId,
    double? VerifiedOutdoorLatitude, double? VerifiedOutdoorLongitude, string AccessMessage);
