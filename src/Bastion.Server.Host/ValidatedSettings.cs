using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Microsoft.Extensions.Configuration;

namespace Bastion.Server.Host;

public static class ValidatedSettings
{
    private const string FailureSeparator = "; ";

    public static TSettings Load<TSettings>(IConfiguration configuration, string sectionName)
        where TSettings : class, new()
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionName);

        IConfigurationSection section = configuration.GetSection(sectionName);
        TSettings settings = section.Get<TSettings>() ?? new TSettings();
        RequireValid(settings, sectionName);
        return settings;
    }

    private static void RequireValid(object settings, string sectionName)
    {
        var validationContext = new ValidationContext(settings);
        var failures = new List<ValidationResult>();
        bool isValid = Validator.TryValidateObject(settings, validationContext, failures, validateAllProperties: true);
        if (isValid)
        {
            return;
        }

        string failureList = string.Join(FailureSeparator, failures.Select(DescribeFailure));
        throw new InvalidOperationException($"The configuration is not valid. Section={sectionName}; {failureList}");
    }

    private static string DescribeFailure(ValidationResult failure)
    {
        return failure.ErrorMessage ?? string.Empty;
    }
}
