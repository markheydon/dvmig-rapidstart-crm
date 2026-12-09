using dvmig.RsToD365;
using Microsoft.Xrm.Sdk;

namespace dvmig.Tests;

public class TargetRecordBuilderTests
{
    [Fact]
    public void BuildIncident_maps_title_customer_and_owner()
    {
        var accountId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var map = new EntityFieldMap
        {
            SourceEntityLogicalName = "fw_case",
            TargetEntityLogicalName = "incident",
            SourcePrimaryNameAttribute = "fw_name",
            TargetPrimaryNameAttribute = "title",
            SourceDescriptionAttribute = "description",
            SourceCustomerLookupAttribute = "customerid",
        };

        var source = new Entity("fw_case", Guid.NewGuid())
        {
            ["fw_name"] = "Support request",
            ["description"] = "Details",
            ["customerid"] = new EntityReference("account", accountId),
            ["ownerid"] = new EntityReference("systemuser", ownerId),
        };

        var target = TargetRecordBuilder.BuildIncident(source, map);

        Assert.Equal("incident", target.LogicalName);
        Assert.Equal("Support request", target.GetAttributeValue<string>("title"));
        Assert.Equal("Details", target.GetAttributeValue<string>("description"));
        Assert.Equal(accountId, target.GetAttributeValue<EntityReference>("customerid")?.Id);
        Assert.Equal(ownerId, target.GetAttributeValue<EntityReference>("ownerid")?.Id);
    }

    [Fact]
    public void BuildOpportunity_requires_parent_party()
    {
        var map = new EntityFieldMap
        {
            SourceEntityLogicalName = "fw_opportunity",
            TargetEntityLogicalName = "opportunity",
            SourcePrimaryNameAttribute = "fw_name",
            TargetPrimaryNameAttribute = "name",
            SourceAccountLookupAttribute = "parentaccountid",
        };

        var source = new Entity("fw_opportunity", Guid.NewGuid())
        {
            ["fw_name"] = "Deal",
        };

        Assert.Throws<InvalidOperationException>(
           () => TargetRecordBuilder.BuildOpportunity(source, map)
        );
    }

    [Fact]
    public void BuildOpportunity_maps_parent_account()
    {
        var accountId = Guid.NewGuid();
        var map = new EntityFieldMap
        {
            SourceEntityLogicalName = "fw_opportunity",
            TargetEntityLogicalName = "opportunity",
            SourcePrimaryNameAttribute = "fw_name",
            TargetPrimaryNameAttribute = "name",
            SourceAccountLookupAttribute = "parentaccountid",
        };

        var source = new Entity("fw_opportunity", Guid.NewGuid())
        {
            ["fw_name"] = "Deal",
            ["parentaccountid"] = new EntityReference("account", accountId),
        };

        var target = TargetRecordBuilder.BuildOpportunity(source, map);

        Assert.Equal("Deal", target.GetAttributeValue<string>("name"));
        Assert.Equal(
           accountId,
           target.GetAttributeValue<EntityReference>("parentaccountid")?.Id
        );
    }
}
