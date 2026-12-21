# Blazor WebAssembly frontend served by the thin ASP.NET Core host (HouseFlow.WebHost).
# Build context = repo root:  docker build -f src/HouseFlow.WebHost/Dockerfile .
#
# The WASM app is published STANDALONE (not through the host): only the standalone
# publish resolves index.html's fingerprint placeholders (<script type="importmap">,
# blazor.webassembly#[.{fingerprint}].js) — publishing the host alone leaves them empty
# and the app never boots. Its wwwroot is then overlaid on the published host, which
# serves it (with Brotli/gzip negotiation for _framework/*) and exposes the runtime
# config endpoint /appsettings.json driven by API_BASE_URL / DEMO_MODE (see Program.cs).

FROM mcr.microsoft.com/dotnet/aspnet:11.0@sha256:bc0d6653979efba491ab3d6f589d691f96c309c3c3ef81325efa6978e7b7f242 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=3000
EXPOSE 3000

# Tailwind CSS (wwwroot/css/app.css is generated, not committed) and the Scalar API Reference bundle (#557: pinned npm
# package copied to wwwroot/lib/scalar, self-hosted, never a CDN).
FROM node:22-alpine@sha256:c610fcdfb1d5b4740dd70c284ed3cb16bb857e0f7166196e36a5501df7a3aa32 AS css
WORKDIR /web
COPY src/HouseFlow.Web/package.json src/HouseFlow.Web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY src/HouseFlow.Web/ ./
RUN npm run build:css && npm run build:scalar

FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:65f3c7c6a25a239ab3e6719f2896147e7b68242ff2d8818dd70498bde6ef8bea AS build
WORKDIR /src
COPY src/HouseFlow.Web/HouseFlow.Web.csproj HouseFlow.Web/
COPY src/HouseFlow.WebHost/HouseFlow.WebHost.csproj HouseFlow.WebHost/
# The API documentation generator (#399): HouseFlow.Web.csproj references it and runs it against the contract,
# both at the same relative place as in the repository (../../tools, ../../specs from /src/HouseFlow.Web).
COPY tools/HouseFlow.ApiDocs/HouseFlow.ApiDocs.csproj /tools/HouseFlow.ApiDocs/
RUN dotnet restore HouseFlow.WebHost/HouseFlow.WebHost.csproj

COPY tools/HouseFlow.ApiDocs/ /tools/HouseFlow.ApiDocs/
COPY specs/openapi.yaml /specs/openapi.yaml
COPY src/HouseFlow.Web/ HouseFlow.Web/
COPY src/HouseFlow.WebHost/ HouseFlow.WebHost/
COPY --from=css /web/wwwroot/css/app.css HouseFlow.Web/wwwroot/css/app.css
COPY --from=css /web/wwwroot/lib/scalar HouseFlow.Web/wwwroot/lib/scalar
# SkipTailwindCss: app.css comes from the `css` stage; the MSBuild target would otherwise re-run on the
# mtime comparison (unreliable with the layer cache) and fail, the SDK image having no npm.
# SkipNswagGeneration: the generated API client (Api/Generated/ApiClient.g.cs, #553) is committed, the image has no nswag tool.
RUN dotnet publish HouseFlow.Web/HouseFlow.Web.csproj -c Release -p:SkipTailwindCss=true -p:SkipNswagGeneration=true -o /app/web
RUN dotnet publish HouseFlow.WebHost/HouseFlow.WebHost.csproj -c Release -p:SkipTailwindCss=true -p:SkipNswagGeneration=true -o /app/host

FROM runtime
COPY --from=build /app/host .
COPY --from=build /app/web/wwwroot ./wwwroot
# Unprivileged user of the aspnet image (UID 1654, $APP_UID), as for the API (#541). The host only reads its files;
# port 3000 is above 1024.
USER $APP_UID
ENTRYPOINT ["dotnet", "HouseFlow.WebHost.dll"]
