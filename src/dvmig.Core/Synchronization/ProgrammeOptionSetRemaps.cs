using dvmig.Core.Shared;
using Microsoft.Xrm.Sdk;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Core.Synchronization;

/// <summary>
/// Programme-specific option set value remaps for source-to-target sync.
/// </summary>
internal static class ProgrammeOptionSetRemaps
{
    /// <summary>
    /// RapidStart account customer type value not present on D365 Sales target.
    /// </summary>
    public const int AccountCustomerTypeRapidStartValue = 792510001;

    /// <summary>
    /// Target programme default for remapped account customer type.
    /// </summary>
    public const int AccountCustomerTypeTargetValue = 12;

    /// <summary>
    /// Applies a remap to an attribute value when programme rules require it.
    /// </summary>
    public static object? Apply(
       string entityLogicalName,
       string attributeLogicalName,
       object? value
    )
    {
        var optionValue = EntityHelper.CoerceToOptionSetInt(value);

        if (!optionValue.HasValue)
            return value;

        if (!string.Equals(
               entityLogicalName,
               DataverseEntities.Account.Name,
               StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(
               attributeLogicalName,
               DataverseAttributes.CustomerTypeCode,
               StringComparison.OrdinalIgnoreCase))
            return value;

        var remapped = RemapAccountCustomerTypeCode(optionValue.Value);

        if (!remapped.HasValue || remapped.Value == optionValue.Value)
            return value;

        return new OptionSetValue(remapped.Value);
    }

    /// <summary>
    /// Maps source account customer type codes to target-valid values.
    /// </summary>
    public static int? RemapAccountCustomerTypeCode(int sourceValue)
    {
        if (sourceValue == AccountCustomerTypeRapidStartValue)
            return AccountCustomerTypeTargetValue;

        return null;
    }
}