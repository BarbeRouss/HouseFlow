// Type aliases mapping Application DTO names to generated OpenAPI contract types.
// These enable gradual migration from manual DTOs to spec-generated types.
// As the OpenAPI spec grows to cover all endpoints, more aliases will be added here.

global using RegisterRequestDto = HouseFlow.Contracts.RegisterRequest;
global using LoginRequestDto = HouseFlow.Contracts.LoginRequest;
global using CreateHouseRequestDto = HouseFlow.Contracts.CreateHouseRequest;
global using UpdateHouseRequestDto = HouseFlow.Contracts.UpdateHouseRequest;
global using CreateDeviceRequestDto = HouseFlow.Contracts.CreateDeviceRequest;
global using UpdateDeviceRequestDto = HouseFlow.Contracts.UpdateDeviceRequest;
global using CreateInterventionRequestDto = HouseFlow.Contracts.CreateInterventionRequest;
global using ConsentRequestDto = HouseFlow.Contracts.ConsentRequest;
global using UpdateProfileRequestDto = HouseFlow.Contracts.UpdateProfileRequest;
global using DeleteAccountRequestDto = HouseFlow.Contracts.DeleteAccountRequest;
global using SetUserAdminRequestDto = HouseFlow.Contracts.SetUserAdminRequest;
// Embedded in CreateDeviceRequest.maintenance (the hand-written CreateMaintenanceRequestDto
// stays the body of POST /devices/{id}/maintenances; both map onto the same service method).
global using DeviceMaintenanceRequestDto = HouseFlow.Contracts.CreateMaintenanceRequest;
global using MaintenancePreviewRequestDto = HouseFlow.Contracts.MaintenancePreviewRequest;
global using MaintenancePreviewItemDto = HouseFlow.Contracts.MaintenancePreviewItem;
global using UpdateMemberRoleRequestDto = HouseFlow.Contracts.UpdateMemberRoleRequest;
global using UpdateMemberPermissionsRequestDto = HouseFlow.Contracts.UpdateMemberPermissionsRequest;
global using CreateInvitationRequestDto = HouseFlow.Contracts.CreateInvitationRequest;
// The service responses (MaintenancePreviewResponseDto, MaintenanceWithStatusDto…) stay Application DTOs with string statuses:
// the controllers map them to the contract types (API/Mapping/ContractMapping.cs, #552).
