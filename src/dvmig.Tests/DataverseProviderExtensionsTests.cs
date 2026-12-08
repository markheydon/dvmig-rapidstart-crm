using System.ServiceModel;
using dvmig.Core.Providers;
using Microsoft.Xrm.Sdk;

namespace dvmig.Tests;

public class DataverseProviderExtensionsTests
{
    [Fact]
    public void IsNotFoundException_ReturnsTrue_ForCouldNotFindEntityMessage()
    {
        var ex = new FaultException<OrganizationServiceFault>(
           new OrganizationServiceFault
           {
               ErrorCode = unchecked((int)0x80040217),
               Message =
                  "Could not find an entity with name dm_migrationfailure " +
                  "and id 00000000-0000-0000-0000-000000000000 (6783439)."
           },
           new FaultReason("Not found")
        );

        Assert.True(ex.IsNotFoundException());
    }

    [Fact]
    public void IsNotFoundException_ReturnsFalse_ForUnrelatedFault()
    {
        var ex = new FaultException<OrganizationServiceFault>(
           new OrganizationServiceFault
           {
               ErrorCode = unchecked((int)0x80040265),
               Message = "prvReadAccess not granted."
           },
           new FaultReason("Denied")
        );

        Assert.False(ex.IsNotFoundException());
    }
}
