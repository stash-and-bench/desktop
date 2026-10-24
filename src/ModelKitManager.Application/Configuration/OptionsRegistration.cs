using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ModelKitManager.Application.Backup;
using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Application.Currencies;

namespace ModelKitManager.Application.Configuration;

public static class OptionsRegistration
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddOptions(IConfiguration configuration)
        {
            var currency = configuration.GetSection(ConfigurationNames.Sections.Currency);
            services.AddOptions<CurrencyOptions>()
                // The packaged array replaces the defaults, rather than appending to them.
                .Configure(options =>
                {
                    if (currency.GetSection(ConfigurationNames.Values.BaseCurrencies).Exists())
                        options.BaseCurrencies = [];
                })
                .Bind(currency)
                .ValidateDataAnnotations()
                .Validate(options =>
                {
                    CurrencyOptionsValidator.ValidateAndNormalize(options);
                    if (!MockExchangeRateProvider.KnownRates.ContainsKey(options.LocalCurrency))
                        throw new InvalidOperationException("Local currency is unsupported by the fixed mock rates.");
                    return true;
                })
                .ValidateOnStart();
            services.AddOptions<ConsumablePhotoOptions>()
                .Bind(configuration.GetSection(ConfigurationNames.Sections.ConsumablePhotos))
                .ValidateDataAnnotations()
                .Validate(options =>
                {
                    ConsumablePhotoOptionsValidator.Validate(options);
                    return true;
                })
                .ValidateOnStart();
            // Both an absent fallback and disabled OneDrive are valid: Backup reports
            // an unavailable destination when the user requests it.
            services.AddOptions<DatabaseBackupOptions>()
                .Bind(configuration.GetSection(ConfigurationNames.Sections.Backup))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.TryAddSingleton(provider => provider.GetRequiredService<IOptions<CurrencyOptions>>().Value);
            services.TryAddSingleton(provider => provider.GetRequiredService<IOptions<ConsumablePhotoOptions>>().Value);
            services.TryAddSingleton(provider => provider.GetRequiredService<IOptions<DatabaseBackupOptions>>().Value);
            return services;
        }
    }
}
