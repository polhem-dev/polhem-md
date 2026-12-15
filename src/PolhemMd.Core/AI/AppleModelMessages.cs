using Microsoft.Extensions.AI;
using Polhem.AI.Apple;
using PolhemMd.Localization;

namespace PolhemMd.AI;

/// <summary>What the user is told about Apple's on-device model: whether it can be used, and why a request failed.</summary>
internal static class AppleModelMessages
{
    /// <summary>Says whether the model can be used, and if not, why and what to do about it.</summary>
    public static string Availability(AppleIntelligenceAvailability availability) => Loc.T(availability switch
    {
        AppleIntelligenceAvailability.Available => OnIos ? nameof(Strings.Apple_Ready_iOS) : nameof(Strings.Apple_Ready),
        AppleIntelligenceAvailability.UnsupportedPlatform =>
            OnIos ? nameof(Strings.Apple_UnsupportedPlatform_iOS) : nameof(Strings.Apple_UnsupportedPlatform),
        AppleIntelligenceAvailability.DeviceNotEligible =>
            OnIos ? nameof(Strings.Apple_DeviceNotEligible_iOS) : nameof(Strings.Apple_DeviceNotEligible),
        AppleIntelligenceAvailability.AppleIntelligenceNotEnabled =>
            OnIos ? nameof(Strings.Apple_NotEnabled_iOS) : nameof(Strings.Apple_NotEnabled),
        AppleIntelligenceAvailability.ModelNotReady => nameof(Strings.Apple_ModelNotReady),
        _ => nameof(Strings.Apple_Unavailable),
    });

    // The messages name the device, its system and where its settings are, which differ between a Mac and an iPhone
    // or iPad.
    private static bool OnIos => OperatingSystem.IsIOS() && !OperatingSystem.IsMacCatalyst();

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
        AppleIntelligenceErrorKind.StreamRevised => Loc.T(nameof(Strings.Apple_StreamRevised)),
        _ => Loc.F(nameof(Strings.Apple_Failed), exception.Message),
    };

    /// <summary>
    /// Says why the model was not sent a conversation, from the files in it: one the model cannot read, such as a PDF
    /// attached while another model was in use, or a picture where it reads none. The files stay in the conversation,
    /// so the message says how to go on without them. Anything else keeps the client's own words.
    /// </summary>
    public static string Unsupported(NotSupportedException exception, IEnumerable<ChatMessage> messages)
    {
        var files = messages.Where(m => m.Role == ChatRole.User).SelectMany(m => m.Contents).OfType<DataContent>().ToList();
        if (files.Exists(f => !f.HasTopLevelMediaType("image") && !IsText(f.MediaType)))
        {
            return Loc.T(nameof(Strings.Apple_FileNotSupported));
        }
        if (!files.Exists(f => f.HasTopLevelMediaType("image")))
        {
            return Loc.F(nameof(Strings.Apple_Failed), exception.Message);
        }
        return Loc.T(OnIos ? nameof(Strings.Apple_PicturesNotSupported_iOS) : nameof(Strings.Apple_PicturesNotSupported));
    }

    // The types the on-device client reads as text.
    private static bool IsText(string mediaType) =>
        mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
        || mediaType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase);
}
