using dvmig.Core.Shared;
using Microsoft.Xrm.Sdk;

namespace dvmig.Tests;

public class EntityHelperTests
{
    [Fact]
    public void GetOptionSetInt_reads_OptionSetValue()
    {
        var entity = new Entity("activitypointer", Guid.NewGuid())
        {
            ["activitytypecode"] = new OptionSetValue(4212),
        };

        Assert.Equal(4212, EntityHelper.GetOptionSetInt(entity, "activitytypecode"));
    }

    [Fact]
    public void GetOptionSetInt_reads_string_numeric()
    {
        var entity = new Entity("activitypointer", Guid.NewGuid())
        {
            ["activitytypecode"] = "4210",
        };

        Assert.Equal(4210, EntityHelper.GetOptionSetInt(entity, "activitytypecode"));
    }

    [Fact]
    public void CoerceToOptionSetInt_returns_null_for_unrecognised_string()
    {
        Assert.Null(EntityHelper.CoerceToOptionSetInt("phonecall"));
    }
}