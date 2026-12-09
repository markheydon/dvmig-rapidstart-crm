using dvmig.Core.Synchronization;
using Microsoft.Xrm.Sdk;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Tests;

public class ProgrammeOptionSetRemapsTests
{
    [Theory]
    [InlineData(792510001, 12)]
    [InlineData(5, null)]
    [InlineData(12, null)]
    public void RemapAccountCustomerTypeCode_maps_expected_values(
       int source,
       int? expected
    )
    {
        Assert.Equal(
           expected,
           ProgrammeOptionSetRemaps.RemapAccountCustomerTypeCode(source)
        );
    }

    [Fact]
    public void Apply_remapped_value_on_account_customertypecode()
    {
        var result = ProgrammeOptionSetRemaps.Apply(
           DataverseEntities.Account.Name,
           DataverseAttributes.CustomerTypeCode,
           new OptionSetValue(792510001)
        );

        Assert.IsType<OptionSetValue>(result);
        Assert.Equal(12, ((OptionSetValue)result!).Value);
    }

    [Fact]
    public void Apply_leaves_other_entities_unchanged()
    {
        var input = new OptionSetValue(792510001);

        var result = ProgrammeOptionSetRemaps.Apply(
           DataverseEntities.Contact.Name,
           DataverseAttributes.CustomerTypeCode,
           input
        );

        Assert.Same(input, result);
    }
}