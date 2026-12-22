using Microsoft.Extensions.Options;

namespace SreLab.ServiceDefaults.Chaos;

/// <summary>
/// Refuses to start with chaos enabled outside the allowed environments.
/// </summary>
public sealed class ChaosOptionsValidator(string environmentName) : IValidateOptions<ChaosOptions>
{
    private static readonly string[] AllowedEnvironments = ["Development", "Dev", "Uat"];

    public ValidateOptionsResult Validate(string? name, ChaosOptions options)
    {
        if (!options.Enabled)
        {
            return ValidateOptionsResult.Success;
        }

        if (AllowedEnvironments.Contains(environmentName, StringComparer.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Success;
        }

        return ValidateOptionsResult.Fail(
            $"Chaos:Enabled=true is not allowed in environment '{environmentName}'. Allowed: {string.Join(", ", AllowedEnvironments)}.");
    }
}
