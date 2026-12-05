using Polhem.AI.Apple;
using PolhemMd.Localization;

namespace PolhemMd.AI;

/// <summary>What the user is told about Apple's on-device model: whether it can be used, and why a request failed.</summary>
internal static class AppleModelMessages
{
    /// <summary>Asks the system whether the model can be used on this computer.</summary>
    public static AppleIntelligenceAvailability CurrentAvailability()
    {
        using var client = new AppleIntelligenceChatClient();
        return client.GetAvailability();
    }

    /// <summary>Says whether the model can be used, and if not, why and what to do about it.</summary>
    public static string Availability(AppleIntelligenceAvailability availability) => Loc.T(availability switch
    {
        AppleIntelligenceAvailability.Available => nameof(Strings.Apple_Ready),
        AppleIntelligenceAvailability.UnsupportedPlatform => nameof(Strings.Apple_UnsupportedPlatform),
        AppleIntelligenceAvailability.DeviceNotEligible => nameof(Strings.Apple_DeviceNotEligible),
        AppleIntelligenceAvailability.AppleIntelligenceNotEnabled => nameof(Strings.Apple_NotEnabled),
        AppleIntelligenceAvailability.ModelNotReady => nameof(Strings.Apple_ModelNotReady),
        _ => nameof(Strings.Apple_Unavailable),
    });

    /// <summary>
    /// Says why a request failed. A request the model was unavailable for gives the reason
    /// <paramref name="availability"/> reports, which is only asked for then.
    /// </summary>
    public static string Error(AppleIntelligenceException exception, Func<AppleIntelligenceAvailability> availability) => exception.Kind switch
    {
        AppleIntelligenceErrorKind.Unavailable => Availability(availability()),
        AppleIntelligenceErrorKind.ContextSizeExceeded => Loc.T(nameof(Strings.Apple_ContextExceeded)),
        AppleIntelligenceErrorKind.GuardrailViolation => Loc.T(nameof(Strings.Apple_Guardrail)),
        AppleIntelligenceErrorKind.UnsupportedLanguage => Loc.T(nameof(Strings.Apple_UnsupportedLanguage)),
        AppleIntelligenceErrorKind.RateLimited => Loc.T(nameof(Strings.Apple_RateLimited)),
        AppleIntelligenceErrorKind.Refusal => Loc.T(nameof(Strings.Apple_Refusal)),
        _ => Loc.F(nameof(Strings.Apple_Failed), exception.Message),
    };
}
