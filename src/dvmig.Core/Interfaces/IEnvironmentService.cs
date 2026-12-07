using dvmig.Core.Interfaces;

namespace dvmig.Core.Interfaces;

/// <summary>
/// Defines the contract for a service that manages the lifecycle 
/// and readiness of Dataverse environments for migration.
/// </summary>
public interface IEnvironmentService
{
    /// <summary>
    /// Validates that the target environment is ready for migration.
    /// </summary>
    /// <param name="target">The target Dataverse provider.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>True if the environment is valid.</returns>
    Task<bool> ValidateTargetEnvironmentAsync(
       IDataverseProvider target,
       CancellationToken ct = default
    );

    /// <summary>
    /// Creates and publishes CLI-managed components on the target
    /// (currently the <c>dm_migrationfailure</c> table only; legacy
    /// upstream tables and plug-ins are not deployed).
    /// </summary>
    /// <param name="target">The target Dataverse provider.</param>
    /// <param name="ct">A cancellation token.</param>
    Task InstallComponentsAsync(
       IDataverseProvider target,
       CancellationToken ct = default
    );

    /// <summary>
    /// Removes CLI-managed components from the target (currently the
    /// <c>dm_migrationfailure</c> table only; legacy upstream tables and
    /// plug-ins are not removed).
    /// </summary>
    /// <param name="target">The target Dataverse provider.</param>
    /// <param name="ct">A cancellation token.</param>
    Task UninstallComponentsAsync(
       IDataverseProvider target,
       CancellationToken ct = default
    );
}
