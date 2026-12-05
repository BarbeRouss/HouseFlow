using System.Reflection;
using FluentAssertions;
using HouseFlow.API.Mcp;
using HouseFlow.ApiDocs;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace HouseFlow.UnitTests.Mcp;

/// <summary>The catalog and the tools of the MCP documentation server (#396), on a small catalog and on the real contract.</summary>
public class ApiDocsCatalogTests
{
    private const string Json = """
        {
          "baseUrl": "https://api.example.test/api/v1",
          "authentication": { "header": "X-API-Key", "description": "Cle d'API", "scopes": ["ReadOnly", "ReadWrite"] },
          "tags": [
            { "name": "Houses", "operations": [
              { "anchor": "op-get-houses", "method": "GET", "path": "/houses", "operationId": "getHouses", "requiredScope": "ReadOnly",
                "summary": { "fr": "Liste des maisons", "en": "List houses" }, "description": "Retourne les maisons de l'utilisateur.", "parameters": [], "responses": {} },
              { "anchor": "op-post-houses", "method": "POST", "path": "/houses", "operationId": "createHouse", "requiredScope": "ReadWrite",
                "summary": { "fr": "Créer une maison", "en": "Create a house" }, "parameters": [], "responses": {} }
            ] },
            { "name": "Devices", "operations": [
              { "anchor": "op-get-devices", "method": "GET", "path": "/devices", "operationId": "getDevices", "requiredScope": "ReadOnly",
                "summary": { "fr": "Appareils", "en": "List devices" }, "parameters": [], "responses": {} }
            ] }
          ]
        }
        """;

    private static ApiDocsCatalog Small() => new(Json);

    [Fact]
    public void LastPage_SerializesNextPageAsExplicitNull_WithTheMcpSerializerOptions()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(Small().List(null, 2, 2), McpJsonUtilities.DefaultOptions);

