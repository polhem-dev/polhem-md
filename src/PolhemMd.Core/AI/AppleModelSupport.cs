using Polhem.AI.Apple;

namespace PolhemMd.AI;

/// <summary>Whether Apple's on-device model can be offered on this computer at all.</summary>
internal static class AppleModelSupport
{
    // `OperatingSystem.IsIOS` is also true on Mac Catalyst, for which Polhem.AI.Apple has no bridge.
    private static readonly Lazy<bool> s_supportedHere = new(() =>
        (OperatingSystem.IsMacOS() || (OperatingSystem.IsIOS() && !OperatingSystem.IsMacCatalyst()))
        && IsSupported(CurrentAvailability()));

    /// <summary>
    /// Whether this computer can run the model, now or once the user turns Apple Intelligence on and its model has
    /// downloaded. The hardware and the system do not change while the app runs, so the answer is worked out once.
    /// </summary>
    public static bool SupportedHere => s_supportedHere.Value;

    /// <summary>Asks the system whether the model can be used on this computer now.</summary>
    public static AppleIntelligenceAvailability CurrentAvailability()
    {
        using var client = new AppleIntelligenceChatClient();
        return client.GetAvailability();
    }

    /// <summary>
    /// Whether a computer in the given state can run the model. A system or a Mac that cannot run it rules it out; one
    /// with Apple Intelligence off, or its model still downloading, is something the user can change.
    /// </summary>
    public static bool IsSupported(AppleIntelligenceAvailability availability) =>
        availability is not (AppleIntelligenceAvailability.UnsupportedPlatform or AppleIntelligenceAvailability.DeviceNotEligible);
}
