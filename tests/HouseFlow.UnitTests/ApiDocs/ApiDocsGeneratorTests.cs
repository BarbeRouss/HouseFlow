using System.Text.Json.Nodes;
using FluentAssertions;
using HouseFlow.ApiDocs;

namespace HouseFlow.UnitTests.ApiDocs;

/// <summary>Public API documentation generator (#399): selection, pruning, digest, anchors. Uses a small fixture, not the real contract.</summary>
public class ApiDocsGeneratorTests
{
    private const string Fixture = """
        openapi: 3.0.3
        info: { title: Fixture API, version: 2.3.4 }
        servers:
          - url: http://localhost:5203/api/v1
          - url: https://api.example.test/api/v1
        tags:
          - { name: Houses, description: Les maisons }
          - { name: Auth, description: Auth }
          - { name: Users, description: Users }
        paths:
          /houses:
            get:
              operationId: getHouses
              summary: Liste des maisons
              x-summary-en: List houses
              tags: [Houses]
              security: [ { bearerAuth: [] }, { ApiKeyAuth: [] } ]
              responses:
                '200':
                  description: OK
                  content:
                    application/json:
                      schema: { $ref: '#/components/schemas/HouseList' }
                '401': { $ref: '#/components/responses/Unauthorized' }
            post:
              operationId: createHouse
              summary: Créer une maison
              x-summary-en: Create a house
              tags: [Houses]
              security: [ { bearerAuth: [] }, { ApiKeyAuth: [] } ]
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: '#/components/schemas/CreateHouse' }
              responses:
                '201': { description: Créée }
          /houses/{houseId}:
            parameters:
              - { $ref: '#/components/parameters/houseId' }
            get:
              operationId: getHouse
              summary: Détail
              x-summary-en: House details
              tags: [Houses]
              security: [ { ApiKeyAuth: [] } ]
              parameters:
                - { name: verbose, in: query, schema: { type: boolean } }
              responses:
                '200':
                  description: OK
                  content:
                    application/json:
                      schema: { $ref: '#/components/schemas/House' }
          /auth/logout:
            post:
              operationId: logout
              summary: Déconnexion
              x-summary-en: Log out
              x-houseflow-public: false
              tags: [Auth]
              security: [ { bearerAuth: [] }, { ApiKeyAuth: [] } ]
              responses:
                '200': { description: OK }
          /users/me:
            get:
              operationId: getMe
              summary: Mon profil
              x-summary-en: My profile
              tags: [Users]
              security: [ { bearerAuth: [] } ]
              responses:
                '200':
                  description: OK
                  content:
                    application/json:
                      schema: { $ref: '#/components/schemas/Profile' }
        components:
          securitySchemes:
            bearerAuth: { type: http, scheme: bearer }
            ApiKeyAuth: { type: apiKey, in: header, name: X-API-Key, description: Cle d'API (hf_...) }
          parameters:
            houseId:
              name: houseId
              in: path
              required: true
              description: ID de la maison
              schema: { type: string, format: uuid }
          responses:
            Unauthorized:
              description: Non authentifié
              content:
                application/problem+json:
                  schema: { $ref: '#/components/schemas/ErrorResponse' }
          schemas:
            ErrorResponse:
              type: object
              properties:
                code: { type: string }
            HouseList:
              type: object
              properties:
                houses:
                  type: array
                  items: { $ref: '#/components/schemas/House' }
            CreateHouse:
              type: object
              required: [name]
              properties:
                name: { type: string }
            Base:
              type: object
              required: [id]
              properties:
                id: { type: string, format: uuid }
            House:
              allOf:
                - $ref: '#/components/schemas/Base'
                - type: object
                  required: [name]
                  properties:
                    name: { type: string }
                    parent: { $ref: '#/components/schemas/House' }
                    deep: { $ref: '#/components/schemas/Level1' }
            Level1:
              type: object
              properties:
                next: { $ref: '#/components/schemas/Level2' }
            Level2:
              type: object
              properties:
                next: { $ref: '#/components/schemas/Level3' }
            Level3:
              type: object
              properties:
                value: { type: string }
            Profile:
              type: object
              properties:
                email: { type: string }
        """;

    private static JsonObject Spec(string? yaml = null) => ApiDocsGenerator.Load(yaml ?? Fixture);

    private static string[] Labels(IEnumerable<SelectedOperation> ops) => ops.Select(o => o.Label).ToArray();

    // ------------------------------------------------------------------ selection

    [Fact]
    public void Select_KeepsApiKeyOperations_DropsHiddenAndJwtOnly()
    {
        var selected = ApiDocsGenerator.Select(Spec());

        Labels(selected).Should().Equal("GET /houses", "POST /houses", "GET /houses/{houseId}");
    }

    [Fact]
    public void Select_FailsWhenNoOperationAcceptsAKey()
    {
        var yaml = Fixture.Replace("ApiKeyAuth: []", "bearerAuth: []");

        var act = () => ApiDocsGenerator.Select(Spec(yaml));

        act.Should().Throw<ApiDocsException>().WithMessage("*No operation accepts an API key*");
    }

