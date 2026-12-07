using dvmig.Core.Interfaces;
using dvmig.Core.Provisioning;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using NSubstitute;

namespace dvmig.Tests;

public class WipeDataServiceTests
{
    private readonly ILogger _logger;
    private readonly IDataverseProvider _provider;
    private readonly WipeDataService _service;

    public WipeDataServiceTests()
    {
        _logger = Substitute.For<ILogger>();
        _provider = Substitute.For<IDataverseProvider>();
        _service = new WipeDataService(_logger);
    }

    [Fact]
    public async Task WipeEntitiesAsync_PerformsTwoPasses()
    {
        var entityName = "account";
        var entities = new List<string> { entityName };

        var metadata = new EntityMetadata();

        _provider.GetEntityMetadataAsync(
           entityName,
           Arg.Any<CancellationToken>()
        ).Returns(metadata);

        _provider.RetrieveMultipleAsync(
           Arg.Any<QueryBase>(),
           Arg.Any<CancellationToken>()
        ).Returns(new EntityCollection());

        _provider.ExecuteAsync(
           Arg.Any<RetrieveEntityRequest>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(new RetrieveEntityResponse
        {
            Results = { ["EntityMetadata"] = metadata }
        });

        await _service.WipeEntitiesAsync(
           _provider,
           entities,
           ct: TestContext.Current.CancellationToken
        );

        _logger.Received().Information(
           Arg.Is<string>(s => s.Contains("Pass 1/2"))
        );
        _logger.Received().Information(
           Arg.Is<string>(s => s.Contains("Pass 2/2"))
        );
    }

    [Fact]
    public async Task WipeEntitiesAsync_ReportsStatus()
    {
        var entityName = "account";
        var entities = new List<string> { entityName };
        var status = Substitute.For<IProgress<string>>();
        var metadata = new EntityMetadata();

        _provider.ExecuteAsync(
           Arg.Any<RetrieveEntityRequest>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(new RetrieveEntityResponse
        {
            Results = { ["EntityMetadata"] = metadata }
        });

        _provider.RetrieveMultipleAsync(
           Arg.Any<QueryBase>(),
           Arg.Any<CancellationToken>()
        ).Returns(new EntityCollection());

        await _service.WipeEntitiesAsync(
           _provider,
           entities,
           status: status,
           ct: TestContext.Current.CancellationToken
        );

        status.Received().Report(
           Arg.Is<string>(st => st.Contains("Disassociating"))
        );
        status.Received().Report(
           Arg.Is<string>(st => st.Contains("Cleaning"))
        );
    }
}
