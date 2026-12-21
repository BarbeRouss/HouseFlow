# HouseFlow.ApiDocs

Build-time generator of the public API documentation (#399). It reads `specs/openapi.yaml` (the source of
truth of the API) and writes two static files, served by the Web app under `/developers/`:

    dotnet run --project tools/HouseFlow.ApiDocs -- specs/openapi.yaml src/HouseFlow.Web/wwwroot/developers

`HouseFlow.Web.csproj` runs it before every build (target `GenerateApiDocs`, incremental on the spec and the
tool sources). The outputs are gitignored. The build fails (exit code 1, message on stderr) when no operation is
selected or when a selected operation has no `x-summary-en`.

## Which operations

An operation is documented when its effective `security` (its own, else the global one) lists `ApiKeyAuth` and it
does not carry `x-houseflow-public: false`. `ApiKeySecurityContractTests` keeps `ApiKeyAuth` in line with the
controllers.

## `houseflow-api.openapi.json`

The downloadable OpenAPI 3 contract: the selected operations only, the components they reach through `$ref`,
`security` reduced to `ApiKeyAuth`, `servers` = the production server only (the first `https://` server that is
not localhost).

## `api-reference.json`

Pre-digested model read by the MCP documentation server (#396; it was also the model of the `/developers/api` page until #557, which now shows `houseflow-api.openapi.json` with Scalar). Keep this
format stable: consumers deserialize it.

```jsonc
{
  "baseUrl": "https://api.houseflow.cloud/api/v1",   // production server of the contract
  "generatedFrom": "1.0.0",                           // info.version of the contract
  "authentication": {                                 // read by the MCP documentation server (#396)
    "header": "X-API-Key",
    "description": "…",                               // description of the ApiKeyAuth scheme, as written in the contract
    "scopes": [ "ReadOnly", "ReadWrite" ]
  },
  "tags": [                                           // contract order, only tags with a documented operation
    {
      "name": "Houses",
      "description": "…",                             // French, as in the contract (optional)
      "operations": [
        {
          "anchor": "op-get-houses-houseid",          // see below, a public contract
          "method": "GET",                            // upper case
          "path": "/houses/{houseId}",                // relative to baseUrl
          "operationId": "getHouse",
          "requiredScope": "ReadOnly",                // ReadOnly for a GET, ReadWrite otherwise
          "summary": { "fr": "…", "en": "…" },        // en = x-summary-en
          "description": "…",                         // French (optional)
          "parameters": [ { "name", "in", "required", "description", "schema" } ],
          "requestBody": { "required", "description", "contentType", "schema" },   // optional
          "responses": { "200": { "description", "contentType", "schema" } }        // contentType/schema optional
        }
      ]
    }
  ]
}
```

A `schema` is the digested form of an OpenAPI schema: `type`, `format`, `nullable`, `description`, `enum`,
`required` (names), `properties` (name → schema), `items`, `additionalProperties`, `oneOf` / `anyOf`
(`allOf` members are merged into `properties`). A component schema is inlined with its `name`; after
`MaxSchemaDepth` (3) nested component expansions, or on a cycle, only `{ "ref": "SchemaName" }` is kept. Nodes with
no value are omitted.

### Anchors

`op-{method}-{path}`, lower case, `{` and `}` removed, every run of characters other than `[a-z0-9]` becomes one
`-`: `GET /houses/{houseId}/devices` → `op-get-houses-houseid-devices`. They are deep links: do not change the rule
(`AnchorTests` pins it). Since #557 the `/developers/api` page no longer uses them: Scalar has its own native anchors
(`#tag/houses/GET/houses`), and the `op-…` links are not served by any page any more (the generator keeps them, its tests unchanged).
