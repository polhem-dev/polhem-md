using PolhemMd.Documents;

namespace PolhemMd.UnitTests.Documents;

public sealed class WorkflowBadgeTests
{
    [Theory(DisplayName = "A GitHub workflow badge is read from Shields.io for the same workflow, branch and event")]
    [InlineData(
        "https://github.com/polhem-dev/polhem-chat/actions/workflows/build-ci.yml/badge.svg",
        "https://img.shields.io/github/actions/workflow/status/polhem-dev/polhem-chat/build-ci.yml?label=build-ci")]
    [InlineData(
        "https://GitHub.com/o/r/actions/workflows/ci.yaml/badge.svg?branch=release%2F1.0&event=push",
        "https://img.shields.io/github/actions/workflow/status/o/r/ci.yaml?label=ci&branch=release%2F1.0&event=push")]
    [InlineData(
        "https://github.com/o/r/actions/workflows/ci.yml/badge.svg?event=&other=1&branch=a+b",
        "https://img.shields.io/github/actions/workflow/status/o/r/ci.yml?label=ci&branch=a%20b")]
    public void ReadableAddress(string source, string expected)
    {
        Assert.Equal(expected, WorkflowBadge.ReadableAddress(new Uri(source))?.AbsoluteUri);
    }

    [Theory(DisplayName = "Any other address is not a workflow badge")]
    [InlineData("http://github.com/o/r/actions/workflows/ci.yml/badge.svg")]
    [InlineData("https://github.com:8443/o/r/actions/workflows/ci.yml/badge.svg")]
    [InlineData("https://user@github.com/o/r/actions/workflows/ci.yml/badge.svg")]
    [InlineData("https://example.com/o/r/actions/workflows/ci.yml/badge.svg")]
    [InlineData("https://github.com/o/r/workflows/CI/badge.svg")]
    [InlineData("https://github.com/o/r/actions/workflows/ci.yml")]
    [InlineData("https://github.com/o/r/actions/workflows/a%2Fb.yml/badge.svg")]
    [InlineData("https://github.com/o/r/actions/workflows/ci.yml/extra/badge.svg")]
    [InlineData("https://sonarcloud.io/api/project_badges/measure?project=p&metric=bugs")]
    public void OtherAddresses(string source)
    {
        Assert.Null(WorkflowBadge.ReadableAddress(new Uri(source)));
    }
}
