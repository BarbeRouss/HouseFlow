// Names of the generated API types (Api/Generated/ApiClient.g.cs, #553) as the pages use them, one alias per type.
// Account scope only (tags Auth, Users, Admin, ApiKeys, OAuth): the house scope is still hand-written in Dtos.cs, where
// the same names (Capabilities, CreateHouseRequest...) exist: a namespace import would be ambiguous. #554 replaces
// these aliases by `global using HouseFlow.Web.Api.Generated;` once Dtos.cs is gone.
// A contract type whose name differs from the former front type is used under its contract name (User, ApiKeyDto).

global using RegisterRequest = HouseFlow.Web.Api.Generated.RegisterRequest;
global using LoginRequest = HouseFlow.Web.Api.Generated.LoginRequest;
global using AuthResponse = HouseFlow.Web.Api.Generated.AuthResponse;
global using User = HouseFlow.Web.Api.Generated.User;
global using UserSettings = HouseFlow.Web.Api.Generated.UserSettings;
global using UserProfile = HouseFlow.Web.Api.Generated.UserProfile;
global using UpdateProfileRequest = HouseFlow.Web.Api.Generated.UpdateProfileRequest;
global using DeleteAccountRequest = HouseFlow.Web.Api.Generated.DeleteAccountRequest;
global using ConsentRequest = HouseFlow.Web.Api.Generated.ConsentRequest;
global using ConsentStatus = HouseFlow.Web.Api.Generated.ConsentStatus;
global using ApiKeyDto = HouseFlow.Web.Api.Generated.ApiKeyDto;
global using CreateApiKeyRequest = HouseFlow.Web.Api.Generated.CreateApiKeyRequest;
global using CreateApiKeyResponse = HouseFlow.Web.Api.Generated.CreateApiKeyResponse;
global using OAuthClientInfo = HouseFlow.Web.Api.Generated.OAuthClientInfo;
global using OAuthAuthorization = HouseFlow.Web.Api.Generated.OAuthAuthorization;
global using OAuthScope = HouseFlow.Web.Api.Generated.OAuthScope;
global using GrantOAuthAuthorizationRequest = HouseFlow.Web.Api.Generated.GrantOAuthAuthorizationRequest;
global using AdminStats = HouseFlow.Web.Api.Generated.AdminStats;
global using AdminUser = HouseFlow.Web.Api.Generated.AdminUser;
global using AdminUsersPage = HouseFlow.Web.Api.Generated.AdminUsersPage;
global using ApiKeyDtoScope = HouseFlow.Web.Api.Generated.ApiKeyDtoScope;
