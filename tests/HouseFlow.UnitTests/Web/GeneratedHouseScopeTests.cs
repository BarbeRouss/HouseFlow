using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using HouseFlow.Web.Api;
using HouseFlow.Web.Api.Generated;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// #554 — the house scope (houses, devices, maintenances, interventions, members, invitations, dashboard) is read and written
/// through the types generated from specs/openapi.yaml: enums (statuses, house colours, roles), <see cref="DateOnly"/>,
/// instants and nullable fields must go through the wire like the hand-written DTOs they replace, and the UI mappings of
/// <see cref="ContractValues"/> must agree with the wire values of the contract.
/// </summary>
public class GeneratedHouseScopeTests
{
    private const string HouseId = "11111111-1111-1111-1111-111111111111";
    private const string DeviceId = "22222222-2222-2222-2222-222222222222";
    private const string MaintenanceId = "33333333-3333-3333-3333-333333333333";

    private sealed class FakeHandler(string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static HttpClient Http(FakeHandler handler) => new(handler) { BaseAddress = new Uri("http://api.test/api/v1/") };

    // ---------- Responses ----------

    [Fact]
    public async Task HouseDetail_DeserialisesColourStatusRoleDatesAndNestedDevices()
    {
        var handler = new FakeHandler($$$"""
            {"id":"{{{HouseId}}}","name":"Maison","address":null,"zipCode":"75001","city":"Paris","createdAt":"2026-03-01T10:30:00Z",
             "colorKey":"orange","devicesCount":1,"pendingCount":0,"overdueCount":1,"upToDateCount":0,"maintenancesCount":1,
             "toFillCount":0,"noPeriodCount":0,"status":"up_to_date","userRole":"Owner","deviceTypes":["Chaudière Gaz"],"membersCount":2,
             "capabilities":{"canLogInterventions":true,"canEditDevices":true,"canDelete":true,"canManageHouse":true,
                             "canManageMembers":true,"canInviteTenants":true,"canViewCosts":true},
             "devices":[{"id":"{{{DeviceId}}}","name":"Chaudière","type":"Chaudière Gaz","brand":null,"model":null,"installDate":"2020-09-01",
                         "houseId":"{{{HouseId}}}","createdAt":"2026-03-01T10:30:00Z","status":"no_period","pendingCount":0,"overdueCount":0,
                         "upToDateCount":0,"maintenancesCount":1,"toFillCount":0,"noPeriodCount":1,"nextDueDate":null,"nextMaintenanceName":null}]}
            """);

        var house = await new HousesClient(Http(handler)).GetHouseAsync(Guid.Parse(HouseId), new DateOnly(2026, 12, 15));

        house.Id.Should().Be(Guid.Parse(HouseId));
        house.Address.Should().BeNull();
        house.CreatedAt.Should().Be(new DateTime(2026, 3, 1, 10, 30, 0, DateTimeKind.Utc));
        house.ColorKey.Should().Be(HouseColorKey.Orange);
        house.Status.Should().Be(MaintenanceStatus.Up_to_date); // not « Up_to_date » on the wire
        house.UserRole.Should().Be("Owner");
        house.DeviceTypes.Should().Equal("Chaudière Gaz");
        house.Capabilities.CanManageHouse.Should().BeTrue();
        var device = house.Devices.Should().ContainSingle().Subject;
        device.InstallDate.Should().Be(new DateOnly(2020, 9, 1));
        device.Status.Should().Be(MaintenanceStatus.No_period);
        device.NextDueDate.Should().BeNull();
        handler.Request!.RequestUri!.PathAndQuery.Should().Be($"/api/v1/houses/{HouseId}?today=2026-12-15");
    }

    [Fact]
    public async Task Dashboard_DeserialisesInlineStatusEnumsScheduleModesAndNullableTask()
    {
        var handler = new FakeHandler($$$"""
            {"tasks":[{"maintenanceId":"{{{MaintenanceId}}}","maintenanceName":"Ramonage","deviceId":"{{{DeviceId}}}","deviceName":"Poêle",
                       "deviceType":"Poêle à Bois","houseId":"{{{HouseId}}}","houseName":"Maison","status":"overdue","daysUntilDue":-8,
                       "nextDueDate":"2026-12-07","lastInterventionDate":"2025-12-07","intervalMonths":12,"scheduleMode":"FixedDate",
                       "anchorDay":7,"anchorMonth":12,"anchorYear":null,"notes":null,"canLogInterventions":true,
                       "capabilities":{"canLogInterventions":true,"canEditDevices":true,"canDelete":true,"canManageHouse":true,
                                       "canManageMembers":true,"canInviteTenants":true,"canViewCosts":false}}],
             "toHandleCount":1,"overdueCount":1,"pendingCount":0,"upToDateCount":4,"totalCount":6,"toFillCount":1,"noPeriodCount":0,
             "status":"overdue","nextTask":null,
             "toFill":[{"maintenanceId":"{{{MaintenanceId}}}","maintenanceName":"Entretien","deviceId":"{{{DeviceId}}}","deviceName":"Chaudière",
                        "deviceType":"Chaudière Gaz","houseId":"{{{HouseId}}}","houseName":"Maison","status":"to_fill","daysUntilDue":null,
                        "nextDueDate":null,"lastInterventionDate":null,"intervalMonths":12,"scheduleMode":"AfterLastTime","anchorDay":null,
                        "anchorMonth":null,"anchorYear":null,"notes":"memo","canLogInterventions":true,
                        "capabilities":{"canLogInterventions":true,"canEditDevices":true,"canDelete":true,"canManageHouse":true,
                                        "canManageMembers":true,"canInviteTenants":true,"canViewCosts":true}}]}
            """);

        var dashboard = await new MaintenancesClient(Http(handler)).GetDashboardAsync(new DateOnly(2026, 12, 15));

        dashboard.Status.Should().Be(MaintenanceStatus.Overdue);
        dashboard.NextTask.Should().BeNull();
        dashboard.StatusTotal().Should().Be(5); // up to date + pending + overdue
        var task = dashboard.Tasks.Should().ContainSingle().Subject;
        task.Status.Should().Be(DueDateStatus.Overdue);
        task.ScheduleMode.Should().Be(DueDateScheduleMode.FixedDate);
        task.NextDueDate.Should().Be(new DateOnly(2026, 12, 7));
        task.LastInterventionDate.Should().Be(new DateOnly(2025, 12, 7));
        task.DaysUntilDue.Should().Be(-8);
        task.AnchorYear.Should().BeNull();
        var toFill = dashboard.ToFill.Should().ContainSingle().Subject;
        toFill.Status.Should().Be(DueDateStatus.To_fill);
        toFill.NextDueDate.Should().BeNull();
        toFill.DaysUntilDue.Should().BeNull();
        toFill.Notes.Should().Be("memo");
    }

    [Fact]
    public async Task InvitationInfo_DeserialisesColourRoleAndStatus()
    {
        var handler = new FakeHandler($$$"""
            {"id":"{{{MaintenanceId}}}","houseId":"{{{HouseId}}}","houseName":"Maison","houseColorKey":"pink","houseDeviceTypes":[],
             "role":"CollaboratorRO","invitedByName":"Ada","email":null,"status":"Declined","expiresAt":"2026-12-22T10:00:00Z",
             "isExpired":true,"isAlreadyMember":null}
            """);

        var info = await new InvitationsClient(Http(handler)).GetInvitationInfoAsync("tok");

        info.HouseColorKey.Should().Be(HouseColorKey.Pink);
        info.Role.Should().Be(HouseRole.CollaboratorRO);
        info.Status.Should().Be(InvitationInfoStatus.Declined);
        info.ExpiresAt.Should().Be(new DateTime(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc));
        info.Email.Should().BeNull();
        info.IsAlreadyMember.Should().BeNull();
        info.Status.ToStatus().Should().Be(InvitationStatus.Declined);
    }

    [Fact]
    public async Task InterventionCreated_CarriesTheNextDueDateOfTheMaintenance()
    {
        var handler = new FakeHandler($$$"""
            {"id":"{{{DeviceId}}}","date":"2026-12-15","cost":120.5,"provider":null,"notes":null,"maintenanceId":"{{{MaintenanceId}}}",
             "maintenanceName":"Ramonage","createdAt":"2026-12-15T09:00:00Z","maintenanceNextDueDate":"2027-12-15"}
            """, HttpStatusCode.Created);

        var created = await new InterventionsClient(Http(handler)).CreateInterventionAsync(
            new CreateInterventionRequest { Date = new DateOnly(2026, 12, 15), Cost = 120.5m }, Guid.Parse(MaintenanceId), new DateOnly(2026, 12, 15));

        created.Date.Should().Be(new DateOnly(2026, 12, 15));
        created.Cost.Should().Be(120.5m);
        created.MaintenanceNextDueDate.Should().Be(new DateOnly(2027, 12, 15));
        using var sent = JsonDocument.Parse(handler.RequestBody!);
        sent.RootElement.GetProperty("date").GetString().Should().Be("2026-12-15"); // a calendar day, no time
    }

    // ---------- Requests ----------

    [Fact]
    public async Task CreateHouse_WithoutColour_SendsNullSoTheApiRotates()
    {
        var handler = new FakeHandler($$$"""{"id":"{{{HouseId}}}","name":"Maison","createdAt":"2026-03-01T10:30:00Z","colorKey":"indigo"}""", HttpStatusCode.Created);

        await new HousesClient(Http(handler)).CreateHouseAsync(new CreateHouseRequest { Name = "Maison" });

        using var sent = JsonDocument.Parse(handler.RequestBody!);
        // Without a colour the API picks the next one of the rotation: indigo must never be sent on the user's behalf.
        sent.RootElement.TryGetProperty("colorKey", out var colour).Should().BeTrue();
        colour.ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task UpdateHouse_WithoutColour_KeepsTheCurrentOne_AndWithOne_SendsItsWireValue()
    {
        var keep = new FakeHandler($$$"""{"id":"{{{HouseId}}}","name":"Maison","createdAt":"2026-03-01T10:30:00Z","colorKey":"green"}""");
        await new HousesClient(Http(keep)).UpdateHouseAsync(new UpdateHouseRequest { Name = "Maison", Address = "" }, Guid.Parse(HouseId));
        using (var sent = JsonDocument.Parse(keep.RequestBody!))
        {
            sent.RootElement.GetProperty("colorKey").ValueKind.Should().Be(JsonValueKind.Null);
            sent.RootElement.GetProperty("address").GetString().Should().BeEmpty(); // an empty text clears the address
        }

        var change = new FakeHandler($$$"""{"id":"{{{HouseId}}}","name":"Maison","createdAt":"2026-03-01T10:30:00Z","colorKey":"sky"}""");
        await new HousesClient(Http(change)).UpdateHouseAsync(
            new UpdateHouseRequest { Name = "Maison", ColorKey = HouseColorKey.Sky }, Guid.Parse(HouseId));
        using var sentChange = JsonDocument.Parse(change.RequestBody!);
        sentChange.RootElement.GetProperty("colorKey").GetString().Should().Be("sky");
        change.Request!.Method.Should().Be(HttpMethod.Put);
    }

    [Fact]
    public async Task CreateDevice_SendsTheInstallDateAsACalendarDay_AndTheDefaultMaintenance()
    {
        var handler = new FakeHandler($$$"""
            {"id":"{{{DeviceId}}}","name":"Chaudière","type":"Chaudière Gaz","houseId":"{{{HouseId}}}","createdAt":"2026-03-01T10:30:00Z"}
            """, HttpStatusCode.Created);

        await new DevicesClient(Http(handler)).CreateDeviceAsync(
            new CreateDeviceRequest
            {
                Name = "Chaudière",
                Type = "Chaudière Gaz",
                InstallDate = new DateOnly(2020, 9, 1),
                Maintenance = new CreateMaintenanceRequest { Name = "Entretien", IntervalMonths = 12, LastInterventionDate = new DateOnly(2026, 1, 31) },
            },
            Guid.Parse(HouseId), new DateOnly(2026, 12, 15));

        using var sent = JsonDocument.Parse(handler.RequestBody!);
        sent.RootElement.GetProperty("installDate").GetString().Should().Be("2020-09-01");
        var maintenance = sent.RootElement.GetProperty("maintenance");
        maintenance.GetProperty("lastInterventionDate").GetString().Should().Be("2026-01-31");
        maintenance.GetProperty("intervalMonths").GetInt32().Should().Be(12);
        handler.Request!.RequestUri!.PathAndQuery.Should().Be($"/api/v1/houses/{HouseId}/devices?today=2026-12-15");
    }

    [Fact]
    public async Task UpdateMaintenance_AlwaysSendsTheIntervalAndTheScheduleMode()
    {
        var handler = new FakeHandler($$$"""
            {"id":"{{{MaintenanceId}}}","name":"Entretien","intervalMonths":null,"scheduleMode":"AfterLastTime","anchorDay":null,"anchorMonth":null,
             "anchorYear":null,"deviceId":"{{{DeviceId}}}","notes":null,"createdAt":"2026-03-01T10:30:00Z"}
            """);

        var updated = await new MaintenancesClient(Http(handler)).UpdateMaintenanceAsync(
            new UpdateMaintenanceRequest { Name = "Entretien", IntervalMonths = null, ScheduleMode = ScheduleMode.AfterLastTime, Notes = "" },
            Guid.Parse(MaintenanceId), new DateOnly(2026, 12, 15));

        using var sent = JsonDocument.Parse(handler.RequestBody!);
        // « Sans période » is an explicit null interval: an absent field would leave the interval unchanged.
        sent.RootElement.TryGetProperty("intervalMonths", out var interval).Should().BeTrue();
        interval.ValueKind.Should().Be(JsonValueKind.Null);
        sent.RootElement.GetProperty("scheduleMode").GetString().Should().Be("AfterLastTime");
        updated.ScheduleMode.Should().Be(MaintenanceScheduleMode.AfterLastTime);
        updated.IntervalMonths.Should().BeNull();
    }

    [Fact]
    public async Task Preview_SendsTheDaysAsCalendarDaysAndTheModeByItsWireValue()
    {
        var handler = new FakeHandler("""{"items":[{"nextDueDate":null,"daysUntilDue":null,"status":"to_fill"}]}""");

        await new MaintenancesClient(Http(handler)).PreviewMaintenancesAsync(
            new MaintenancePreviewRequest
            {
                Items = [new MaintenancePreviewItem { IntervalMonths = 6, ScheduleMode = ScheduleMode.FixedDate, AnchorDay = 5, AnchorMonth = 3, AnchorYear = 2026 }],
            },
            new DateOnly(2026, 12, 15));

        using var sent = JsonDocument.Parse(handler.RequestBody!);
        var item = sent.RootElement.GetProperty("items")[0];
        item.GetProperty("scheduleMode").GetString().Should().Be("FixedDate");
        item.GetProperty("anchorYear").GetInt32().Should().Be(2026);
    }

    [Fact]
    public async Task MemberRoleAndInvitation_SendTheRoleByItsWireValue()
    {
        var roleHandler = new FakeHandler($$$"""
            {"id":"{{{MaintenanceId}}}","userId":"{{{DeviceId}}}","firstName":"A","lastName":"B","email":"a@b.test","role":"Tenant",
             "canLogInterventions":false,"canViewCosts":false,"createdAt":"2026-03-01T10:30:00Z"}
            """);
        var member = await new MembersClient(Http(roleHandler)).UpdateMemberRoleAsync(
            new UpdateMemberRoleRequest { Role = HouseRole.Tenant.Wire() }, Guid.Parse(MaintenanceId));
        using (var sent = JsonDocument.Parse(roleHandler.RequestBody!))
            sent.RootElement.GetProperty("role").GetString().Should().Be("Tenant");
        member.Role.Should().Be(HouseRole.Tenant);

        var inviteHandler = new FakeHandler($$$"""
            {"id":"{{{MaintenanceId}}}","token":"tok","email":"a@b.test","role":"CollaboratorRW","status":"Pending","isExpired":false,
             "houseId":"{{{HouseId}}}","houseName":"Maison","createdByName":"Ada","expiresAt":"2026-12-22T10:00:00Z","createdAt":"2026-12-15T10:00:00Z"}
            """, HttpStatusCode.Created);
        var invitation = await new InvitationsClient(Http(inviteHandler)).CreateInvitationAsync(
            new CreateInvitationRequest { Email = "a@b.test", Role = HouseRole.CollaboratorRW.Wire() }, Guid.Parse(HouseId));
        using var sentInvitation = JsonDocument.Parse(inviteHandler.RequestBody!);
        sentInvitation.RootElement.GetProperty("role").GetString().Should().Be("CollaboratorRW");
        invitation.Status.Should().Be(InvitationStatus.Pending);
    }

    // ---------- ContractValues: the UI mappings agree with the wire values of the contract ----------

    private static string JsonValue<T>(T value) where T : struct, Enum =>
        JsonSerializer.Serialize(value, new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } }).Trim('"');

