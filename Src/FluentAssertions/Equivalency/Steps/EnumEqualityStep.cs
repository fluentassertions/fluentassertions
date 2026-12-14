#region

using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using FluentAssertions.Execution;

#endregion

namespace FluentAssertions.Equivalency.Steps;

[StackTraceHidden]
public class EnumEqualityStep : IEquivalencyStep
{
    public EquivalencyResult Handle(Comparands comparands, IEquivalencyValidationContext context,
        IValidateChildNodeEquivalency valueChildNodes)
    {
        Type expectedType = comparands.GetExpectedType(context.Options);

        if (!expectedType.IsEnum && !IsSmartEnum(expectedType))
        {
            return EquivalencyResult.ContinueWithNext;
        }

        var assertionChain = AssertionChain.GetOrCreate().For(context);

        assertionChain
            .ForCondition(comparands.Subject is not null &&
                (comparands.Subject.GetType().IsEnum || IsSmartEnum(comparands.Subject.GetType())))
            .BecauseOf(context.Reason)
            .FailWith(() =>
            {
                decimal? expectationsUnderlyingValue = ExtractDecimal(comparands.Expectation);
                string expectationName = GetDisplayNameForEnumComparison(comparands.Expectation, expectationsUnderlyingValue);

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
                        HandleByValue(assertionChain, comparands, context.Reason, context.Options);
                        break;
                    }

                case EnumEquivalencyHandling.ByName:
                    {
                        HandleByName(assertionChain, comparands, context.Reason, context.Options);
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

    private static void HandleByValue(AssertionChain assertionChain, Comparands comparands, Reason reason,
        IEquivalencyOptions options)
    {
        if (IsSmartEnum(comparands.GetExpectedType(options)) || IsSmartEnum(comparands.Subject?.GetType()))
        {
            object subjectValue = GetPropertyValue(comparands.Subject, "Value");
            object expectationValue = GetPropertyValue(comparands.Expectation, "Value");

            assertionChain
                .ForCondition(object.Equals(subjectValue, expectationValue))
                .BecauseOf(reason)
                .FailWith(
                    "Expected {context:enum} to equal {0} by value{reason}, but found {1}.",
                    comparands.Expectation?.ToString().AsNonFormattable(),
                    comparands.Subject?.ToString().AsNonFormattable());

            return;
        }

        decimal? subjectsUnderlyingValue = ExtractDecimal(comparands.Subject);
        decimal? expectationsUnderlyingValue = ExtractDecimal(comparands.Expectation);

        assertionChain
            .ForCondition(subjectsUnderlyingValue == expectationsUnderlyingValue)
            .BecauseOf(reason)
            .FailWith(() =>
            {
                string subjectsName = GetDisplayNameForEnumComparison(comparands.Subject, subjectsUnderlyingValue);
                string expectationName = GetDisplayNameForEnumComparison(comparands.Expectation, expectationsUnderlyingValue);

                return new FailReason(
                    "Expected {context:enum} to equal {0} by value{reason}, but found {1}.",
                    expectationName.AsNonFormattable(), subjectsName.AsNonFormattable());
            });
    }

    private static void HandleByName(AssertionChain assertionChain, Comparands comparands, Reason reason,
        IEquivalencyOptions options)
    {
        if (IsSmartEnum(comparands.GetExpectedType(options)) || IsSmartEnum(comparands.Subject?.GetType()))
        {
            string smartSubject = GetPropertyValue(comparands.Subject, "Name")?.ToString();
            string smartExpectation = GetPropertyValue(comparands.Expectation, "Name")?.ToString();

            assertionChain
                .ForCondition(smartSubject == smartExpectation)
                .BecauseOf(reason)
                .FailWith(
                    "Expected {context:enum} to equal {0} by name{reason}, but found {1}.",
                    smartExpectation.AsNonFormattable(),
                    smartSubject.AsNonFormattable());

            return;
        }

        string subject = comparands.Subject.ToString();
        string expected = comparands.Expectation.ToString();

        assertionChain
            .ForCondition(subject == expected)
            .BecauseOf(reason)
            .FailWith(() =>
            {
                decimal? subjectsUnderlyingValue = ExtractDecimal(comparands.Subject);
                decimal? expectationsUnderlyingValue = ExtractDecimal(comparands.Expectation);

                string subjectsName = GetDisplayNameForEnumComparison(comparands.Subject, subjectsUnderlyingValue);
                string expectationName = GetDisplayNameForEnumComparison(comparands.Expectation, expectationsUnderlyingValue);

                return new FailReason(
                    "Expected {context:enum} to equal {0} by name{reason}, but found {1}.",
                    expectationName.AsNonFormattable(), subjectsName.AsNonFormattable());
            });
    }

    private static string GetDisplayNameForEnumComparison(object o, decimal? v)
    {
        if (o is null || v is null)
        {
            return "<null>";
        }

        string typePart = o.GetType().Name;
        string namePart = o.ToString().Replace(", ", "|", StringComparison.Ordinal);
        string valuePart = v.Value.ToString(CultureInfo.InvariantCulture);
        return $"{typePart}.{namePart} {{value: {valuePart}}}";
    }

    private static decimal? ExtractDecimal(object o)
    {
        return o is not null ? Convert.ToDecimal(o, CultureInfo.InvariantCulture) : null;
    }

    [StackTraceHidden]
    private static object GetPropertyValue(object value, string propertyName)
    {
        return value?.GetType()
            .GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public)
            ?.GetValue(value);
    }

    [StackTraceHidden]
    private static bool IsSmartEnum(Type type)
    {
        if (type is null)
        {
            return false;
        }

        bool hasIntellenumAttribute = type
            .GetCustomAttributes(inherit: false)
            .Any(attribute =>
                attribute.GetType().Name == "IntellenumAttribute" &&
                attribute.GetType().Namespace == "Intellenum");

        bool hasEnumShape =
            type.GetProperty("Value", BindingFlags.Instance | BindingFlags.Public) is not null &&
            type.GetProperty("Name", BindingFlags.Instance | BindingFlags.Public) is not null &&
            type.GetInterfaces().Any(interfaceType =>
                interfaceType.IsGenericType &&
                interfaceType.GetGenericTypeDefinition() == typeof(IEquatable<>) &&
                interfaceType.GenericTypeArguments[0] == type) &&
            type.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Any(method => method.Name == "TryFromValue");

        return hasIntellenumAttribute || hasEnumShape;
    }
}

