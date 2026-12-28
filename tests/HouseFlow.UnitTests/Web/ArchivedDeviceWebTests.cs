using System.Net;
using System.Text;
using FluentAssertions;
using HouseFlow.Web.Api;
using HouseFlow.Web.Api.Generated;
using HouseFlow.Web.Components;
using HouseFlow.Web.Rules;

namespace HouseFlow.UnitTests.Web;

/// <summary>#598 — archiving a device, seen from the front end: the calls, the wire values and the read-only rows of an archived device.</summary>
public class ArchivedDeviceWebTests
{
    private const string HouseId = "11111111-1111-1111-1111-111111111111";
    private const string DeviceId = "22222222-2222-2222-2222-222222222222";

    private sealed class FakeHandler(string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private static HttpClient Http(FakeHandler handler) => new(handler) { BaseAddress = new Uri("http://api.test/api/v1/") };

    private static string DeviceJson(string archivedAt) => $$"""
        {"id":"{{DeviceId}}","name":"Chaudière","type":"Chaudière Gaz","brand":null,"model":null,"installDate":null,
         "houseId":"{{HouseId}}","createdAt":"2026-03-01T10:30:00Z","archivedAt":{{archivedAt}}}
        """;

    [Fact]
    public async Task ArchiveDevice_PostsToTheArchiveRoute_AndReadsTheDate()
    {
        var handler = new FakeHandler(DeviceJson("\"2026-12-20T08:15:00Z\""));

        var device = await new DevicesClient(Http(handler)).ArchiveDeviceAsync(Guid.Parse(DeviceId));

        handler.Request!.Method.Should().Be(HttpMethod.Post);
        handler.Request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/devices/{DeviceId}/archive");
        device.ArchivedAt.Should().Be(new DateTime(2026, 12, 20, 8, 15, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task UnarchiveDevice_PostsToTheUnarchiveRoute_AndReadsANullDate()
    {
        var handler = new FakeHandler(DeviceJson("null"));

        var device = await new DevicesClient(Http(handler)).UnarchiveDeviceAsync(Guid.Parse(DeviceId));

        handler.Request!.Method.Should().Be(HttpMethod.Post);
        handler.Request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/devices/{DeviceId}/unarchive");
        device.ArchivedAt.Should().BeNull();
    }

    [Fact]
    public async Task GetHouse_IncludeArchived_AsksForTheArchivedDevices_AndReadsThem()
    {
        var handler = new FakeHandler($$"""
            {"id":"{{HouseId}}","name":"Maison","createdAt":"2026-03-01T10:30:00Z","colorKey":"orange","devicesCount":0,"status":"none",
             "devices":[],"archivedDevices":[{"id":"{{DeviceId}}","name":"Chaudière","type":"Chaudière Gaz","houseId":"{{HouseId}}",
             "createdAt":"2026-03-01T10:30:00Z","archivedAt":"2026-12-20T08:15:00Z","status":"none","maintenancesCount":1}]}
            """);

        var house = await new HousesClient(Http(handler)).GetHouseAsync(Guid.Parse(HouseId), new DateOnly(2026, 12, 21), includeArchived: true);

        handler.Request!.RequestUri!.PathAndQuery.Should().Be($"/api/v1/houses/{HouseId}?today=2026-12-21&includeArchived=true");
        var archived = house.ArchivedDevices.Should().ContainSingle().Subject;
        archived.Status.Should().Be(MaintenanceStatus.None);
        archived.ArchivedAt.Should().NotBeNull();
        archived.MaintenancesCount.Should().Be(1);
    }

    [Fact]
    public void MaintenanceWithStatus_None_MapsToTheCommonStatus_AndHasNoBadge()
    {
        MaintenanceWithStatusStatus.None.ToStatus().Should().Be(MaintenanceStatus.None);
        MaintenanceWithStatusStatus.None.ToStatus().Wire().Should().Be("none");
        StatusRules.FromApi(MaintenanceStatus.None).Should().Be(DueStatus.None);
    }

    private static DeviceDetail Detail(DateTime? archivedAt, bool canWrite = true) => new()
    {
        Id = Guid.Parse(DeviceId),
        Name = "Chaudière",
        Type = "Chaudière Gaz",
        HouseId = Guid.Parse(HouseId),
        HouseName = "Maison",
        ArchivedAt = archivedAt,
        Capabilities = new Capabilities
        {
            CanLogInterventions = canWrite, CanEditDevices = canWrite, CanDelete = canWrite, CanViewCosts = true,
        },
    };

    private static MaintenanceWithStatus Maintenance(MaintenanceWithStatusStatus status) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Entretien annuel",
        IntervalMonths = 12,
        ScheduleMode = MaintenanceScheduleMode.AfterLastTime,
        Status = status,
        LastInterventionDate = new DateOnly(2025, 1, 10),
    };

    [Fact]
    public void Row_OfAnArchivedDevice_IsReadOnly_WhateverTheRole_AndKeepsItsLastIntervention()
    {
        var row = MaintenanceRowItem.From(Maintenance(MaintenanceWithStatusStatus.None), Detail(new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc)));

        row.CanLog.Should().BeFalse();
        row.CanEdit.Should().BeFalse();
        row.CanDelete.Should().BeFalse();
        row.CanViewCosts.Should().BeTrue("the history stays readable, costs included");
        row.DueStatus.Should().Be(DueStatus.None);
        row.NextDueDate.Should().BeNull();
        row.LastInterventionDate.Should().Be(new DateOnly(2025, 1, 10));
    }

    [Fact]
    public void Row_OfAnActiveDevice_KeepsTheRightsOfTheRole()
    {
        var row = MaintenanceRowItem.From(Maintenance(MaintenanceWithStatusStatus.Overdue), Detail(archivedAt: null));

        row.CanLog.Should().BeTrue();
        row.CanEdit.Should().BeTrue();
        row.CanDelete.Should().BeTrue();
        row.DueStatus.Should().Be(DueStatus.Overdue);
    }
}
