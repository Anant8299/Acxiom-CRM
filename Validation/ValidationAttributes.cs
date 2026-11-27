using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using AcxiomCRM.Common;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace AcxiomCRM.Validation;

/// <summary>Indian mobile number: 10 digits starting with 6-9. Empty values pass (combine with [Required]).</summary>
[AttributeUsage(AttributeTargets.Property)]
public class IndianPhoneAttribute : ValidationAttribute, IClientModelValidator
{
    public const string Pattern = @"^[6-9]\d{9}$";

    public IndianPhoneAttribute() : base("Enter a valid phone number.") { }

    public override bool IsValid(object? value)
    {
        if (value is null) return true;
        var s = value.ToString();
        return string.IsNullOrEmpty(s) || Regex.IsMatch(s, Pattern);
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        Merge(context.Attributes, "data-val", "true");
        Merge(context.Attributes, "data-val-regex", FormatErrorMessage(context.ModelMetadata.GetDisplayName()));
        Merge(context.Attributes, "data-val-regex-pattern", Pattern);
    }

    private static void Merge(IDictionary<string, string> attrs, string key, string value)
    {
        if (!attrs.ContainsKey(key)) attrs.Add(key, value);
    }
}

/// <summary>Date must be today or later. ClientOnly = true keeps the browser rule but skips the server check.</summary>
[AttributeUsage(AttributeTargets.Property)]
public class NotInPastAttribute : ValidationAttribute, IClientModelValidator
{
    public bool ClientOnly { get; set; }

    public NotInPastAttribute() : base("{0} cannot be in the past.") { }

    public override bool IsValid(object? value)
    {
        if (ClientOnly || value is null) return true;
        return value is DateTime d && d.Date >= DateHelper.Today;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        if (!context.Attributes.ContainsKey("data-val")) context.Attributes.Add("data-val", "true");
        context.Attributes["data-val-notinpast"] = FormatErrorMessage(context.ModelMetadata.GetDisplayName());
    }
}