    [Fact]
    public void Select_FailsWhenASelectedOperationHasNoEnglishTitle_NamingIt()
    {
        var yaml = Fixture.Replace("      x-summary-en: Create a house\n", "");

        var act = () => ApiDocsGenerator.Select(Spec(yaml));

        act.Should().Throw<ApiDocsException>().WithMessage("*x-summary-en*POST /houses*");
    }

    [Fact]
    public void Select_IgnoresMissingEnglishTitleOnOperationsThatAreNotDocumented()
    {
        var yaml = Fixture.Replace("      x-summary-en: My profile\n", "").Replace("      x-summary-en: Log out\n", "");

        Labels(ApiDocsGenerator.Select(Spec(yaml))).Should().HaveCount(3);
    }

    // ------------------------------------------------------------------ contract

    [Fact]
    public void Prune_KeepsOnlySelectedPathsAndReachableComponents_WithApiKeyAuthOnly()
    {
        var spec = Spec();

        var contract = ApiDocsGenerator.Prune(spec, ApiDocsGenerator.Select(spec));

        contract["paths"]!.AsObject().Select(p => p.Key).Should().Equal("/houses", "/houses/{houseId}");
        contract["paths"]!["/houses"]!.AsObject().Select(p => p.Key).Should().BeEquivalentTo("get", "post");
        contract["components"]!["schemas"]!.AsObject().Select(p => p.Key)
            .Should().BeEquivalentTo("CreateHouse", "ErrorResponse", "House", "HouseList", "Base", "Level1", "Level2", "Level3")
            .And.NotContain("Profile");
        contract["components"]!["parameters"]!.AsObject().Select(p => p.Key).Should().Equal("houseId");
        contract["components"]!["responses"]!.AsObject().Select(p => p.Key).Should().Equal("Unauthorized");
        contract["components"]!["securitySchemes"]!.AsObject().Select(p => p.Key).Should().Equal("ApiKeyAuth");
        contract["security"]!.ToJsonString().Should().Be("""[{"ApiKeyAuth":[]}]""");
        contract["paths"]!["/houses"]!["get"]!["security"]!.ToJsonString().Should().Be("""[{"ApiKeyAuth":[]}]""");
        contract["tags"]!.AsArray().Select(t => t!["name"]!.GetValue<string>()).Should().Equal("Houses");
        contract.ToJsonString().Should().NotContain("x-houseflow-public").And.Contain("x-summary-en");
    }

    [Fact]
    public void Prune_ListsTheProductionServerOnly()
    {
        var spec = Spec();

        var servers = ApiDocsGenerator.Prune(spec, ApiDocsGenerator.Select(spec))["servers"]!.AsArray();

        servers.Should().ContainSingle().Which!["url"]!.GetValue<string>().Should().Be("https://api.example.test/api/v1");
    }

    [Fact]
    public void ProductionServer_FailsWithoutAnHttpsNonLocalServer()
    {
        var yaml = Fixture.Replace("https://api.example.test/api/v1", "https://localhost:5001/api/v1");

        var act = () => ApiDocsGenerator.ProductionServer(Spec(yaml));

        act.Should().Throw<ApiDocsException>();
    }

    // ------------------------------------------------------------------ digest

    [Fact]
    public void Digest_CarriesTheAuthenticationGuide_AndTheScopeEachOperationNeeds()
    {
        var spec = Spec();

        var digest = ApiDocsGenerator.Digest(spec, ApiDocsGenerator.Select(spec));

        var authentication = digest["authentication"]!;
        authentication["header"]!.GetValue<string>().Should().Be("X-API-Key");
        authentication["description"]!.GetValue<string>().Should().Be("Cle d'API (hf_...)");
        authentication["scopes"]!.AsArray().Select(s => s!.GetValue<string>()).Should().Equal("ReadOnly", "ReadWrite");
        digest["tags"]![0]!["operations"]!.AsArray()
            .Select(o => (o!["operationId"]!.GetValue<string>(), o["requiredScope"]!.GetValue<string>()))
            .Should().Equal(("getHouses", "ReadOnly"), ("createHouse", "ReadWrite"), ("getHouse", "ReadOnly"));
    }

