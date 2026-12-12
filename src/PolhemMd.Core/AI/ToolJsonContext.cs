using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;

namespace PolhemMd.AI;

/// <summary>
/// The types the app's own tools take, for <see cref="AIFunctionFactory"/>. A trimmed build, such as the browser's,
/// turns off reflection-based JSON, and the defaults of <see cref="AIJsonUtilities"/> know only the types of
/// Microsoft.Extensions.AI.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ProposedEdit[]))]
internal sealed partial class ToolJsonContext : JsonSerializerContext
{
    /// <summary>The defaults of <see cref="AIJsonUtilities"/>, with the types of this context first.</summary>
    /// <remarks>Made when first asked for: an initializer could run before the generated <c>Default</c> is set.</remarks>
    public static JsonSerializerOptions ToolOptions => field ??= CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(AIJsonUtilities.DefaultOptions);
        options.TypeInfoResolverChain.Insert(0, Default);
        options.MakeReadOnly();
        return options;
    }
}
