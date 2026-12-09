using dvmig.RsToD365;

namespace dvmig.Tests;

public class MigrationPlannerTests
{
    [Theory]
    [InlineData("MIGRATED Case 1", true)]
    [InlineData("Case 1", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    public void ShouldSkipByPrefix_detects_migrated_stamp(string? name, bool expected)
    {
        var actual = MigrationPlanner.ShouldSkipByPrefix(name);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void StampPrimaryName_adds_prefix_once()
    {
        var stamped = MigrationPlanner.StampPrimaryName("My case");

        Assert.Equal("MIGRATED My case", stamped);
        Assert.Equal("MIGRATED My case", MigrationPlanner.StampPrimaryName(stamped));
    }

    [Theory]
    [InlineData("MIGRATED x", true, MigrationAction.SkipMigrated)]
    [InlineData("Open case", true, MigrationAction.ResumeMove)]
    [InlineData("Open case", false, MigrationAction.CreateAndMove)]
    public void DecideAction_returns_expected_action(
       string name,
       bool hasProgress,
       MigrationAction expected
    )
    {
        var action = MigrationPlanner.DecideAction(name, hasProgress);

        Assert.Equal(expected, action);
    }
}
