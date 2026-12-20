using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using HouseFlow.API.Configuration;
using HouseFlow.API.Controllers;
using HouseFlow.API.Generated;
using HouseFlow.API.Mapping;
using HouseFlow.Application.DTOs;
using HouseFlow.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Routing;

namespace HouseFlow.UnitTests.Contract;

/// <summary>
/// The controllers of the house (#552) and account (#551) perimeters inherit the abstract bases NSwag generates from <c>specs/openapi.yaml</c> (#552):
/// an operation missing from the contract, or a signature that diverges, does not compile; these tests keep the
/// rest of the rule (the route lives in the contract only) from eroding.
/// </summary>
public class GeneratedControllerBaseTests
{
    public static TheoryData<Type, Type> Pairs => new()
    {
        { typeof(HousesController), typeof(HousesControllerBase) },
        { typeof(DevicesController), typeof(DevicesControllerBase) },
        { typeof(MaintenancesController), typeof(MaintenancesControllerBase) },
        { typeof(InterventionsController), typeof(InterventionsControllerBase) },
        { typeof(MembersController), typeof(MembersControllerBase) },
        { typeof(InvitationsController), typeof(InvitationsControllerBase) },
        { typeof(AuthController), typeof(AuthControllerBase) },
        { typeof(UsersController), typeof(UsersControllerBase) },
        { typeof(AdminController), typeof(AdminControllerBase) },
        { typeof(ApiKeysController), typeof(ApiKeysControllerBase) },
        { typeof(OAuthController), typeof(OAuthControllerBase) },
    };

    [Theory]
    [MemberData(nameof(Pairs))]
    public void TheController_InheritsItsGeneratedBase(Type controller, Type generatedBase) =>
        controller.BaseType.Should().Be(generatedBase);

    [Theory]
    [MemberData(nameof(Pairs))]
    public void EveryOperationOfTheBase_IsOverridden_WithoutVerbNorRouteOfItsOwn(Type controller, Type generatedBase)
    {
        var operations = generatedBase.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.IsAbstract).ToList();
        operations.Should().NotBeEmpty();

        foreach (var operation in operations)
        {
            var implementation = controller.GetMethod(operation.Name,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly,
                operation.GetParameters().Select(p => p.ParameterType).ToArray());
            implementation.Should().NotBeNull($"{operation.Name} must be overridden by {controller.Name}");
            implementation!.GetBaseDefinition().DeclaringType.Should().Be(generatedBase, $"{controller.Name}.{operation.Name} must override the generated operation");
            implementation.GetCustomAttributes(typeof(HttpMethodAttribute), inherit: false)
                .Should().BeEmpty($"the verb of {operation.Name} is written in openapi.yaml only");
            implementation.GetCustomAttributes(typeof(RouteAttribute), inherit: false)
                .Should().BeEmpty($"the route of {operation.Name} is written in openapi.yaml only");
        }

        controller.GetCustomAttributes(typeof(RouteAttribute), inherit: false)
            .Should().BeEmpty("the route prefix comes from the generated base");
    }

    [Fact]
    public void TheGuidConstraint_IsAddedToTheTwoInvitationOperationsOnly()
    {
        var model = new ApplicationModel();
        var controller = new ControllerModel(typeof(InvitationsController).GetTypeInfo(), []);
        model.Controllers.Add(controller);
        ActionModel Action(string name, string template, string routeName)
        {
            var action = new ActionModel(typeof(InvitationsController).GetMethod(
                name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)!, []);
            action.Selectors.Add(new SelectorModel { AttributeRouteModel = new AttributeRouteModel { Template = template, Name = routeName } });
            controller.Actions.Add(action);
            return action;
        }

        var cancel = Action(nameof(InvitationsController.CancelInvitation), "invitations/{invitationId}", "cancelInvitation");
        var resend = Action(nameof(InvitationsController.ResendInvitation), "invitations/{invitationId}/resend", "resendInvitation");
        var info = Action(nameof(InvitationsController.GetInvitationInfo), "invitations/{token}", "getInvitationInfo");

        new GuidRouteConstraintConvention().Apply(model);

        cancel.Selectors[0].AttributeRouteModel!.Template.Should().Be("invitations/{invitationId:guid}");
        resend.Selectors[0].AttributeRouteModel!.Template.Should().Be("invitations/{invitationId:guid}/resend");
        info.Selectors[0].AttributeRouteModel!.Template.Should().Be("invitations/{token}");
    }

    [Fact]
    public void TheGuidConstraint_CoversOperationsOfTheContract()
    {
        var routeNames = typeof(InvitationsControllerBase)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .SelectMany(m => m.GetCustomAttributes<RouteAttribute>())
            .Select(route => route.Name);

        GuidRouteConstraintConvention.Operations.Keys.Should().OnlyContain(name => routeNames.Contains(name));
    }
}