        System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("nextPage").ValueKind
            .Should().Be(System.Text.Json.JsonValueKind.Null);
    }

    [Fact]
    public void List_ReturnsTheOperationsInOrder_WithPaginationMetadata()
    {
        var page = Small().List(null, 1, 2);

        page.Items.Select(o => o.OperationId).Should().Equal("getHouses", "createHouse");
        (page.Page, page.PageSize, page.Total, page.NextPage, page.Message).Should().Be((1, 2, 3, (int?)2, (string?)null));
        Small().List(null, 2, 2).Items.Select(o => o.OperationId).Should().Equal("getDevices");
        Small().List(null, 2, 2).NextPage.Should().BeNull();
    }

    [Theory]
    [InlineData(null, null, 20, 1)]
    [InlineData(0, -5, 1, 1)]
    [InlineData(1000, 1, ApiDocsCatalog.MaxPageSize, 1)]
    public void List_ClampsPageAndPageSize(int? pageSize, int? page, int expectedSize, int expectedPage)
    {
        var result = Small().List(null, page, pageSize);

        result.PageSize.Should().Be(expectedSize);
        result.Page.Should().Be(expectedPage);
    }

    [Fact]
    public void List_FiltersByTag_IgnoringCase_AndExplainsAnUnknownTag()
    {
        Small().List("devices", null, null).Items.Select(o => o.OperationId).Should().Equal("getDevices");

        var unknown = Small().List("Nope", null, null);

        unknown.Items.Should().BeEmpty();
        unknown.Message.Should().Contain("No tag 'Nope'").And.Contain("Houses, Devices");
    }

    [Fact]
    public void List_BeyondTheLastPage_IsEmptyWithAMessage()
    {
        var page = Small().List(null, 9, 2);

        page.Items.Should().BeEmpty();
        page.NextPage.Should().BeNull();
        page.Message.Should().Contain("beyond the last page (2)");
    }

    [Fact]
    public void Get_ReturnsTheFullOperation_WithScopeAndUrl_NotTheAnchor()
    {
        var operation = Small().Get("createHouse")!;

        operation["requiredScope"]!.GetValue<string>().Should().Be("ReadWrite");
        operation["url"]!.GetValue<string>().Should().Be("https://api.example.test/api/v1/houses");
        operation["tag"]!.GetValue<string>().Should().Be("Houses");
        operation["summary"]!["en"]!.GetValue<string>().Should().Be("Create a house");
        operation.ContainsKey("anchor").Should().BeFalse();
        Small().Get("unknown").Should().BeNull();
        Small().Get(null).Should().BeNull();
    }

    [Theory]
    [InlineData("MAISON", "getHouses", "createHouse")]       // case
    [InlineData("creer", "createHouse")]                      // accent
    [InlineData("créer maison", "createHouse")]               // every word, any order of fields
    [InlineData("/devices", "getDevices")]                    // path
    [InlineData("utilisateur", "getHouses")]                  // description
    [InlineData("post", "createHouse")]                       // method
    [InlineData("list", "getHouses", "getDevices")]           // english summary
    public void Search_MatchesEveryWord_CaseAndAccentInsensitive(string query, params string[] expected) =>
        Small().Search(query, null, null).Items.Select(o => o.OperationId).Should().Equal(expected);

    [Fact]
    public void Search_WithNoMatch_IsAnEmptyListWithAMessage()
    {
        var result = Small().Search(" zzz ", null, null);

        result.Items.Should().BeEmpty();
        result.Total.Should().Be(0);
        result.Message.Should().Be("No operation matches 'zzz'.");
    }

    [Fact]
    public void Tools_RefuseABlankOrTooLongQuery_AndAnUnknownOperation_WithAClearError()
    {
        var tools = new ApiDocsTools(Small());

        ((Action)(() => tools.SearchDocumentation("  "))).Should().Throw<McpException>().WithMessage("'query' is required*");
        ((Action)(() => tools.SearchDocumentation(new string('a', 201)))).Should().Throw<McpException>().WithMessage("*too long*");
        ((Action)(() => tools.GetOperation("nope"))).Should().Throw<McpException>()
            .WithMessage("Operation 'nope' not found. Use list_operations or search_documentation*");
        tools.GetAuthenticationGuide().Should().BeEquivalentTo(new { BaseUrl = "https://api.example.test/api/v1" }, o => o.ExcludingMissingMembers());
    }

    [Fact]
    public void ToolNames_AreTheDeclaredOnes_AllReadOnly_AndNotThoseOfTheDataServer()
    {
        var declared = typeof(ApiDocsTools).GetMethods()
            .Select(m => m.GetCustomAttribute<McpServerToolAttribute>()).Where(a => a is not null).Select(a => a!).ToList();

        declared.Select(a => a.Name).Should().BeEquivalentTo(ApiDocsTools.ToolNames).And.HaveCount(4);
        declared.Should().OnlyContain(a => a.ReadOnly && !a.Destructive && !string.IsNullOrWhiteSpace(a.Title));
        var dataTools = typeof(HouseFlowTools).GetMethods()
            .Select(m => m.GetCustomAttribute<McpServerToolAttribute>()).Where(a => a is not null).Select(a => a!.Name!);
        dataTools.Should().NotIntersectWith(ApiDocsTools.ToolNames);
    }

    // ------------------------------------------------------------------ the real contract

    private static string RealReferenceJson(out string specPath)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "specs", "openapi.yaml"))) dir = dir.Parent;
        dir.Should().NotBeNull();
        specPath = Path.Combine(dir!.FullName, "specs", "openapi.yaml");

        var output = Path.Combine(Path.GetTempPath(), "houseflow-apidocs-" + Guid.NewGuid().ToString("N"));
        try
        {
            ApiDocsGenerator.Generate(specPath, output);
            return File.ReadAllText(Path.Combine(output, ApiDocsGenerator.ReferenceFileName));
        }
        finally
        {
            if (Directory.Exists(output)) Directory.Delete(output, recursive: true);
        }
    }

    [Fact]
    public void RealContract_LoadsThroughTheCatalog_WithEveryApiKeyOperationAndNoOther()
    {
        var catalog = new ApiDocsCatalog(RealReferenceJson(out var specPath));

        var spec = ApiDocsGenerator.Load(File.ReadAllText(specPath));
        var expected = ApiDocsGenerator.Select(spec).Select(o => o.Operation["operationId"]!.GetValue<string>()).ToList();
        var listed = catalog.List(null, 1, ApiDocsCatalog.MaxPageSize).Items.Select(o => o.OperationId).ToList();

        catalog.Count.Should().Be(expected.Count);
        listed.Should().BeSubsetOf(expected);
        expected.Should().OnlyContain(id => catalog.Get(id) != null);
        catalog.Get("getMe").Should().BeNull("an operation that refuses API keys is not documented");
        catalog.Authentication["header"]!.GetValue<string>().Should().Be("X-API-Key");
        catalog.Authentication["description"]!.GetValue<string>().Should().Contain("hf_");
        catalog.BaseUrl.Should().StartWith("https://");
    }
}