    [Fact]
    public void MaintenanceStatus_Wire_IsTheContractValue_ForEveryValue()
    {
        foreach (var status in Enum.GetValues<MaintenanceStatus>())
            status.Wire().Should().Be(JsonValue(status));
    }

    [Fact]
    public void InlineStatusEnums_MapToTheCommonStatus_WithTheSameWireValue()
    {
        foreach (var status in Enum.GetValues<MaintenanceWithStatusStatus>()) status.ToStatus().Wire().Should().Be(JsonValue(status));
        foreach (var status in Enum.GetValues<DueDateStatus>()) status.ToStatus().Wire().Should().Be(JsonValue(status));
        foreach (var status in Enum.GetValues<MaintenancePreviewResultStatus>()) status.ToStatus().Wire().Should().Be(JsonValue(status));
    }

    [Fact]
    public void ScheduleModes_MapToTheCommonMode_WithTheSameWireValue()
    {
        foreach (var mode in Enum.GetValues<ScheduleMode>())
        {
            mode.Wire().Should().Be(JsonValue(mode));
            ContractValues.ToScheduleMode(mode.Wire()).Should().Be(mode);
        }
        foreach (var mode in Enum.GetValues<MaintenanceScheduleMode>()) mode.ToMode().Wire().Should().Be(JsonValue(mode));
        foreach (var mode in Enum.GetValues<DueDateScheduleMode>()) mode.ToMode().Wire().Should().Be(JsonValue(mode));
    }