public class UpdateMaintenanceRequestBodyTests
{
    private static readonly JsonSerializerOptions Api = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public void AnAbsentIntervalMonths_LeavesThePeriodUnchanged()
    {
        var body = JsonSerializer.Deserialize<UpdateMaintenanceRequest>("""{"name":"Ramonage"}""", Api)!;

        var request = body.ToApplication();

        request.Name.Should().Be("Ramonage");
        request.IntervalMonths.IsSet.Should().BeFalse();
    }

    [Fact]
    public void AnExplicitNullIntervalMonths_ClearsThePeriod()
    {
        var body = JsonSerializer.Deserialize<UpdateMaintenanceRequest>("""{"intervalMonths":null}""", Api)!;

        var request = body.ToApplication();

        request.IntervalMonths.IsSet.Should().BeTrue();
        request.IntervalMonths.Value.Should().BeNull();
    }

    [Fact]
    public void AnIntervalMonths_IsSetToItsValue_AndTheOtherFieldsAreMapped()
    {
        var body = JsonSerializer.Deserialize<UpdateMaintenanceRequest>(
            """{"IntervalMonths":24,"scheduleMode":"FixedDate","anchorDay":1,"anchorMonth":10,"anchorYear":2027,"notes":"memo"}""", Api)!;

        var request = body.ToApplication();

        request.IntervalMonths.IsSet.Should().BeTrue();
        request.IntervalMonths.Value.Should().Be(24);
        request.ScheduleMode.Should().Be(HouseFlow.Core.Entities.ScheduleMode.FixedDate);
        (request.AnchorDay, request.AnchorMonth, request.AnchorYear, request.Notes).Should().Be((1, 10, 2027, "memo"));
    }

    [Fact]
    public void TheBody_RoundTrips_AbsentStaysAbsent()
    {
        var absent = JsonSerializer.Serialize(JsonSerializer.Deserialize<UpdateMaintenanceRequest>("""{"name":"A"}""", Api), Api);
        var explicitNull = JsonSerializer.Serialize(JsonSerializer.Deserialize<UpdateMaintenanceRequest>("""{"intervalMonths":null}""", Api), Api);

        absent.Should().NotContain("intervalMonths");
        explicitNull.Should().Contain("\"intervalMonths\":null");
    }
}

public class ContractMappingTests
{
    private static readonly JsonSerializerOptions Api = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public void TheDeviceDetail_KeepsTheHistoricalMaintenanceCount_NextToTheContractInterventionCount()
    {
        var capabilities = new CapabilitiesDto(true, true, true, true, true, true, true);
        var dto = new DeviceDetailDto(
            Guid.NewGuid(), "Chaudière", "boiler", null, null, null, Guid.NewGuid(), DateTime.UtcNow, "up_to_date", 0, 1, [],
            12.5m, 3, 0, 1, "Maison", "Owner", capabilities);

        var json = JsonSerializer.Serialize(dto.ToContract(), Api);

        json.Should().Contain("\"interventionCount\":3").And.Contain("\"maintenanceCount\":3");
        json.Should().Contain("\"status\":\"up_to_date\"").And.Contain("\"userRole\":\"Owner\"");
    }

    [Fact]
    public void TheStatuses_KeepTheirWireValues()
    {
        var dto = new MaintenancePreviewResponseDto([new MaintenancePreviewResultDto(new DateOnly(2027, 1, 15), "to_fill", 3)]);

        var json = JsonSerializer.Serialize(dto.ToContract(), Api);

        json.Should().Contain("\"status\":\"to_fill\"").And.Contain("\"nextDueDate\":\"2027-01-15\"");
    }
}
