#region

using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using FluentAssertions.Common;
using FluentAssertions.Execution;

#endregion

namespace FluentAssertions.Equivalency.Steps;

/// <summary>
/// Ensures that Intellenum "smart enums" (https://github.com/SteveDunn/Intellenum) are compared
/// like real enums: by their underlying value by default, or by name when
/// <see cref="SelfReferenceEquivalencyOptions{TSelf}.ComparingEnumsByName"/> is configured.
/// </summary>
[StackTraceHidden]
internal class IntellenumEqualityStep : IEquivalencyStep
{
    public EquivalencyResult Handle(Comparands comparands, IEquivalencyValidationContext context,
        IValidateChildNodeEquivalency valueChildNodes)
    {
        if (!comparands.GetExpectedType(context.Options).IsIntellenum())
        {
            return EquivalencyResult.ContinueWithNext;
        }

        var assertionChain = AssertionChain.GetOrCreate().For(context);

        assertionChain
            .ForCondition(comparands.Subject?.GetType().IsIntellenum() == true)
            .BecauseOf(context.Reason)
            .FailWith(() =>
            {
                object expectationValue = GetUnderlyingValue(comparands.Expectation);
                string expectationName = GetDisplayName(comparands.Expectation, expectationValue);

                return new FailReason(
                    "Expected {context:enum} to be equivalent to {0}{reason}, but found {1}.",
                    expectationName.AsNonFormattable(),
                    comparands.Subject);
            });

        if (assertionChain.Succeeded)
        {
            switch (context.Options.EnumEquivalencyHandling)
            {
                case EnumEquivalencyHandling.ByValue:
                    {
                        HandleByValue(assertionChain, comparands, context.Reason);
                        break;
                    }

                case EnumEquivalencyHandling.ByName:
                    {
                        HandleByName(assertionChain, comparands, context.Reason);
                        break;
                    }

                default:
                    {
                        throw new InvalidOperationException($"Do not know how to handle {context.Options.EnumEquivalencyHandling}");
                    }
            }
        }

        return EquivalencyResult.EquivalencyProven;
    }

    private static void HandleByValue(AssertionChain assertionChain, Comparands comparands, Reason reason)
    {
        object subjectValue = GetUnderlyingValue(comparands.Subject);
        object expectationValue = GetUnderlyingValue(comparands.Expectation);

        assertionChain
            .ForCondition(UnderlyingValuesAreEqual(subjectValue, expectationValue))
            .BecauseOf(reason)
            .FailWith(() =>
            {
                string subjectName = GetDisplayName(comparands.Subject, subjectValue);
                string expectationName = GetDisplayName(comparands.Expectation, expectationValue);

                return new FailReason(
                    "Expected {context:enum} to equal {0} by value{reason}, but found {1}.",
                    expectationName.AsNonFormattable(), subjectName.AsNonFormattable());
            });
    }

    private static void HandleByName(AssertionChain assertionChain, Comparands comparands, Reason reason)
    {
        string subject = comparands.Subject.ToString();
        string expected = comparands.Expectation?.ToString();

        assertionChain
            .ForCondition(subject == expected)
            .BecauseOf(reason)
            .FailWith(() =>
            {
                string subjectName = GetDisplayName(comparands.Subject, GetUnderlyingValue(comparands.Subject));
                string expectationName = GetDisplayName(comparands.Expectation, GetUnderlyingValue(comparands.Expectation));

                return new FailReason(
                    "Expected {context:enum} to equal {0} by name{reason}, but found {1}.",
                    expectationName.AsNonFormattable(), subjectName.AsNonFormattable());
            });
    }

    private static string GetDisplayName(object value, object underlyingValue)
    {
        if (value is null)
        {
            return "<null>";
        }

        string typePart = value.GetType().Name;
        string namePart = value.ToString().Replace(", ", "|", StringComparison.Ordinal);
        string valuePart = underlyingValue is null
            ? "<null>"
            : Convert.ToString(underlyingValue, CultureInfo.InvariantCulture);
        return $"{typePart}.{namePart} {{value: {valuePart}}}";
    }

    private static bool UnderlyingValuesAreEqual(object subjectValue, object expectationValue)
    {
        if (TryConvertToDecimal(subjectValue, out decimal subjectDecimal)
            && TryConvertToDecimal(expectationValue, out decimal expectationDecimal))
        {
            return subjectDecimal == expectationDecimal;
        }

        return Equals(subjectValue, expectationValue);
    }

    private static bool TryConvertToDecimal(object value, out decimal decimalValue)
    {
        if (value is null)
        {
            decimalValue = default;
            return false;
        }

        try
        {
            decimalValue = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception e) when (e is FormatException or InvalidCastException or OverflowException)
        {
            decimalValue = default;
            return false;
        }
    }

    private static object GetUnderlyingValue(object value)
    {
        if (value is null)
        {
            return null;
        }

        return value.GetType()
            .GetProperty("Value", BindingFlags.Public | BindingFlags.Instance)
            ?.GetValue(value);
    }
}
