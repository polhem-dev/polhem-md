using System.Text.Json;
using Microsoft.Extensions.AI;
using PolhemMd.AI;

namespace PolhemMd.UnitTests.AI;

public sealed class ProposedEditTests
{
    [Fact(DisplayName = "The propose_edits tool's schema requires both members of each edit")]
    public void SchemaRequiresBothMembers()
    {
        var tool = AIFunctionFactory.Create((ProposedEdit[] edits) => edits.Length, AssistantInstructions.ProposeEditsToolName);

        var items = tool.JsonSchema.GetProperty("properties").GetProperty("edits").GetProperty("items");
        var required = items.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToList();

        Assert.Equal(JsonValueKind.Object, items.GetProperty("properties").ValueKind);
        Assert.Contains("original", required);
        Assert.Contains("replacement", required);
    }
}
