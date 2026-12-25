using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Postbox;

internal class PostboxOptionsValidator : IValidateOptions<PostboxOptions>
{
    public ValidateOptionsResult Validate(string? name, PostboxOptions options)
    {
        if (!options.Enabled)
        {
            return ValidateOptionsResult.Success;
        }

        // Только имена настроек: значения — секреты, а текст ошибки попадает в логи.
        List<string> missing = [];
        AddIfMissing(options.Endpoint, nameof(PostboxOptions.Endpoint));
        AddIfMissing(options.AccessKey, nameof(PostboxOptions.AccessKey));
        AddIfMissing(options.SecretKey, nameof(PostboxOptions.SecretKey));

        return missing.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"{string.Join(", ", missing)} must be configured when Postbox:Enabled is true.");

        void AddIfMissing(string? value, string optionName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                missing.Add($"Postbox:{optionName}");
            }
        }
    }
}
