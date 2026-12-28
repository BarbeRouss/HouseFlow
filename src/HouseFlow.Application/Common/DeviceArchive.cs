using HouseFlow.Core.Entities;

namespace HouseFlow.Application.Common;

/// <summary>
/// An archived device is read-only: its history stays, but nothing can be added to or changed in it until it is
/// unarchived (or deleted). The one place that rule is written.
/// </summary>
public static class DeviceArchive
{
    /// <summary>Throws a 409 <see cref="ErrorCodes.DeviceArchived"/> when the device is archived. Call it after the access check.</summary>
    public static void EnsureNotArchived(Device device)
    {
        if (device.IsArchived)
            throw new ConflictException(ErrorCodes.DeviceArchived, "The device is archived: unarchive it first");
    }
}