    [Fact]
    public void HouseColours_AreThePaletteInOrder_AndWireTheContractValues()
    {
        ContractValues.HouseColors.Should().BeEquivalentTo(Enum.GetValues<HouseColorKey>(), o => o.WithoutStrictOrdering(),
            "a colour added to the contract must be added to the palette");
        ContractValues.HouseColors.Select(c => c.Wire()).Should().Equal("indigo", "orange", "green", "sky", "yellow", "pink");
        foreach (var colour in Enum.GetValues<HouseColorKey>()) colour.Wire().Should().Be(JsonValue(colour));
    }

    [Fact]
    public void HouseRoles_WireTheContractValues_AndParseBack()
    {
        foreach (var role in Enum.GetValues<HouseRole>())
        {
            role.Wire().Should().Be(JsonValue(role));
            ContractValues.ToHouseRole(role.Wire()).Should().Be(role);
        }
        ContractValues.ToHouseRole("nobody").Should().BeNull();
        ContractValues.ToHouseRole(null).Should().BeNull();
    }

    [Fact]
    public void InvitationStatuses_OfTheInfoMapToTheListedOnes()
    {
        foreach (var status in Enum.GetValues<InvitationInfoStatus>())
            JsonValue(status.ToStatus()).Should().Be(JsonValue(status));
    }
}
