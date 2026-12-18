using FluentAssertions;
using HouseFlow.ApiDocs;
using HouseFlow.Web.Features.Developers;

namespace HouseFlow.UnitTests.ApiDocs;

/// <summary>
/// The page's model (<see cref="ApiReference"/>) reads what the generator writes: the real contract is digested,
/// serialized exactly as the build writes it and parsed back, so a change of format on one side breaks here.
/// </summary>
public class ApiReferenceModelTests
{
    private static ApiReference RealReference()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "specs", "openapi.yaml"))) dir = dir.Parent;
        dir.Should().NotBeNull();

        var output = Path.Combine(Path.GetTempPath(), "houseflow-apidocs-" + Guid.NewGuid().ToString("N"));
        try
        {
            ApiDocsGenerator.Generate(Path.Combine(dir!.FullName, "specs", "openapi.yaml"), output);
            File.Exists(Path.Combine(output, ApiDocsGenerator.ContractFileName)).Should().BeTrue();
            return ApiReference.Parse(File.ReadAllText(Path.Combine(output, ApiDocsGenerator.ReferenceFileName)));
        }
        finally
        {
            if (Directory.Exists(output)) Directory.Delete(output, recursive: true);
        }
    }

    [Fact]
    public void GeneratedReference_IsReadByThePageModel()
    {
        var reference = RealReference();

        reference.BaseUrl.Should().StartWith("https://").And.NotContain("localhost");
        var operations = reference.Tags.SelectMany(t => t.Operations).ToList();
        operations.Should().NotBeEmpty();
        operations.Select(o => o.Anchor).Should().OnlyHaveUniqueItems().And.OnlyContain(a => a.StartsWith("op-"));
        operations.Should().OnlyContain(o => o.Summary.Fr != "" && o.Summary.En != "" && o.Method == o.Method.ToUpperInvariant());

        var list = operations.Single(o => o.Anchor == "op-get-houses");
        list.SummaryFor("en").Should().Be(list.Summary.En);
        list.SummaryFor("fr").Should().Be(list.Summary.Fr);
        list.Responses.Should().ContainKey("200");
        list.Responses["200"].Schema.Should().NotBeNull();

        var create = operations.Single(o => o.Anchor == "op-post-houses");
        create.RequestBody.Should().NotBeNull();
        create.RequestBody!.Schema!.Properties.Should().NotBeNullOrEmpty();

        operations.SelectMany(o => o.Parameters).Should().OnlyContain(p => p.In == "path" || p.In == "query" || p.In == "header" || p.In == "cookie");
        // The shared ProblemDetails responses of components/responses are resolved into the operations.
        var notFound = operations.Single(o => o.Anchor == "op-get-houses-houseid").Responses["404"];
        notFound.ContentType.Should().Be("application/problem+json");
        notFound.Schema!.Properties.Should().ContainKey("code");
    }

    [Fact]
    public void TypeLabel_ReadsLikeTheReferenceTable()
    {
        new ApiSchemaDoc { Type = "string", Format = "uuid" }.TypeLabel().Should().Be("string (uuid)");
        new ApiSchemaDoc { Type = "integer", Nullable = true }.TypeLabel().Should().Be("integer?");
        new ApiSchemaDoc { Type = "array", Items = new ApiSchemaDoc { Name = "House", Type = "object" } }.TypeLabel().Should().Be("House[]");
        new ApiSchemaDoc { Ref = "ScheduleMode" }.TypeLabel().Should().Be("ScheduleMode");
        new ApiSchemaDoc { Type = "object", AdditionalProperties = new ApiSchemaDoc { Type = "string" } }.TypeLabel().Should().Be("map<string, string>");
        new ApiSchemaDoc { Properties = [] }.TypeLabel().Should().Be("object");
    }
}