    [Fact]
    public void Digest_GroupsByTag_WithSummariesAnchorsAndMergedParameters()
    {
        var spec = Spec();

        var digest = ApiDocsGenerator.Digest(spec, ApiDocsGenerator.Select(spec));

        digest["baseUrl"]!.GetValue<string>().Should().Be("https://api.example.test/api/v1");
        digest["generatedFrom"]!.GetValue<string>().Should().Be("2.3.4");
        var tags = digest["tags"]!.AsArray();
        tags.Should().ContainSingle();
        tags[0]!["name"]!.GetValue<string>().Should().Be("Houses");
        var operations = tags[0]!["operations"]!.AsArray();
        operations.Select(o => o!["anchor"]!.GetValue<string>())
            .Should().Equal("op-get-houses", "op-post-houses", "op-get-houses-houseid");

        var details = operations[2]!;
        details["method"]!.GetValue<string>().Should().Be("GET");
        details["summary"]!["fr"]!.GetValue<string>().Should().Be("Détail");
        details["summary"]!["en"]!.GetValue<string>().Should().Be("House details");
        var parameters = details["parameters"]!.AsArray();
        parameters.Select(p => p!["name"]!.GetValue<string>()).Should().Equal("houseId", "verbose"); // path-level $ref + operation-level
        parameters[0]!["required"]!.GetValue<bool>().Should().BeTrue();
        parameters[0]!["in"]!.GetValue<string>().Should().Be("path");
        parameters[1]!["required"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public void Digest_InlinesRequestAndResponseSchemas_AndResolvesSharedResponses()
    {
        var spec = Spec();

        var operations = ApiDocsGenerator.Digest(spec, ApiDocsGenerator.Select(spec))["tags"]![0]!["operations"]!.AsArray();

        var create = operations[1]!;
        create["requestBody"]!["contentType"]!.GetValue<string>().Should().Be("application/json");
        create["requestBody"]!["required"]!.GetValue<bool>().Should().BeTrue();
        create["requestBody"]!["schema"]!["name"]!.GetValue<string>().Should().Be("CreateHouse");
        create["requestBody"]!["schema"]!["properties"]!["name"]!["type"]!.GetValue<string>().Should().Be("string");
        create["requestBody"]!["schema"]!["required"]!.AsArray().Select(r => r!.GetValue<string>()).Should().Equal("name");
        create["responses"]!["201"]!["description"]!.GetValue<string>().Should().Be("Créée");
        create["responses"]!.AsObject().ContainsKey("201").Should().BeTrue();

        var list = operations[0]!;
        list["responses"]!["401"]!["contentType"]!.GetValue<string>().Should().Be("application/problem+json"); // components/responses followed
        list["responses"]!["401"]!["schema"]!["properties"]!["code"]!["type"]!.GetValue<string>().Should().Be("string");
        list["responses"]!["200"]!["schema"]!["properties"]!["houses"]!["items"]!["name"]!.GetValue<string>().Should().Be("House");
    }

    [Fact]
    public void Digest_MergesAllOf_CutsCyclesAndDepth()
    {
        var spec = Spec();

        var house = ApiDocsGenerator.Digest(spec, ApiDocsGenerator.Select(spec))["tags"]![0]!["operations"]![2]!["responses"]!["200"]!["schema"]!;

        house["name"]!.GetValue<string>().Should().Be("House");
        house["properties"]!.AsObject().Select(p => p.Key).Should().BeEquivalentTo("id", "name", "parent", "deep"); // Base + own
        house["required"]!.AsArray().Select(r => r!.GetValue<string>()).Should().BeEquivalentTo("id", "name");
        house["properties"]!["parent"]!.ToJsonString().Should().Be("""{"ref":"House"}"""); // cycle
        // House (1) > Level1 (2) > Level2 (3) > Level3 would be the 4th expansion: cut.
        var level2 = house["properties"]!["deep"]!["properties"]!["next"]!;
        level2["name"]!.GetValue<string>().Should().Be("Level2");
        level2["properties"]!["next"]!.ToJsonString().Should().Be("""{"ref":"Level3"}""");
    }

    [Fact]
    public void Digest_OmitsEmptyValues()
    {
        var spec = Spec();

        ApiDocsGenerator.Digest(spec, ApiDocsGenerator.Select(spec)).ToJsonString().Should().NotContain("null");
    }

    // ------------------------------------------------------------------ anchors (public contract: deep links, MCP doc server)

    [Theory]
    [InlineData("get", "/houses", "op-get-houses")]
    [InlineData("GET", "/houses/{houseId}/devices", "op-get-houses-houseid-devices")]
    [InlineData("post", "/houses/{houseId}/devices", "op-post-houses-houseid-devices")]
    [InlineData("delete", "/users/api-keys/{id}", "op-delete-users-api-keys-id")]
    [InlineData("get", "/invitations/{token}/accept", "op-get-invitations-token-accept")]
    [InlineData("put", "/a//b_c.d/", "op-put-a-b-c-d")]
    public void Anchor_FollowsTheDocumentedSlugRule(string method, string path, string expected) =>
        ApiDocsGenerator.Anchor(method, path).Should().Be(expected);

    // ------------------------------------------------------------------ the real contract

    [Fact]
    public void RealContract_GeneratesBothArtifacts_WithUniqueAnchors()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "specs", "openapi.yaml"))) dir = dir.Parent;
        dir.Should().NotBeNull("specs/openapi.yaml must be found by walking up from the test binaries");

        var spec = ApiDocsGenerator.Load(File.ReadAllText(Path.Combine(dir!.FullName, "specs", "openapi.yaml")));
        var selected = ApiDocsGenerator.Select(spec);

        selected.Select(o => o.Anchor).Should().OnlyHaveUniqueItems();
        ApiDocsGenerator.Prune(spec, selected)["paths"]!.AsObject().Count.Should().BeGreaterThan(0);
        ApiDocsGenerator.Digest(spec, selected)["tags"]!.AsArray().Count.Should().BeGreaterThan(0);
    }
}
