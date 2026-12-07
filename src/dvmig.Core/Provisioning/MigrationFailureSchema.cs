using Microsoft.Xrm.Sdk.Metadata;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Core.Provisioning;

/// <summary>
/// Shared checks for the <c>dm_migrationfailure</c> failure-log schema.
/// </summary>
internal static class MigrationFailureSchema
{
    /// <summary>
    /// Returns whether metadata includes the attributes required for failure logging.
    /// </summary>
    internal static bool IsReady(EntityMetadata? failureMeta)
    {
        if (failureMeta?.Attributes == null ||
            failureMeta.Attributes.Length == 0)
        {
            return false;
        }

        ReadOnlySpan<string> requiredAttributes =
        [
            MigrationFailure.Name,
            MigrationFailure.SourceId,
            MigrationFailure.EntityLogicalNameAttr,
            MigrationFailure.ErrorMessage,
            MigrationFailure.Timestamp,
        ];

        foreach (var attributeName in requiredAttributes)
        {
            if (!failureMeta.Attributes.Any(
                   a => a.LogicalName == attributeName))
            {
                return false;
            }
        }

        return true;
    }
}
